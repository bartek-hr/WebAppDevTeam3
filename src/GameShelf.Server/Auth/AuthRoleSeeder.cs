using GameShelf.Server.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Auth;

public static class AuthRoleSeeder
{
    public static async Task EnsureRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        if (!await roleManager.RoleExistsAsync(AuthRoles.Committee))
        {
            var result = await roleManager.CreateAsync(new IdentityRole(AuthRoles.Committee));
            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(error => error.Description));
                throw new InvalidOperationException($"Rol '{AuthRoles.Committee}' kon niet worden aangemaakt: {errors}");
            }
        }
    }

    public static async Task TryEnsureRolesAsync(IServiceProvider services, ILogger logger)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<GameShelfDbContext>();
            if (dbContext.Database.IsRelational() && !await dbContext.Database.CanConnectAsync())
            {
                logger.LogWarning("Database is niet bereikbaar bij het opstarten; rollen zijn nog niet aangemaakt.");
                return;
            }

            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            await EnsureRolesAsync(roleManager);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Rollen konden bij het opstarten niet worden gecontroleerd of aangemaakt.");
        }
    }
}
