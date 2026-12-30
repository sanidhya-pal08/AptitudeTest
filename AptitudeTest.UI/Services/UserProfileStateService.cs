using AptitudeTest.Shared.Constants;
using Microsoft.JSInterop;
using System;
using System.Security.Claims;
using System.Threading.Tasks;

namespace AptitudeTest.UI.Services
{
    public class UserProfileStateService
    {
        private readonly IJSRuntime _jsRuntime;

        public event Action? OnChange;

        public string? CustomAvatar { get; private set; }
        public string SelectedPresetGradient { get; private set; } = "bg-gradient-to-tr from-brand to-violet-500";
        public string UserEmail { get; private set; } = "user@test.com";
        public string DisplayName { get; private set; } = "User";
        public string Initials { get; private set; } = "U";
        public string RoleText { get; private set; } = "Candidate";
        public string TenantId { get; private set; } = AppRoles.DefaultTenantSlug;
        public string TenantName { get; private set; } = "Default Organization";
        public bool IsSuperAdmin { get; private set; } = false;
        public bool IsTenantAdmin { get; private set; } = false;
        public bool IsAdmin => IsSuperAdmin || IsTenantAdmin;
        public bool IsInitialized { get; private set; } = false;

        public UserProfileStateService(IJSRuntime jsRuntime)
        {
            _jsRuntime = jsRuntime;
        }

        private string ImageStorageKey => $"avatar_img_{TenantId}_{UserEmail}";
        private string PresetStorageKey => $"avatar_preset_{TenantId}_{UserEmail}";

        public async Task InitializeAsync(ClaimsPrincipal user)
        {
            if (user?.Identity == null || !user.Identity.IsAuthenticated)
            {
                DisplayName = "Guest User";
                RoleText = "Guest";
                Initials = "G";
                TenantId = string.Empty;
                TenantName = string.Empty;
                IsSuperAdmin = false;
                IsTenantAdmin = false;
                CustomAvatar = null;
                IsInitialized = false;
                NotifyStateChanged();
                return;
            }

            UserEmail = user.FindFirst(ClaimTypes.Email)?.Value
                        ?? user.FindFirst("email")?.Value
                        ?? user.Identity.Name
                        ?? "user@test.com";

            TenantId = user.FindFirst("tenant_id")?.Value ?? AppRoles.DefaultTenantSlug;
            TenantName = user.FindFirst("tenant_name")?.Value ?? string.Empty;
            if (string.IsNullOrWhiteSpace(TenantName))
            {
                TenantName = string.Equals(TenantId, AppRoles.PlatformTenantId, StringComparison.OrdinalIgnoreCase)
                    ? "Platform Administration"
                    : TenantId;
            }

            IsSuperAdmin = user.IsInRole(AppRoles.SuperAdmin);
            IsTenantAdmin = user.IsInRole(AppRoles.TenantAdmin) || user.IsInRole("Admin");

            RoleText = IsSuperAdmin
                ? "Super Admin"
                : (IsTenantAdmin ? "Tenant Admin" : "Candidate");

            var rawName = user.Identity.Name ?? user.FindFirst(ClaimTypes.Name)?.Value;
            if (!string.IsNullOrWhiteSpace(rawName) && !rawName.Contains('@'))
            {
                DisplayName = rawName;
            }
            else if (!string.IsNullOrWhiteSpace(UserEmail))
            {
                var prefix = UserEmail.Split('@')[0];
                DisplayName = char.ToUpper(prefix[0]) + (prefix.Length > 1 ? prefix.Substring(1) : "");
            }
            else
            {
                DisplayName = "User";
            }

            Initials = !string.IsNullOrEmpty(DisplayName)
                ? DisplayName.Substring(0, 1).ToUpperInvariant()
                : (!string.IsNullOrEmpty(UserEmail) ? UserEmail.Substring(0, 1).ToUpperInvariant() : "U");

            try
            {
                var savedImg = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", ImageStorageKey);
                CustomAvatar = !string.IsNullOrEmpty(savedImg) ? savedImg : null;

                var savedPreset = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", PresetStorageKey);
                if (!string.IsNullOrEmpty(savedPreset))
                {
                    SelectedPresetGradient = savedPreset;
                }
            }
            catch
            {
            }

            IsInitialized = true;
            NotifyStateChanged();
        }

        public async Task SetCustomAvatarAsync(string base64)
        {
            CustomAvatar = base64;
            try
            {
                await _jsRuntime.InvokeVoidAsync("localStorage.setItem", ImageStorageKey, base64);
            }
            catch { }

            NotifyStateChanged();
        }

        public async Task SetPresetGradientAsync(string gradient)
        {
            SelectedPresetGradient = gradient;
            CustomAvatar = null;
            try
            {
                await _jsRuntime.InvokeVoidAsync("localStorage.setItem", PresetStorageKey, gradient);
                await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", ImageStorageKey);
            }
            catch { }

            NotifyStateChanged();
        }

        public async Task RemoveCustomAvatarAsync()
        {
            CustomAvatar = null;
            try
            {
                await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", ImageStorageKey);
            }
            catch { }

            NotifyStateChanged();
        }

        private void NotifyStateChanged() => OnChange?.Invoke();
    }
}
