using AptitudeTest.Shared.DTOs;
using System;
using System.Threading.Tasks;

namespace AptitudeTest.Shared.Interfaces
{
    public interface IAuthService
    {
        Task<string> RegisterAsync(RegisterRequestDto request, bool callerIsSuperAdmin, string? callerTenantId);
        Task<LoginResponseDto> LoginAsync(LoginRequestDto request);
        Task<bool> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword);
    }
}
