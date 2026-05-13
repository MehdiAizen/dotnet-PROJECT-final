using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace VaccinationCenter.Services
{
    public class JwtTokenService
    {
        private readonly IConfiguration _config;
        private readonly ConcurrentDictionary<string, long> _blacklist = new();

        public JwtTokenService(IConfiguration config) => _config = config;

        private SymmetricSecurityKey GetKey()
        {
            var secret = _config["Jwt:Secret"]
                ?? throw new InvalidOperationException("Jwt:Secret manquant dans appsettings.json");
            if (secret.Length < 32)
                throw new InvalidOperationException("Jwt:Secret trop court (32 chars minimum)");
            return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        }

        public string GenerateToken(string username, string role)
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.Name, username),
                new Claim(ClaimTypes.Role, role),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var expiryMinutes = int.Parse(_config["Jwt:ExpirationMinutes"] ?? "60");

            var token = new JwtSecurityToken(
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(expiryMinutes),
                signingCredentials: new SigningCredentials(GetKey(), SecurityAlgorithms.HmacSha256)
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        public string GenerateRefreshToken(string username, string role)
        {
            var expiryMinutes = int.Parse(_config["Jwt:RefreshExpirationMinutes"] ?? "10080");

            var claims = new[]
            {
                new Claim(ClaimTypes.Name, username),
                new Claim(ClaimTypes.Role, role),
                new Claim("type", "refresh"),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            var token = new JwtSecurityToken(
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(expiryMinutes),
                signingCredentials: new SigningCredentials(GetKey(), SecurityAlgorithms.HmacSha256)
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        public ClaimsPrincipal? ValidateToken(string token, bool allowExpired = false)
        {
            if (IsBlacklisted(token)) return null;

            var handler = new JwtSecurityTokenHandler();
            var parameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = GetKey(),
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = !allowExpired,
                ClockSkew = TimeSpan.Zero
            };

            try
            {
                return handler.ValidateToken(token, parameters, out _);
            }
            catch { return null; }
        }

        public void RevokeToken(string token)
        {
            var jti = GetJti(token);
            var expiry = GetExpiry(token);
            if (jti != null && expiry != null)
                _blacklist[jti] = new DateTimeOffset(expiry.Value).ToUnixTimeMilliseconds();
        }

        private bool IsBlacklisted(string token)
        {
            var jti = GetJti(token);
            if (jti == null || !_blacklist.TryGetValue(jti, out var expMs)) return false;

            if (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() > expMs)
            {
                _blacklist.TryRemove(jti, out _);
                return false;
            }
            return true;
        }

        private string? GetJti(string token)
        {
            try { return new JwtSecurityTokenHandler().ReadJwtToken(token).Id; }
            catch { return null; }
        }

        private DateTime? GetExpiry(string token)
        {
            try { return new JwtSecurityTokenHandler().ReadJwtToken(token).ValidTo; }
            catch { return null; }
        }
    }
}