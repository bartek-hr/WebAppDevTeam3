using System.Text.Json.Serialization;
using GameShelf.Server.Data;
using GameShelf.Server.Features.Auth;
using GameShelf.Server.Features.Catalogue;
using GameShelf.Server.Features.Collection;
using GameShelf.Server.Features.Lending;
using GameShelf.Server.Features.Members;
using GameShelf.Server.Features.Sessions;
using GameShelf.Server.Features.Shelves;
using GameShelf.Server.Features.Trading;
using GameShelf.Server.Features.Wishlist;
using GameShelf.Server.Repositories;
using GameShelf.Server.Shared;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// API & validation (invalid input gives 400 with the first validation message as ApiError)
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
// Database
builder.Services.AddDbContext<GameShelfDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("GameShelf")));

// Repositories: the only classes that use GameShelfDbContext
builder.Services.AddScoped<IBoxRepository, BoxRepository>();
builder.Services.AddScoped<ICollectionRecordRepository, CollectionRecordRepository>();
builder.Services.AddScoped<IGameRepository, GameRepository>();
builder.Services.AddScoped<IGameSessionRepository, GameSessionRepository>();
builder.Services.AddScoped<ILoanRepository, LoanRepository>();
builder.Services.AddScoped<ILoanRequestRepository, LoanRequestRepository>();
builder.Services.AddScoped<IMemberRepository, MemberRepository>();
builder.Services.AddScoped<IOfferRepository, OfferRepository>();
builder.Services.AddScoped<ISeedRepository, SeedRepository>();
builder.Services.AddScoped<IShelfRepository, ShelfRepository>();
builder.Services.AddScoped<IWishlistItemRepository, WishlistItemRepository>();

// Shared services
builder.Services.AddSingleton(TimeProvider.System);

// Features (register new services from Features/<Domain>/ here)
builder.Services.AddGameShelfAuth(builder.Configuration);
builder.Services.AddScoped<ICatalogueService, CatalogueService>();
builder.Services.AddScoped<ICollectionService, CollectionService>();
builder.Services.AddScoped<ILendingService, LendingService>();
builder.Services.AddScoped<IMembersService, MembersService>();
builder.Services.AddScoped<ISessionsService, SessionsService>();
builder.Services.AddScoped<IShelvesService, ShelvesService>();
builder.Services.AddScoped<ITradingService, TradingService>();
builder.Services.AddScoped<IWishlistService, WishlistService>();

// CORS & OpenAPI
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));
builder.Services.AddOpenApi();

var app = builder.Build();

// Unexpected error: 500 without details to the outside; the exception is in the log.
// Two concurrent changes of the same row (RowVersion): the second one gets a 409.
app.UseExceptionHandler(errorApp => errorApp.Run(context =>
{
    if (context.Features.Get<IExceptionHandlerFeature>()?.Error is DbUpdateConcurrencyException)
    {
        context.Response.StatusCode = StatusCodes.Status409Conflict;
        return context.Response.WriteAsJsonAsync(
            new ApiError("Er is tegelijk iets anders gewijzigd. Vernieuw de pagina en probeer het opnieuw."));
    }

    return context.Response.WriteAsJsonAsync(ApiError.ForStatus(500));
}));
// An error status without a body (e.g. 401, 403 or 404 from the framework) also gets a message
app.UseStatusCodePages(context =>
    context.HttpContext.Response.WriteAsJsonAsync(ApiError.ForStatus(context.HttpContext.Response.StatusCode)));

app.UseDefaultFiles();
app.MapStaticAssets();

// Middleware & routing
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    // API documentation at /scalar
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.UseCors();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers().RequireAuthorization();

// An unknown /api route is a 404, not the React app
app.MapFallback("/api/{**path}", () => Results.NotFound());

// Everything that is not an /api route goes to the React app
app.MapFallbackToFile("/index.html");

await AuthRoleSeeder.TryEnsureRolesAsync(app.Services, app.Logger);
// Demo data only locally, never in production
if (app.Environment.IsDevelopment())
    await DevSeeder.TrySeedAsync(app.Services, app.Logger);

app.Run();

// Visible to the integration tests (WebApplicationFactory<Program>)
public partial class Program;
