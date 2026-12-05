using System.Globalization;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Gym.Api.Auth;

/// <summary>
/// Creates the access token (JWT) after a login. It carries the staff id, name, role (empty when none; H2: only Admin
/// means something) and security stamp; the answer also carries the login's effective permissions.
/// </summary>
internal sealed class TokenService(JwtKeyProvider keys, IConfiguration configuration)
{
    public const string Issuer = "TitanFit";
    public const string Audience = "TitanFit";

    public LoginResponse CreateLogin(StaffMember staff, AccessDto access)
    {
        ArgumentNullException.ThrowIfNull(staff);
        ArgumentNullException.ThrowIfNull(access);
        var now = DateTime.UtcNow; // real time, not the business clock
        var expires = now.AddHours(Math.Clamp(configuration.GetValue("Jwt:LifetimeHours", 12), 1, 24 * 7));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(keys.Key, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [GymClaims.StaffId] = staff.Id.ToString(CultureInfo.InvariantCulture),
                [GymClaims.Name] = staff.FullName,
                [GymClaims.Role] = staff.Role?.ToString() ?? "",
                [GymClaims.SecurityStamp] = staff.SecurityStamp.ToString(),
            },
        };

        return new LoginResponse(new JsonWebTokenHandler().CreateToken(descriptor), expires, StaffService.ToDto(staff), access);
    }
}
