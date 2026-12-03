using Microsoft.JSInterop;

namespace AptitudeTest.UI.Services
{
    /// <summary>
    /// Stores the JWT auth token in browser sessionStorage so logins remain isolated per tab
    /// while surviving page reloads within the same tab.
    /// </summary>
    public class TabSessionStorageService
    {
        private const string AuthTokenKey = "authToken";
        private readonly IJSRuntime _jsRuntime;
        private bool _legacyTokenCleared;

        public TabSessionStorageService(IJSRuntime jsRuntime)
        {
            _jsRuntime = jsRuntime;
        }

        public async Task<string?> GetAuthTokenAsync()
        {
            return await _jsRuntime.InvokeAsync<string?>("sessionStorage.getItem", AuthTokenKey);
        }

        public async Task SetAuthTokenAsync(string token)
        {
            await _jsRuntime.InvokeVoidAsync("sessionStorage.setItem", AuthTokenKey, token);
            await ClearLegacyLocalTokenAsync();
        }

        public async Task RemoveAuthTokenAsync()
        {
            await _jsRuntime.InvokeVoidAsync("sessionStorage.removeItem", AuthTokenKey);
            await ClearLegacyLocalTokenAsync();
        }

        public async Task ClearLegacyLocalTokenOnceAsync()
        {
            if (_legacyTokenCleared)
                return;

            _legacyTokenCleared = true;
            await ClearLegacyLocalTokenAsync();
        }

        public async Task ClearLegacyLocalTokenAsync()
        {
            try
            {
                await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", AuthTokenKey);
            }
            catch
            {
                // Ignore if browser storage access is restricted.
            }
        }
    }
}
