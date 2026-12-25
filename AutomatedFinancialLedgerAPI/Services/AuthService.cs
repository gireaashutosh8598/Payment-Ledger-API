using AutomatedFinancialLedgerAPI.Data;
using AutomatedFinancialLedgerAPI.Domain.Entities;
using AutomatedFinancialLedgerAPI.Domain.Security;
using AutomatedFinancialLedgerAPI.DTOs;
using Microsoft.EntityFrameworkCore;

namespace AutomatedFinancialLedgerAPI.Services;

public interface IAuthService
{
    Task<RegisterResponseDto> RegisterAsync(RegisterRequestDto request, CancellationToken cancellationToken);
    Task<LoginResponseDto?> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken);
    Task<RegisterResponseDto?> GetProfileAsync(string userId, CancellationToken cancellationToken);
}

public sealed class AuthService : IAuthService
{
    private readonly LedgerDbContext _db;
    private readonly IJwtService _jwtService;

    public AuthService(LedgerDbContext db, IJwtService jwtService)
    {
        _db = db;
        _jwtService = jwtService;
    }

    public async Task<RegisterResponseDto> RegisterAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = NormalizeEmail(request.Email);
        if (await _db.Users.AnyAsync(user => user.NormalizedEmail == normalizedEmail, cancellationToken))
            throw new InvalidOperationException("Email is already registered.");

        var user = new AppUser
        {
            FullName = request.FullName.Trim(),
            Email = request.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            IsActive = true
        };

        var userRole = await _db.Roles.SingleAsync(role => role.Name == Roles.User, cancellationToken);
        user.UserRoles.Add(new UserRole { User = user, Role = userRole });

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        return new RegisterResponseDto
        {
            UserId = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Roles = new[] { Roles.User }
        };
    }

    public async Task<LoginResponseDto?> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = NormalizeEmail(request.Email);
        var user = await _db.Users
            .Include(candidate => candidate.UserRoles)
            .ThenInclude(userRole => userRole.Role)
            .SingleOrDefaultAsync(candidate =>
                candidate.NormalizedEmail == normalizedEmail && candidate.IsActive,
                cancellationToken);

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return null;

        var roles = user.UserRoles
            .Select(userRole => userRole.Role.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        user.LastLoginAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        var (token, expiresAt) = _jwtService.GenerateToken(user, roles);
        return new LoginResponseDto
        {
            AccessToken = token,
            UserId = user.Id,
            Email = user.Email,
            FullName = user.FullName,
            Roles = roles,
            ExpiresAt = expiresAt
        };
    }

    public async Task<RegisterResponseDto?> GetProfileAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        var user = await _db.Users
            .Include(candidate => candidate.UserRoles)
            .ThenInclude(userRole => userRole.Role)
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken);

        if (user is null)
            return null;

        return new RegisterResponseDto
        {
            UserId = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Roles = user.UserRoles.Select(userRole => userRole.Role.Name).ToArray()
        };
    }

    private static string NormalizeEmail(string email)
        => email.Trim().ToUpperInvariant();
}
