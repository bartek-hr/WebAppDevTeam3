using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using GameShelf.Server;
using GameShelf.Server.Auth;
using GameShelf.Server.Features.Wishlist;
using GameShelf.Server.Data;
using GameShelf.Server.Features.Collection;
using GameShelf.Server.Models;
using GameShelf.Server.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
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
builder.Services.AddScoped<ICollectionService, CollectionService>();
builder.Services.AddScoped<IShelfService, ShelfService>();
builder.Services.AddScoped<IMemberProfileService, MemberProfileService>();
builder.Services.AddDbContext<GameShelfDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("GameShelf")));

// Identity zonder cookie-redirects, zodat ongeauthenticeerde API-calls altijd 401 JSON teruggeven
builder.Services
    .AddIdentityCore<Member>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789._-";
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<GameShelfDbContext>()
    .AddSignInManager();

// JWT-configuratie eenmalig binden en valideren zodat tekenen en verifiëren altijd exact dezelfde instellingen gebruiken
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
jwtOptions.Validate();
builder.Services.AddSingleton(Options.Create(jwtOptions));

var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key));
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role,
        };
        // Synchroniseer bestaan en Identity-rollen uit de database zodat /me en CommitteeOnly nooit uiteenlopen
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var memberId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrWhiteSpace(memberId))
                {
                    context.Fail("Ongeldige token-claims.");
                    return;
                }

                var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<Member>>();
                var member = await userManager.FindByIdAsync(memberId);
                if (member is null)
                {
                    context.Fail("Lid bestaat niet meer.");
                    return;
                }

                if (context.Principal?.Identity is ClaimsIdentity identity)
                {
                    foreach (var existingRole in identity.FindAll(ClaimTypes.Role).ToList())
                        identity.RemoveClaim(existingRole);

                    var roles = await userManager.GetRolesAsync(member);
                    foreach (var role in roles)
                        identity.AddClaim(new Claim(ClaimTypes.Role, role));
                }
            },
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthPolicies.CommitteeOnly, policy => policy.RequireRole(AuthRoles.Committee));

builder.Services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IWishlistService, WishlistService>();

// Alleen de origins uit Cors:AllowedOrigins mogen de API vanuit een andere origin aanroepen
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

await AuthRoleSeeder.TryEnsureRolesAsync(app.Services, app.Logger);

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

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers().RequireAuthorization();

// Een onbekende /api-route is een 404, niet de React-app
app.MapFallback("/api/{**path}", () => Results.NotFound());

// Alles wat geen /api-route is, gaat naar de React-app
app.MapFallbackToFile("/index.html");

app.Run();

// Zichtbaar voor de integratietests (WebApplicationFactory<Program>)
public partial class Program;
