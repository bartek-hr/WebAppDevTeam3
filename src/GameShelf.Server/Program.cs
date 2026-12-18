using System.Text.Json.Serialization;
using GameShelf.Server.Data;
using GameShelf.Server.Features.Auth;
using GameShelf.Server.Features.Catalogue;
using GameShelf.Server.Features.Collection;
using GameShelf.Server.Features.Lending;
using GameShelf.Server.Features.Members;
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

// API & validatie (ongeldige invoer geeft 400 met de eerste validatiemelding als ApiError)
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
builder.Services.AddScoped<ILoanRepository, LoanRepository>();
builder.Services.AddScoped<ILoanRequestRepository, LoanRequestRepository>();
builder.Services.AddScoped<IMemberRepository, MemberRepository>();
builder.Services.AddScoped<IOfferRepository, OfferRepository>();
builder.Services.AddScoped<ISeedRepository, SeedRepository>();
builder.Services.AddScoped<IShelfRepository, ShelfRepository>();
builder.Services.AddScoped<IWishlistItemRepository, WishlistItemRepository>();

// Features (registreer hier nieuwe services uit Features/<Domein>/)
builder.Services.AddGameShelfAuth(builder.Configuration);
builder.Services.AddScoped<ICatalogueService, CatalogueService>();
builder.Services.AddScoped<ICollectionService, CollectionService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ILendingService, LendingService>();
builder.Services.AddScoped<IShelvesService, ShelvesService>();
builder.Services.AddScoped<IMembersService, MembersService>();
builder.Services.AddScoped<ITradingService, TradingService>();
builder.Services.AddScoped<IWishlistService, WishlistService>();

// CORS & OpenAPI
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));
builder.Services.AddOpenApi();

var app = builder.Build();

// Onverwachte fout: 500 zonder details naar buiten; de exception staat in de log.
// Twee gelijktijdige wijzigingen van dezelfde rij (RowVersion): de tweede krijgt een 409.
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
// Foutstatus zonder inhoud (bijv. 401, 403 of 404 van het framework) krijgt ook een melding
app.UseStatusCodePages(context =>
    context.HttpContext.Response.WriteAsJsonAsync(ApiError.ForStatus(context.HttpContext.Response.StatusCode)));

app.UseDefaultFiles();
app.MapStaticAssets();

// Middleware & routing
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    // API-documentatie op /scalar
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.UseCors();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers().RequireAuthorization();

// Een onbekende /api-route is een 404, niet de React-app
app.MapFallback("/api/{**path}", () => Results.NotFound());

// Alles wat geen /api-route is, gaat naar de React-app
app.MapFallbackToFile("/index.html");

await AuthRoleSeeder.TryEnsureRolesAsync(app.Services, app.Logger);
// Demodata alleen lokaal, nooit in productie
if (app.Environment.IsDevelopment())
    await DevSeeder.TrySeedAsync(app.Services, app.Logger);

app.Run();

// Zichtbaar voor de integratietests (WebApplicationFactory<Program>)
public partial class Program;
