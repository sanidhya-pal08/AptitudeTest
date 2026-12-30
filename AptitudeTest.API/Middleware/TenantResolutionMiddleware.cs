using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Http;
using System;
using System.Text.Json;
using System.Threading.Tasks;

namespace AptitudeTest.API.Middleware
{
    public class TenantResolutionMiddleware
    {
        private readonly RequestDelegate _next;

        public TenantResolutionMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(
            HttpContext context,
            ITenantService tenantService,
            ITenantLookupService tenantLookup)
        {
            if (context.User?.Identity?.IsAuthenticated != true)
            {
                await _next(context);
                return;
            }

            bool isSuperAdmin = context.User.IsInRole(AppRoles.SuperAdmin);
            var claimTenantId = context.User.FindFirst("tenant_id")?.Value;
            var actAsTenantHeader = context.Request.Headers["X-Act-As-Tenant"].ToString().Trim();
            var explicitTenantHeader = context.Request.Headers["X-Tenant-Id"].ToString().Trim();

            if (!string.IsNullOrWhiteSpace(actAsTenantHeader))
            {
                await WriteJsonErrorAsync(
                    context,
                    StatusCodes.Status403Forbidden,
                    "Opening or inspecting organization workspaces is disabled.");
                return;
            }

            if (isSuperAdmin)
            {
                using (tenantService.BeginPlatformBypass())
                {
                    await _next(context);
                }
                return;
            }

            if (string.IsNullOrWhiteSpace(claimTenantId))
            {
                await WriteJsonErrorAsync(context, StatusCodes.Status401Unauthorized, "Tenant claim is missing from authentication token.");
                return;
            }

            var tenant = await tenantLookup.ResolveTenantAsync(claimTenantId);
            if (tenant == null)
            {
                await WriteJsonErrorAsync(context, StatusCodes.Status403Forbidden, "Organization does not exist.");
                return;
            }

            if (!tenant.IsActive)
            {
                await WriteJsonErrorAsync(context, StatusCodes.Status403Forbidden, "This organization has been suspended. Please contact support.");
                return;
            }

            if (!string.IsNullOrWhiteSpace(explicitTenantHeader))
            {
                var headerTenant = await tenantLookup.ResolveTenantAsync(explicitTenantHeader);
                if (headerTenant == null || !string.Equals(headerTenant.Slug, tenant.Slug, StringComparison.OrdinalIgnoreCase))
                {
                    await WriteJsonErrorAsync(context, StatusCodes.Status403Forbidden, "Requested organization header does not match authenticated tenant.");
                    return;
                }
            }

            using (tenantService.BeginScopedTenant(tenant.Slug, tenant.Name, allowGlobalQuestionBank: true))
            {
                await _next(context);
            }
        }

        private static async Task WriteJsonErrorAsync(HttpContext context, int statusCode, string message)
        {
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new { Error = message }));
        }
    }
}
