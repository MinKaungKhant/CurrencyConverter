using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace CurrencyConverter.Tests;

public static class JwtTokenHelper
{
    public static string CreateToken(
        string issuer,
        string audience,
        string key,
        string clientId,
        IEnumerable<string>? roles = null,
        DateTime? expiresUtc = null)
    {
        var claims = new List<Claim>
        {
            new("clientId", clientId)
        };

        if (roles is not null)
        {
            claims.AddRange(roles.Select(role => new Claim("role", role)));
        }

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresUtc ?? DateTime.UtcNow.AddHours(1),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
