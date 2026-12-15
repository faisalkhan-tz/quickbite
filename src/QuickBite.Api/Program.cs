using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using QuickBite.Api.Common;
using QuickBite.Api.Customers;
using QuickBite.Api.Data;
using QuickBite.Api.Menu;
using QuickBite.Api.Orders;
using QuickBite.Api.Restaurants;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<QuickBiteDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("QuickBite")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<RestaurantService>();
builder.Services.AddScoped<DishService>();
builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<OrderService>();
builder.Services.Configure<DeliveryOptions>(builder.Configuration.GetSection(DeliveryOptions.SectionName));
builder.Services.AddSingleton<DeliveryFeeCalculator>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services
    .AddControllers()
    // Enums travel as their names only; numbers such as 7 would otherwise bind to undefined values.
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
// The OpenAPI generator describes types with the general HTTP JSON options, so it needs the same converter to
// document enums as the names the API actually accepts.
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddOpenApi();

var app = builder.Build();

// The database is upgraded, never recreated: apply any pending migrations on startup.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<QuickBiteDbContext>();
    await db.Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();               // /openapi/v1.json
    app.MapScalarApiReference(options => options  // /scalar/v1: browse and try every endpoint
        .WithTitle("QuickBite API")
        .HideDeveloperTools()   // no vendor sign-up pop-up or "Deploy" toolbar
        .DisableTelemetry());
}

app.MapControllers();

app.Run();

public partial class Program;
