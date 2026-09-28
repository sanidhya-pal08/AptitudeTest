using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace AptitudeTest.Infrastructure.Services
{
    public class TenantService : ITenantService
    {
        private readonly IHttpContextAccessor _httpContextAccessor;
        private string _tenantId;

        public TenantService(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public string GetTenantId()
        {
            // If it was manually set (e.g. background job), return it
            if (!string.IsNullOrEmpty(_tenantId))
                return _tenantId;

            // Otherwise, get it from the current user's claims
            var claim = _httpContextAccessor.HttpContext?.User?.FindFirst("tenant_id");
            return claim?.Value ?? string.Empty;
        }

        public void SetTenantId(string tenantId)
        {
            _tenantId = tenantId;
        }
    }
}
