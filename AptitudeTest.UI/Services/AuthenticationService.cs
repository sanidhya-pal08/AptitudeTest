using AptitudeTest.Shared.DTOs;
using Microsoft.AspNetCore.Components.Authorization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace AptitudeTest.UI.Services
{
    public sealed class AuthLoginOutcome
    {
        public bool Succeeded { get; init; }
        public string? ErrorMessage { get; init; }
        public string Role { get; init; } = string.Empty;
    }

    public class AuthenticationService
    {
        private readonly HttpClient _httpClient;
        private readonly AuthenticationStateProvider _authStateProvider;
        private readonly TabSessionStorageService _sessionStorage;
        private readonly UserProfileStateService _profileState;

        public AuthenticationService(
            HttpClient httpClient,
            AuthenticationStateProvider authStateProvider,
            TabSessionStorageService sessionStorage,
            UserProfileStateService profileState)
        {
            _httpClient = httpClient;
            _authStateProvider = authStateProvider;
            _sessionStorage = sessionStorage;
            _profileState = profileState;
        }

        public async Task<AuthLoginOutcome> LoginWithOutcomeAsync(LoginRequestDto loginModel)
        {
            var response = await _httpClient.PostAsJsonAsync("api/Auth/Login", loginModel);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                return new AuthLoginOutcome
                {
                    Succeeded = false,
                    ErrorMessage = ExtractErrorMessage(errorBody, "Invalid login credentials.")
                };
            }

            var result = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
            if (result == null)
            {
                return new AuthLoginOutcome { Succeeded = false, ErrorMessage = "Invalid authentication response from server." };
            }

            if (string.IsNullOrWhiteSpace(result.JwtToken))
            {
                return new AuthLoginOutcome { Succeeded = false, ErrorMessage = "Authentication token missing in server response." };
            }

            await _sessionStorage.SetAuthTokenAsync(result.JwtToken);
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", result.JwtToken);
            ((CustomAuthStateProvider)_authStateProvider).MarkUserAsAuthenticated(result.JwtToken);

            var authState = await _authStateProvider.GetAuthenticationStateAsync();
            await _profileState.InitializeAsync(authState.User);

            return new AuthLoginOutcome
            {
                Succeeded = true,
                Role = result.Role
            };
        }

        public async Task LogoutAsync()
        {
            await _sessionStorage.RemoveAuthTokenAsync();
            _httpClient.DefaultRequestHeaders.Authorization = null;
            ((CustomAuthStateProvider)_authStateProvider).MarkUserAsLoggedOut();
            await _profileState.InitializeAsync(new ClaimsPrincipal(new ClaimsIdentity()));
        }

        public static string ExtractErrorMessage(string rawBody, string fallback = "Request failed.")
        {
            if (string.IsNullOrWhiteSpace(rawBody))
                return fallback;

            try
            {
                using var doc = JsonDocument.Parse(rawBody);
                if (doc.RootElement.TryGetProperty("error", out var errProp) ||
                    doc.RootElement.TryGetProperty("Error", out errProp))
                {
                    return errProp.GetString() ?? rawBody;
                }
            }
            catch { }

            return rawBody;
        }
    }
}
