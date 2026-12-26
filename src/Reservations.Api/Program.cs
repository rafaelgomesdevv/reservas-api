using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Reservations.Api.Auth;
using Reservations.Api.Data;
using Reservations.Api.Emails;
using Reservations.Api.Infrastructure;
using Reservations.Api.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Read when the context is built, so tests can point the app at their own database.
builder.Services.AddDbContext<AppDbContext>((services, options) =>
    options.UseNpgsql(ConnectionStrings.FromUrl(
        services.GetRequiredService<IConfiguration>().GetConnectionString("Database")
        ?? throw new InvalidOperationException("Connection string 'Database' is not configured."))));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<DatabaseInitializer>();
builder.Services.AddScoped<RestaurantService>();
builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<ReservationService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddAuth();

builder.Services.AddOptions<SmtpOptions>().BindConfiguration("Smtp");
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<EmailQueue>();
if (!string.IsNullOrEmpty(builder.Configuration["Smtp:Host"]))
{
    builder.Services.AddHostedService<EmailWorker>();
}

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecurityTransformer>());

builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().RunAsync();
}

app.UseClientAddressHeader();
app.UseExceptionHandler();
app.UseStatusCodePages();

// The staff panel, built from web/. Served before authentication: it holds no data until someone signs in.
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapOpenApi().AllowAnonymous();
app.MapScalarApiReference().AllowAnonymous();
app.MapControllers();

// Lets the panel show the demo account on the login page, and only when that account exists.
app.MapGet("/api/demo", (IConfiguration configuration) => new { enabled = configuration.GetValue<bool>("SeedDemoData") })
    .AllowAnonymous();

app.Run();
