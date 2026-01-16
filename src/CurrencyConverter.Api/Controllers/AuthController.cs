using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace CurrencyConverter.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;

    public AuthController(IConfiguration configuration, IWebHostEnvironment environment)
    {
        _configuration = configuration;
        _environment = environment;
    }

    [HttpPost("token")]
    public ActionResult<TokenResponse> CreateToken([FromBody] TokenRequest request)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        if (request is null || string.IsNullOrWhiteSpace(request.ClientId))
        {
            return BadRequest("clientId is required.");
        }

        string rolesValue = request.Roles?.Trim() ?? string.Empty;
        string[] roles = rolesValue
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (roles.Length == 0)
        {
            return BadRequest("At least one role is required.");
        }

        string issuer = _configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException("Jwt:Issuer configuration is missing.");
        string audience = _configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException("Jwt:Audience configuration is missing.");
        string key = _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Jwt:Key configuration is missing.");

        var claims = new List<Claim>
        {
            new("clientId", request.ClientId)
        };
        claims.AddRange(roles.Select(role => new Claim("role", role)));

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        DateTime expiresUtc = DateTime.UtcNow.AddMinutes(request.ExpiresMinutes ?? 60);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresUtc,
            signingCredentials: credentials);

        string jwt = new JwtSecurityTokenHandler().WriteToken(token);

        return Ok(new TokenResponse
        {
            Token = jwt,
            ExpiresUtc = expiresUtc
        });
    }
}

public sealed record TokenRequest
{
    public string ClientId { get; init; } = string.Empty;
    public string Roles { get; init; } = string.Empty;
    public int? ExpiresMinutes { get; init; }
}

public sealed record TokenResponse
{
    public string Token { get; init; } = string.Empty;
    public DateTime ExpiresUtc { get; init; }
}
