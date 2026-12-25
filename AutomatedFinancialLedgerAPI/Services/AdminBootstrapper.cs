using AutomatedFinancialLedgerAPI.Data;
using AutomatedFinancialLedgerAPI.Domain.Entities;
using AutomatedFinancialLedgerAPI.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace AutomatedFinancialLedgerAPI.Services;

public static class AdminBootstrapper
{
    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        if (!configuration.GetValue("AdminBootstrap:Enabled", false))
            return;

        var email = configuration["AdminBootstrap:Email"]?.Trim();
        var password = configuration["AdminBootstrap:Password"];
        var fullName = configuration["AdminBootstrap:FullName"]?.Trim() ?? "System Administrator";

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException(
                "AdminBootstrap:Email and AdminBootstrap:Password are required when AdminBootstrap is enabled.");

        if (password.Length < 12)
            throw new InvalidOperationException("AdminBootstrap:Password must be at least 12 characters long.");

        var db = services.GetRequiredService<LedgerDbContext>();
        var adminRole = await db.Roles.SingleAsync(role => role.Name == Roles.Admin, cancellationToken);
        var normalizedEmail = email.ToUpperInvariant();
        var existing = await db.Users
            .Include(user => user.UserRoles)
            .SingleOrDefaultAsync(user => user.NormalizedEmail == normalizedEmail, cancellationToken);

        if (existing is null)
        {
            var user = new AppUser
            {
                FullName = fullName,
                Email = email,
                NormalizedEmail = normalizedEmail,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                IsActive = true
            };
            user.UserRoles.Add(new UserRole { User = user, Role = adminRole });
            db.Users.Add(user);
        }
        else if (!existing.UserRoles.Any(userRole => userRole.RoleId == adminRole.Id))
        {
            existing.UserRoles.Add(new UserRole { UserId = existing.Id, RoleId = adminRole.Id });
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
