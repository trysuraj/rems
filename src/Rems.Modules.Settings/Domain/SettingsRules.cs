using System.Globalization;
using System.Text.RegularExpressions;
using Rems.SharedKernel.Exceptions;

namespace Rems.Modules.Settings.Domain;

/// <summary>Shared normalisation and format rules for configuration codes and patterns.</summary>
internal static class SettingsRules
{
    private static readonly Regex CodeRegex = new("^[A-Z][A-Z0-9_-]*$", RegexOptions.Compiled);
    private static readonly Regex StrictCodeRegex = new("^[A-Z][A-Z0-9_]*$", RegexOptions.Compiled);

    public static string? CleanText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string? CleanOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string CleanCode(string? code) =>
        (code ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>Upper-case code that may contain letters, digits, dashes and underscores.</summary>
    public static bool IsCode(string value, int minLength, int maxLength) =>
        value.Length >= minLength && value.Length <= maxLength && CodeRegex.IsMatch(value);

    /// <summary>Upper-case identifier that may contain letters, digits and underscores only.</summary>
    public static bool IsStrictCode(string value, int minLength, int maxLength) =>
        value.Length >= minLength && value.Length <= maxLength && StrictCodeRegex.IsMatch(value);
}

/// <summary>
/// A number pattern made of literal text and the tokens <c>{YYYY}</c>, <c>{YY}</c>, <c>{MM}</c>
/// and a single number token such as <c>{####}</c> whose length sets the zero padding.
/// </summary>
public static class NumberPattern
{
    public const int MinLength = 3;
    public const int MaxLength = 40;
    public const int MinNumberPadding = 2;
    public const int MaxNumberPadding = 6;

    private static readonly Regex NumberToken = new(@"\{#+\}", RegexOptions.Compiled);

    public static string Normalize(string? pattern) =>
        (pattern ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>Normalises the pattern then throws a <c>settings.sequence.pattern</c> error when invalid.</summary>
    public static string NormalizeValidated(string? pattern)
    {
        var normalized = Normalize(pattern);
        Validate(normalized);
        return normalized;
    }

    public static void Validate(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
            throw Invalid("A number pattern is required.");
        if (pattern.Length < MinLength || pattern.Length > MaxLength)
            throw Invalid($"The pattern must be between {MinLength} and {MaxLength} characters.");
        if (!char.IsLetterOrDigit(pattern[0]))
            throw Invalid("The pattern must start with a letter or digit.");
        if (pattern.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_' or '/' or '{' or '}' or '#')))
            throw Invalid("The pattern may only contain letters, digits, dashes, underscores, slashes and tokens.");

        var numberTokens = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        while (index < pattern.Length)
        {
            var current = pattern[index];
            if (current == '}')
                throw Invalid("The pattern contains an unmatched brace.");
            if (current != '{')
            {
                index++;
                continue;
            }

            var close = pattern.IndexOf('}', index + 1);
            if (close < 0)
                throw Invalid("The pattern contains an unmatched brace.");

            var token = pattern.Substring(index, close - index + 1);
            if (token.IndexOf('{', 1) >= 0)
                throw Invalid("The pattern contains an unmatched brace.");

            if (NumberToken.IsMatch(token))
            {
                var padding = token.Length - 2;
                if (padding is < MinNumberPadding or > MaxNumberPadding)
                    throw Invalid($"The number token must contain between {MinNumberPadding} and {MaxNumberPadding} '#' characters.");
                numberTokens++;
            }
            else if (token is "{YYYY}" or "{YY}" or "{MM}")
            {
                if (!seen.Add(token))
                    throw Invalid($"The token {token} can only be used once.");
            }
            else
            {
                throw Invalid($"Unknown pattern token {token}. Use {{YYYY}}, {{YY}}, {{MM}} or {{####}}.");
            }

            index = close + 1;
        }

        if (numberTokens != 1)
            throw Invalid("The pattern must contain exactly one number token such as {####}.");
    }

    public static int Padding(string pattern)
    {
        var match = NumberToken.Match(pattern);
        return match.Success ? match.Length - 2 : 0;
    }

    public static string Preview(string pattern, int nextNumber, int year, int month)
    {
        var match = NumberToken.Match(pattern);
        var number = nextNumber.ToString(CultureInfo.InvariantCulture)
            .PadLeft(match.Success ? match.Length - 2 : 0, '0');
        var preview = pattern
            .Replace("{YYYY}", year.ToString("0000", CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{YY}", (year % 100).ToString("00", CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{MM}", month.ToString("00", CultureInfo.InvariantCulture), StringComparison.Ordinal);
        return match.Success ? preview.Replace(match.Value, number, StringComparison.Ordinal) : preview;
    }

    private static DomainException Invalid(string message) =>
        new("settings.sequence.pattern", message);
}
