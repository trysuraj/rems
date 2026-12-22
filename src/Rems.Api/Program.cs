using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Rems.Api.Endpoints;
using Rems.Api.ErrorHandling;
using Rems.Api.Security;
using Rems.Core;
using Rems.Core.Access;
using Rems.Infrastructure;
using Rems.Infrastructure.Persistence;
using Rems.Infrastructure.Seeding;
using Rems.Modules.Accounting;
using Rems.Modules.Crm;
using Rems.Modules.Customers;
using Rems.Modules.Inventory;
using Rems.Modules.Investment;
using Rems.Modules.Budgeting;
using Rems.Modules.Assets;
using Rems.Modules.Documents;
using Rems.Modules.Hr;
using Rems.Modules.Messaging;
using Rems.Modules.Marketing;
using Rems.Modules.Workspace;
using Rems.Modules.HelpDesk;
using Rems.Modules.Reports;
using Rems.Modules.Settings;
using Rems.Modules.Procurement;
using Rems.Modules.Properties;
using Rems.Modules.Sales;
using Rems.SharedKernel.Abstractions;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((_, _, configuration) => configuration
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPropertiesModule();
builder.Services.AddCustomersModule();
builder.Services.AddSalesModule();
builder.Services.AddAccountingModule();
builder.Services.AddProcurementModule();
builder.Services.AddInventoryModule();
builder.Services.AddInvestmentModule();
builder.Services.AddBudgetingModule();
builder.Services.AddAssetsModule();
builder.Services.AddHrModule();
builder.Services.AddDocumentsModule();
builder.Services.AddMessagingModule();
builder.Services.AddMarketingModule();
builder.Services.AddWorkspaceModule();
builder.Services.AddHelpDeskModule();
builder.Services.AddReportsModule();
builder.Services.AddSettingsModule();
builder.Services.AddCore(
    typeof(PropertiesModule).Assembly,
    typeof(CrmModule).Assembly,
    typeof(CustomersModule).Assembly,
    typeof(SalesModule).Assembly,
    typeof(AccountingModule).Assembly,
    typeof(ProcurementModule).Assembly,
    typeof(InventoryModule).Assembly,
    typeof(InvestmentModule).Assembly,
    typeof(BudgetingModule).Assembly,
    typeof(AssetsModule).Assembly,
    typeof(HrModule).Assembly,
    typeof(DocumentsModule).Assembly,
    typeof(MessagingModule).Assembly,
    typeof(MarketingModule).Assembly,
    typeof(WorkspaceModule).Assembly,
    typeof(HelpDeskModule).Assembly,
    typeof(ReportsModule).Assembly,
    typeof(SettingsModule).Assembly);

builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
    });
builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                     ?? ["http://localhost:5183", "https://localhost:7134"];
builder.Services.AddCors(options => options.AddPolicy("web", policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()
        .WithExposedHeaders("Content-Disposition")));

var app = builder.Build();

app.UseExceptionHandler();
app.UseSerilogRequestLogging();
app.UseCors("web");
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.MapScalarApiReference(options => options.WithTitle("Real Estate Management System API"));

app.MapHealthChecks("/health").AllowAnonymous();
app.MapGet("/", () => Results.Redirect("/scalar/v1")).AllowAnonymous();

app.MapAuthEndpoints();
app.MapCoreEndpoints();
app.MapPropertiesEndpoints();
app.MapCrmEndpoints();
app.MapCustomersEndpoints();
app.MapSalesEndpoints();
app.MapAccountingEndpoints();
app.MapProcurementEndpoints();
app.MapInventoryEndpoints();
app.MapInvestmentEndpoints();
app.MapBudgetingEndpoints();
app.MapAssetsEndpoints();
app.MapHrEndpoints();
app.MapDocumentsEndpoints();
app.MapMessagingEndpoints();
app.MapMarketingEndpoints();
app.MapWorkspaceEndpoints();
app.MapHelpDeskEndpoints();
app.MapReportsEndpoints();
app.MapSettingsEndpoints();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<RemsDbContext>();
    await db.Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync();
}

await app.RunAsync();

public partial class Program;
