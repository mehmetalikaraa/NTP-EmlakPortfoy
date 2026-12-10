using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Emlak.Shared;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Npgsql;

namespace Emlak.Api.Tests;

/// <summary>
/// Gerçek PostgreSQL'e (emlak_test) karşı uygulamayı ayağa kaldırır. Bağlantı: EMLAK_TEST_DB ortam değişkeni;
/// yoksa src/Emlak.Api/appsettings.Development.json içindeki bağlantı dizesinin veritabanı adı emlak_test yapılarak kullanılır.
/// DİKKAT: başlangıçta hedef veritabanının public şeması SİLİNİP yeniden oluşturulur.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminSifre = "test-sifre-123";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly string _depo = Path.Combine(Path.GetTempPath(), "emlak-test-" + Guid.NewGuid().ToString("N"));

    public ApiFactory()
    {
        var cs = BaglantiBul();
        using (var c = new NpgsqlConnection(cs))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "DROP SCHEMA public CASCADE; CREATE SCHEMA public;";
            cmd.ExecuteNonQuery();
        }
        // Program.cs yapılandırmayı doğrudan okuduğu için ortam değişkenleriyle verilir.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", cs);
        Environment.SetEnvironmentVariable("Jwt__Key", "test-anahtari-en-az-otuz-iki-karakter-uzunlukta!");
        Environment.SetEnvironmentVariable("Seed__AdminSifre", AdminSifre);
        Environment.SetEnvironmentVariable("Seed__OrnekVeri", "false");
        Environment.SetEnvironmentVariable("Depolama__Yol", _depo);
        Environment.SetEnvironmentVariable("Logging__LogLevel__Microsoft.EntityFrameworkCore", "Warning");
        Environment.SetEnvironmentVariable("RateLimit__randevu", "1000");
        Environment.SetEnvironmentVariable("RateLimit__favori", "1000");
        Environment.SetEnvironmentVariable("RateLimit__giris", "1000");
        Environment.SetEnvironmentVariable("RateLimit__bekleyenTalep", "1000");
    }

    private static string BaglantiBul()
    {
        var env = Environment.GetEnvironmentVariable("EMLAK_TEST_DB");
        if (!string.IsNullOrWhiteSpace(env)) return env;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var f = Path.Combine(d.FullName, "src", "Emlak.Api", "appsettings.Development.json");
            if (!File.Exists(f)) continue;
            using var doc = JsonDocument.Parse(File.ReadAllText(f));
            var cs = doc.RootElement.GetProperty("ConnectionStrings").GetProperty("Default").GetString()!;
            return new NpgsqlConnectionStringBuilder(cs) { Database = "emlak_test" }.ToString();
        }
        throw new InvalidOperationException("Test veritabanı bağlantısı bulunamadı: EMLAK_TEST_DB ortam değişkenini ayarlayın.");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Testing");

    public async Task<HttpClient> GirisliIstemciAsync()
    {
        var client = CreateClient();
        var r = await client.PostAsJsonAsync("/api/auth/login", new GirisDto("admin", AdminSifre), Json);
        r.EnsureSuccessStatusCode();
        var token = (await r.Content.ReadFromJsonAsync<TokenDto>(Json))!.Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { if (Directory.Exists(_depo)) Directory.Delete(_depo, true); } catch (IOException) { }
    }
}

[CollectionDefinition("api")]
public class ApiKoleksiyonu : ICollectionFixture<ApiFactory> { }
