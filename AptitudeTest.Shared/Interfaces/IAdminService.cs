using AptitudeTest.Shared.DTOs;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AptitudeTest.Shared.Interfaces
{
    public interface IAdminService
    {
        Task<List<CandidateSummaryDto>> GetCandidatesAsync();
        Task<List<UserSummaryDto>> GetAllUsersAsync();
        Task<AdminDashboardActivityDto> GetDashboardActivityAsync();
    }
}
