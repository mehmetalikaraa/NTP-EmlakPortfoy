using System.Net;

namespace Emlak.Data.YapayZeka;

internal static class HttpYardimci
{
    /// <summary>İsteği gönderir, başarısızlıkları Türkçe YapayZekaHatasi'na çevirir. Yanıt gövdesi hata mesajına konmaz.</summary>
    public static async Task<string> GonderAsync(HttpClient http, HttpRequestMessage istek, string saglayici, CancellationToken ct)
    {
        HttpResponseMessage yanit;
        try
        {
            yanit = await http.SendAsync(istek, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new YapayZekaHatasi($"{saglayici} yanıt vermedi (zaman aşımı). Lütfen tekrar deneyin.");
        }
        catch (HttpRequestException)
        {
            throw new YapayZekaHatasi($"{saglayici} servisine bağlanılamadı. İnternet bağlantınızı kontrol edin.");
        }

        using (yanit)
        {
            if (!yanit.IsSuccessStatusCode)
            {
                var kod = (int)yanit.StatusCode;
                var neden = yanit.StatusCode switch
                {
                    HttpStatusCode.BadRequest => "istek geçersiz",
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "API anahtarı geçersiz veya yetkisiz",
                    HttpStatusCode.NotFound => "model veya adres bulunamadı",
                    HttpStatusCode.TooManyRequests => "istek sınırı aşıldı, biraz bekleyip tekrar deneyin",
                    >= HttpStatusCode.InternalServerError => "servis geçici olarak kullanılamıyor",
                    _ => "istek reddedildi"
                };
                throw new YapayZekaHatasi($"{saglayici} hatası (HTTP {kod}): {neden}.");
            }
            try
            {
                return await yanit.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new YapayZekaHatasi($"{saglayici} yanıt vermedi (zaman aşımı). Lütfen tekrar deneyin.");
            }
            catch (HttpRequestException)
            {
                throw new YapayZekaHatasi($"{saglayici} yanıtı okunamadı.");
            }
        }
    }
}
