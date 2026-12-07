using System.Security.Claims;
using System.Text;
using Hrlms.Api.Models;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Hrlms.Api.Services;

public class TokenService(IConfiguration config)
{
    /// <summary>Tạo JWT. Các claim: aid (Account.Id), eid (Employee.Id), role, mcp (phải đổi mật khẩu).</summary>
    public string Create(Account acc, Employee emp)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var hours = config.GetValue("Jwt:ExpireHours", 8);

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("aid", acc.Id.ToString()),
                new Claim("eid", emp.Id.ToString()),
                new Claim(ClaimTypes.Name, emp.FullName),
                new Claim(ClaimTypes.Role, acc.Role),
                new Claim("mcp", acc.MustChangePassword ? "1" : "0")
            }),
            Issuer = config["Jwt:Issuer"],
            Audience = config["Jwt:Audience"],
            Expires = DateTime.UtcNow.AddHours(hours),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
