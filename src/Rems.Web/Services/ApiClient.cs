using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;
using Rems.Web.Models;

namespace Rems.Web.Services;

public sealed class ApiException(HttpStatusCode statusCode, string message, Dictionary<string, string[]>? errors = null)
    : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
    public Dictionary<string, string[]>? Errors { get; } = errors;
    public bool IsForbidden => StatusCode == HttpStatusCode.Forbidden;
    public bool IsUnauthorized => StatusCode == HttpStatusCode.Unauthorized;
}

public sealed class TokenStore(IJSRuntime js)
{
    private const string Key = "rems.access_token";
    private string? _cached;
    private bool _loaded;

    public async ValueTask<string?> GetAsync()
    {
        if (!_loaded)
        {
            _cached = await js.InvokeAsync<string?>("localStorage.getItem", Key);
            _loaded = true;
        }

        return _cached;
    }

    public async Task SetAsync(string token)
    {
        _cached = token;
        _loaded = true;
        await js.InvokeVoidAsync("localStorage.setItem", Key, token);
    }

    public async Task ClearAsync()
    {
        _cached = null;
        _loaded = true;
        await js.InvokeVoidAsync("localStorage.removeItem", Key);
    }
}

public sealed record DownloadedFile(string FileName, string ContentType, byte[] Content);

public sealed class ApiClient(HttpClient http, TokenStore tokens)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<T> GetAsync<T>(string url) => SendAsync<T>(HttpMethod.Get, url);

    public Task<T> PostAsync<T>(string url, object body) => SendAsync<T>(HttpMethod.Post, url, body);

    public Task<T> PutAsync<T>(string url, object body) => SendAsync<T>(HttpMethod.Put, url, body);

    public Task DeleteAsync(string url) => SendAsync<object?>(HttpMethod.Delete, url);

    public async Task PostAsync(string url, object body)
    {
        await SendAsync<object?>(HttpMethod.Post, url, body);
    }

    public async Task<T> UploadAsync<T>(
        string url,
        byte[] content,
        string fileName,
        string contentType,
        string? notes = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        await AddAuthorizationAsync(request);

        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(content);
        if (MediaTypeHeaderValue.TryParse(contentType, out var mediaType))
        {
            fileContent.Headers.ContentType = mediaType;
        }
        form.Add(fileContent, "file", fileName);
        if (!string.IsNullOrWhiteSpace(notes))
        {
            form.Add(new StringContent(notes.Trim()), "notes");
        }
        request.Content = form;

        return await SendCoreAsync<T>(request);
    }

    public async Task<DownloadedFile> DownloadAsync(string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        await AddAuthorizationAsync(request);
        using var response = await http.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            var problem = await ReadProblemAsync(response);
            throw new ApiException(response.StatusCode,
                problem?.Detail ?? problem?.Title ?? $"Request failed ({(int)response.StatusCode}).",
                problem?.Errors);
        }

        var bytes = await response.Content.ReadAsByteArrayAsync();
        var disposition = response.Content.Headers.ContentDisposition;
        var fileName = disposition?.FileNameStar ?? disposition?.FileName;
        if (!string.IsNullOrWhiteSpace(fileName)) fileName = fileName.Trim('"');
        if (string.IsNullOrWhiteSpace(fileName)) fileName = "download";
        var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        return new DownloadedFile(fileName, contentType, bytes);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        await AddAuthorizationAsync(request);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }

        return await SendCoreAsync<T>(request);
    }

    private async Task AddAuthorizationAsync(HttpRequestMessage request)
    {
        var token = await tokens.GetAsync();
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    private async Task<T> SendCoreAsync<T>(HttpRequestMessage request)
    {
        using var response = await http.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            var problem = await ReadProblemAsync(response);
            throw new ApiException(response.StatusCode,
                problem?.Detail ?? problem?.Title ?? $"Request failed ({(int)response.StatusCode}).",
                problem?.Errors);
        }

        if (response.StatusCode == HttpStatusCode.NoContent || response.Content.Headers.ContentLength == 0)
        {
            return default!;
        }

        var result = await response.Content.ReadFromJsonAsync<T>(Json);
        return result!;
    }

    private static async Task<ApiProblem?> ReadProblemAsync(HttpResponseMessage response)
    {
        try
        {
            var raw = await response.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(raw)) return null;

            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;

            string? title = root.TryGetProperty("title", out var t) ? t.GetString() : null;
            string? detail = root.TryGetProperty("detail", out var d) ? d.GetString() : null;
            string? code = root.TryGetProperty("code", out var c) ? c.GetString() : null;

            Dictionary<string, string[]>? errors = null;
            if (root.TryGetProperty("errors", out var e) && e.ValueKind == JsonValueKind.Object)
            {
                errors = new Dictionary<string, string[]>();
                foreach (var property in e.EnumerateObject())
                {
                    errors[property.Name] = property.Value.ValueKind == JsonValueKind.Array
                        ? property.Value.EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToArray()
                        : [property.Value.ToString()];
                }
            }

            return new ApiProblem(title, detail, code, errors);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
