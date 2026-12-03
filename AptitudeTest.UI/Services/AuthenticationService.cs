using AptitudeTest.Shared.DTOs;
using Microsoft.AspNetCore.Components.Authorization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;

namespace AptitudeTest.UI.Services
{
    public class AuthenticationService
    {
        private readonly HttpClient _httpClient;
        private readonly AuthenticationStateProvider _authStateProvider;
        private readonly TabSessionStorageService _sessionStorage;
        private readonly UserProfileStateService _profileState;

        public AuthenticationService(HttpClient httpClient,
                                   AuthenticationStateProvider authStateProvider,
                                   TabSessionStorageService sessionStorage,
                                   UserProfileStateService profileState)
        {
            _httpClient = httpClient;
            _authStateProvider = authStateProvider;
            _sessionStorage = sessionStorage;
            _profileState = profileState;
        }

        public async Task<string?> LoginAsync(LoginRequestDto loginModel)
        {
            var response = await _httpClient.PostAsJsonAsync("api/Auth/Login", loginModel);

            if (!response.IsSuccessStatusCode)
            {
                var errorResult = await response.Content.ReadAsStringAsync();
                return errorResult;
            }

            var result = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
            if (result == null || string.IsNullOrWhiteSpace(result.JwtToken))
            {
                return "Invalid authentication response from server.";
            }

            await _sessionStorage.SetAuthTokenAsync(result.JwtToken);
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", result.JwtToken);
            ((CustomAuthStateProvider)_authStateProvider).MarkUserAsAuthenticated(result.JwtToken);

            return null; // Null means success
        }

        public async Task LogoutAsync()
        {
            await _sessionStorage.RemoveAuthTokenAsync();
            _httpClient.DefaultRequestHeaders.Authorization = null;
            ((CustomAuthStateProvider)_authStateProvider).MarkUserAsLoggedOut();
            await _profileState.InitializeAsync(new ClaimsPrincipal(new ClaimsIdentity()));
        }
    }
}
