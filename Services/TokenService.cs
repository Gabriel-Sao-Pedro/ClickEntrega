using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace ClickEntrega.Services
{
    public interface ITokenService
    {
        string GenerateClientToken(int clientId, string email);
        string GenerateCompanyToken(int companyId, string companyName);
    }

    public class TokenService : ITokenService
    {
        private readonly string _key;
        private readonly string _issuer;
        private readonly string _audience;

        public TokenService(string key, string issuer, string audience)
        {
            _key = key;
            _issuer = issuer;
            _audience = audience;
        }

        public string GenerateClientToken(int clientId, string email)
        {
            return GenerateToken(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, clientId.ToString()),
                new Claim(ClaimTypes.Role, "client"),
                new Claim("clientId", clientId.ToString()),
                new Claim(ClaimTypes.Email, email)
            });
        }

        public string GenerateCompanyToken(int companyId, string companyName)
        {
            return GenerateToken(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, companyId.ToString()),
                new Claim(ClaimTypes.Role, "admin"),
                new Claim("companyId", companyId.ToString()),
                new Claim(ClaimTypes.Name, companyName)
            });
        }

        private string GenerateToken(IEnumerable<Claim> claims)
        {
            var credentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_key)),
                SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _issuer,
                audience: _audience,
                claims: claims,
                expires: DateTime.UtcNow.AddHours(8),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
