using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Emlak.Api.Pages;

public class HataModel : PageModel
{
    public int Kod { get; private set; }
    public void OnGet(int kod)
    {
        Kod = kod is >= 400 and < 600 ? kod : 404;
        Response.StatusCode = Kod;   // doğrudan açılırsa da doğru durum kodu
    }
}
