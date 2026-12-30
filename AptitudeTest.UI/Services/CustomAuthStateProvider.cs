using Microsoft.AspNetCore.Components.Authorization;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;

namespace AptitudeTest.UI.Services
{
    public class CustomAuthStateProvider : AuthenticationStateProvider
    {
        private readonly TabSessionStorageService _sessionStorage;
        private readonly HttpClient _httpClient;

        public CustomAuthStateProvider(
            TabSessionStorageService sessionStorage,
            HttpClient httpClient)
        {
            _sessionStorage = sessionStorage;
            _httpClient = httpClient;
        }

        public override async Task<AuthenticationState> GetAuthenticationStateAsync()
        {
            await _sessionStorage.ClearLegacyLocalTokenOnceAsync();
            var savedToken = await _sessionStorage.GetAuthTokenAsync();

            if (string.IsNullOrWhiteSpace(savedToken))
            {
                _httpClient.DefaultRequestHeaders.Authorization = null;
                return AnonymousState();
            }

            try
            {
                var claims = ParseClaimsFromJwt(savedToken).ToList();
                if (IsTokenExpired(claims))
                {
                    await _sessionStorage.RemoveAuthTokenAsync();
                    _httpClient.DefaultRequestHeaders.Authorization = null;
                    return AnonymousState();
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", savedToken);
                return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, "jwt")));
            }
            catch
            {
                await _sessionStorage.RemoveAuthTokenAsync();
                _httpClient.DefaultRequestHeaders.Authorization = null;
                return AnonymousState();
            }
        }

        public void MarkUserAsAuthenticated(string token)
        {
            var authenticatedUser = new ClaimsPrincipal(new ClaimsIdentity(ParseClaimsFromJwt(token), "jwt"));
            var authState = Task.FromResult(new AuthenticationState(authenticatedUser));
            NotifyAuthenticationStateChanged(authState);
        }

        public void MarkUserAsLoggedOut()
        {
            NotifyAuthenticationStateChanged(Task.FromResult(AnonymousState()));
        }

        private static AuthenticationState AnonymousState()
            => new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));

        private static bool IsTokenExpired(IEnumerable<Claim> claims)
        {
            var expValue = claims.FirstOrDefault(c => c.Type == "exp")?.Value;
            if (!long.TryParse(expValue, out var expSeconds))
                return false;

            return DateTimeOffset.FromUnixTimeSeconds(expSeconds) <= DateTimeOffset.UtcNow;
        }

        private static IEnumerable<Claim> ParseClaimsFromJwt(string jwt)
        {
            var claims = new List<Claim>();
            var parts = jwt.Split('.');
            if (parts.Length < 2)
                return claims;

            var payload = parts[1];
            var jsonBytes = ParseBase64WithoutPadding(payload);
            var keyValuePairs = JsonSerializer.Deserialize<Dictionary<string, object>>(jsonBytes);
            if (keyValuePairs == null)
                return claims;

            keyValuePairs.TryGetValue(ClaimTypes.Role, out object? roles);

            if (roles != null)
            {
                var rolesText = roles.ToString() ?? string.Empty;
                if (rolesText.Trim().StartsWith("["))
                {
                    var parsedRoles = JsonSerializer.Deserialize<string[]>(rolesText);
                    if (parsedRoles != null)
                    {
                        foreach (var parsedRole in parsedRoles)
                        {
                            claims.Add(new Claim(ClaimTypes.Role, parsedRole));
                        }
                    }
                }
                else if (!string.IsNullOrWhiteSpace(rolesText))
                {
                    claims.Add(new Claim(ClaimTypes.Role, rolesText));
                }

                keyValuePairs.Remove(ClaimTypes.Role);
            }

            foreach (var kvp in keyValuePairs)
            {
                if (kvp.Value != null)
                {
                    claims.Add(new Claim(kvp.Key, kvp.Value.ToString() ?? string.Empty));
                }
            }

            return claims;
        }

        private static byte[] ParseBase64WithoutPadding(string base64)
        {
            switch (base64.Length % 4)
            {
                case 2: base64 += "=="; break;
                case 3: base64 += "="; break;
            }
            return Convert.FromBase64String(base64);
        }
    }
}
