using AptitudeTest.Shared.DTOs;

namespace AptitudeTest.Shared.Interfaces
{
    public interface IAuthService
    {
        Task<string> RegisterAsync(RegisterRequestDto request);
        Task<LoginResponseDto> LoginAsync(LoginRequestDto request);
        Task<bool> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword);
    }
}



