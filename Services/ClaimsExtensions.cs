using System.Security.Claims;

namespace ClickEntrega.Services
{
    public static class ClaimsExtensions
    {
        public static int? GetCompanyId(this ClaimsPrincipal user)
        {
            var claim = user.FindFirst("companyId")?.Value;
            return int.TryParse(claim, out var companyId) ? companyId : null;
        }

        public static int? GetClientId(this ClaimsPrincipal user)
        {
            var claim = user.FindFirst("clientId")?.Value;
            return int.TryParse(claim, out var clientId) ? clientId : null;
        }
    }
}
