using Microsoft.JSInterop;
using System.Security.Claims;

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
        public string RoleText { get; private set; } = "Pro Member";
        public bool IsAdmin { get; private set; } = false;
        public bool IsInitialized { get; private set; } = false;

        public UserProfileStateService(IJSRuntime jsRuntime)
        {
            _jsRuntime = jsRuntime;
        }

        public async Task InitializeAsync(ClaimsPrincipal user)
        {
            if (user?.Identity == null || !user.Identity.IsAuthenticated)
            {
                DisplayName = "Guest User";
                RoleText = "Standard";
                Initials = "G";
                CustomAvatar = null;
                NotifyStateChanged();
                return;
            }

            UserEmail = user.FindFirst(ClaimTypes.Email)?.Value 
                        ?? user.FindFirst("email")?.Value 
                        ?? user.Identity.Name 
                        ?? "user@test.com";

            IsAdmin = user.IsInRole("Admin");
            RoleText = IsAdmin ? "Admin Member" : "Pro Member";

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

            // Load saved avatar preferences from localStorage
            try
            {
                var savedImg = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", $"avatar_img_{UserEmail}");
                if (!string.IsNullOrEmpty(savedImg))
                {
                    CustomAvatar = savedImg;
                }
                else
                {
                    CustomAvatar = null;
                }

                var savedPreset = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", $"avatar_preset_{UserEmail}");
                if (!string.IsNullOrEmpty(savedPreset))
                {
                    SelectedPresetGradient = savedPreset;
                }
            }
            catch
            {
                // In case of storage access restriction
            }

            IsInitialized = true;
            NotifyStateChanged();
        }

        public async Task SetCustomAvatarAsync(string base64)
        {
            CustomAvatar = base64;
            try
            {
                await _jsRuntime.InvokeVoidAsync("localStorage.setItem", $"avatar_img_{UserEmail}", base64);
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
                await _jsRuntime.InvokeVoidAsync("localStorage.setItem", $"avatar_preset_{UserEmail}", gradient);
                await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", $"avatar_img_{UserEmail}");
            }
            catch { }

            NotifyStateChanged();
        }

        public async Task RemoveCustomAvatarAsync()
        {
            CustomAvatar = null;
            try
            {
                await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", $"avatar_img_{UserEmail}");
            }
            catch { }

            NotifyStateChanged();
        }

        private void NotifyStateChanged() => OnChange?.Invoke();
    }
}
