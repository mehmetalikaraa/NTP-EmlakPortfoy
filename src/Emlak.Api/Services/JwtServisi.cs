using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Emlak.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace Emlak.Api.Services;

public class JwtAyarlari
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "emlak-api";
    public string Audience { get; set; } = "emlak-istemci";
    public int GecerlilikSaat { get; set; } = 8;
}

public class JwtServisi
{
    private readonly JwtAyarlari _a;
    private readonly TimeProvider _zaman;
    public JwtServisi(JwtAyarlari a, TimeProvider zaman) { _a = a; _zaman = zaman; }

    public static SymmetricSecurityKey AnahtarOlustur(string key) => new(Encoding.UTF8.GetBytes(key));

    public (string Token, DateTime BitisUtc) Uret(Kullanici k)
    {
        var bitis = _zaman.GetUtcNow().UtcDateTime.AddHours(_a.GecerlilikSaat);
        var token = new JwtSecurityToken(
            _a.Issuer, _a.Audience,
            new[] { new Claim(JwtRegisteredClaimNames.Sub, k.Id.ToString()), new Claim(ClaimTypes.Name, k.AdSoyad) },
            expires: bitis,
            signingCredentials: new SigningCredentials(AnahtarOlustur(_a.Key), SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(token), bitis);
    }
}
