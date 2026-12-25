using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Reservations.Api.Data;
using Reservations.Api.Infrastructure;
using Reservations.Api.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Read when the context is built, so tests can point the app at their own database.
builder.Services.AddDbContext<AppDbContext>((services, options) =>
    options.UseNpgsql(services.GetRequiredService<IConfiguration>().GetConnectionString("Database")
        ?? throw new InvalidOperationException("Connection string 'Database' is not configured.")));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<RestaurantService>();
builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<ReservationService>();

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();

    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}
else
{
    app.UseHttpsRedirection();
}

app.MapControllers();

app.Run();
