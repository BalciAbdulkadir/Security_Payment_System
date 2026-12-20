using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Gos_deneme.Filters
{
    // Controller veya action'a erişimi, oturumdaki role göre kısıtlar.
    // Giriş yapılmamışsa giriş sayfasına, rol uymuyorsa 403'e düşer.
    // Not: Bu, session tabanlı mevcut yapıyı korumak için yazılmış basit bir filtredir.
    // Uzun vadede cookie authentication + [Authorize(Roles = ...)] tercih edilmelidir.
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class RolGerekliAttribute : Attribute, IAuthorizationFilter
    {
        private readonly string[] _roller;

        public RolGerekliAttribute(params string[] roller)
        {
            _roller = roller;
        }

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            var session = context.HttpContext.Session;
            var kullaniciId = session.GetString("KullaniciID");
            var rol = session.GetString("Rol");

            if (string.IsNullOrEmpty(kullaniciId) || string.IsNullOrEmpty(rol))
            {
                context.Result = new RedirectToActionResult("GirisYap", "Auth", null);
                return;
            }

            if (_roller.Length > 0 && !_roller.Contains(rol))
            {
                context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
            }
        }
    }
}
