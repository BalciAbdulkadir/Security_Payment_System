using System.Security.Claims;

namespace Gos_deneme.Helpers
{
    public static class KullaniciUzantilari
    {
        // Giriş yapmış kullanıcının ID'si (kimlik çerezindeki NameIdentifier claim'i).
        // [Authorize] olan action'larda her zaman doludur.
        public static int KullaniciId(this ClaimsPrincipal user) =>
            int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? throw new InvalidOperationException("Giriş yapılmamış."));
    }
}
