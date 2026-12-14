using System.Text.Json.Serialization;
using GameShelf.Server.Data;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// Ongeldige invoer: 400 met de eerste validatiemelding, in dezelfde vorm als alle andere fouten
builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = context =>
        {
            var message = context.ModelState.Values
                .SelectMany(entry => entry.Errors)
                .Select(error => error.ErrorMessage)
                .FirstOrDefault(text => !string.IsNullOrEmpty(text));
            return new BadRequestObjectResult(message is null ? ApiError.ForStatus(400) : new ApiError(message));
        });
builder.Services.AddDbContext<GameShelfDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("GameShelf")));
// Alleen de origins uit Cors:AllowedOrigins mogen de API vanuit een andere origin aanroepen
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Onverwachte fout: 500 zonder details naar buiten; de exception staat in de log
app.UseExceptionHandler(errorApp => errorApp.Run(context =>
    context.Response.WriteAsJsonAsync(ApiError.ForStatus(500))));
// Foutstatus zonder inhoud (bijv. 401, 403 of 404 van het framework) krijgt ook een melding
app.UseStatusCodePages(context =>
    context.HttpContext.Response.WriteAsJsonAsync(ApiError.ForStatus(context.HttpContext.Response.StatusCode)));

app.UseDefaultFiles();
app.MapStaticAssets();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    // API-documentatie op /scalar
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.UseCors();

app.UseAuthorization();

app.MapControllers();

// Een onbekende /api-route is een 404, niet de React-app
app.MapFallback("/api/{**path}", () => Results.NotFound());

// Alles wat geen /api-route is, gaat naar de React-app
app.MapFallbackToFile("/index.html");

app.Run();

// Zichtbaar voor de integratietests (WebApplicationFactory<Program>)
public partial class Program;
