using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Emlak.Api.Endpoints;
using Emlak.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

var baglanti = BaglantiDizesi.Duzelt(cfg.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default tanımlı değil (ortam değişkeni ConnectionStrings__Default veya appsettings)."));
var jwt = cfg.GetSection("Jwt").Get<JwtAyarlari>() ?? new JwtAyarlari();
if (string.IsNullOrEmpty(jwt.Key) || jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key en az 32 karakter olmalı (ortam değişkeni Jwt__Key).");

builder.Services.AddDbContext<EmlakDbContext>(o => EmlakDbAyarlari.Yapilandir(o, baglanti));
builder.Services.AddEmlakServisleri();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<JwtServisi>();
builder.Services.AddSingleton<EslestirmeServisi>();
builder.Services.AddSingleton(new DepolamaAyarlari { Yol = cfg["Depolama:Yol"] ?? Path.Combine(builder.Environment.ContentRootPath, "veri", "yuklemeler") });
builder.Services.AddSingleton(sp => new DosyaDepolama(sp.GetRequiredService<DepolamaAyarlari>()).VeritabanindanOku(baglanti));
builder.Services.AddSingleton<PortfoyPdfServisi>();
builder.Services.AddRazorPages();
// Razor çıktısında Türkçe karakterler &#x131; gibi kaçışlanmasın.
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(o =>
    o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});
builder.Services.AddProblemDetails();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = jwt.Issuer,
        ValidateAudience = true, ValidAudience = jwt.Audience,
        ValidateLifetime = true, ClockSkew = TimeSpan.FromMinutes(1),
        ValidateIssuerSigningKey = true, IssuerSigningKey = JwtServisi.AnahtarOlustur(jwt.Key)
    };
});
builder.Services.AddAuthorization(o => o.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// Basit IP bazlı sabit pencere sınırlayıcılar (dakikada); sınırlar ayardan okunur.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    void Ekle(string ad, int varsayilan) => o.AddPolicy(ad, http =>
        RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "bilinmiyor",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = cfg.GetValue($"RateLimit:{ad}", varsayilan), Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    Ekle("giris", 10); Ekle("favori", 30); Ekle("randevu", 5);
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<EmlakDbContext>();
    var log = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Baslangic");
    if (cfg.GetValue("Veritabani:SemaOtomatik", true)) await VeritabaniHazirlayici.SemaUygulaAsync(db, log);
    var adminSifre = cfg["Seed:AdminSifre"] ?? (app.Environment.IsDevelopment() ? "admin123" : null);
    await VeritabaniHazirlayici.TohumlaAsync(db, adminSifre, cfg.GetValue("Seed:OrnekVeri", app.Environment.IsDevelopment()), log);
}

app.UseExceptionHandler(h => h.Run(async ctx =>
{
    var hata = ctx.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    var (kod, baslik) = hata switch
    {
        BadHttpRequestException b => (b.StatusCode, "Geçersiz istek."),
        // Başka emlakçının kaydına yazma girişimi (EmlakDbContext sahiplik denetimi).
        Emlak.Data.Hatalar.YetkiHatasi y => (StatusCodes.Status403Forbidden, y.Message),
        Emlak.Data.Hatalar.DogrulamaHatasi d => (StatusCodes.Status400BadRequest, d.Message),
        Emlak.Data.Hatalar.KayitBulunamadiHatasi k => (StatusCodes.Status404NotFound, k.Message),
        Emlak.Data.Hatalar.GecersizIslemHatasi g => (StatusCodes.Status409Conflict, g.Message),
        Emlak.Data.Hatalar.CakismaHatasi c => (StatusCodes.Status409Conflict, c.Message),
        _ => (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu.")
    };
    ctx.Response.StatusCode = kod;
    await Microsoft.AspNetCore.Http.HttpResponseJsonExtensions.WriteAsJsonAsync(ctx.Response, new { title = baslik, detail = baslik, status = kod });
}));
// Telefon paneli (PWA): wwwroot/m altında, /m/ adresinden açılır.
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.Equals("/m", StringComparison.OrdinalIgnoreCase)) { ctx.Response.Redirect("/m/"); return; }
    await next();
});
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = c =>
    {
        // Service worker ve manifest her zaman taze alınsın; böylece kabuk güncellemeleri gecikmez.
        var ad = c.File.Name;
        if (ad is "service-worker.js" or "manifest.webmanifest" or "index.html" or "app.js" or "style.css") c.Context.Response.Headers.CacheControl = "no-cache";
    }
});
// Fotoğraflar: yerel önbellekte yoksa veritabanından okunur (bkz. DosyaDepolama). Yol deseni dışındakiler 404.
app.MapGet("/foto/{**yol}", (string yol, DosyaDepolama depo, HttpContext http) =>
{
    if (VitrinYardimci.FotoUrl(yol) is null || depo.TamYol(yol) is not { } tam || !File.Exists(tam)) return Results.NotFound();
    var tur = Path.GetExtension(tam).ToLowerInvariant() switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
    // Dosya adları benzersiz (guid) ve değişmez; tarayıcı uzun süre önbelleğe alabilir.
    http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    return Results.File(tam, tur);
}).AllowAnonymous();
// Herkese açık site için 404/5xx sayfaları (yalnızca tarayıcı GET istekleri; API, PWA ve dosyalar etkilenmez).
app.UseWhen(c => HttpMethods.IsGet(c.Request.Method)
        && !c.Request.Path.StartsWithSegments("/api") && !c.Request.Path.StartsWithSegments("/m")
        && !c.Request.Path.StartsWithSegments("/foto") && !c.Request.Path.StartsWithSegments("/site")
        && !c.Request.Path.StartsWithSegments("/hata") && !c.Request.Path.Value!.EndsWith("/slotlar") && !c.Request.Path.StartsWithSegments("/favorilerim/liste"),
    b => b.UseStatusCodePagesWithReExecute("/hata/{0}"));
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
// Oturum açmış emlakçının kimliği bu isteğin DbContext'ine verilir: özel kayıtlar filtrelenir, yazmalar sahiplik denetiminden geçer.
app.Use(async (ctx, next) =>
{
    if (int.TryParse(ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                     ?? ctx.User.FindFirst("sub")?.Value, out var emlakciId))
        ctx.RequestServices.GetRequiredService<EmlakDbContext>().AktifEmlakciId = emlakciId;
    await next();
});
app.UseAuthorization();

app.MapRazorPages().AllowAnonymous();
// Tanımsız adresler 401 yerine 404 versin (siteyi gezen ziyaretçi için özel 404 sayfası buradan tetiklenir).
app.MapFallback("{**yol}", () => Results.NotFound()).AllowAnonymous();
app.MapGenel();
app.MapAuth();
var api = app.MapGroup("/api");
api.MapKonum();
api.MapIlanlar();
api.MapMusteriler();
api.MapPortfoyler();
api.MapRandevular();
api.MapPanel();
api.MapSatislar();
api.MapGorusmeler();

app.Run();

public partial class Program { }
