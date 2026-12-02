using AptitudeTest.Shared.DTOs;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AptitudeTest.Shared.Interfaces
{
    public interface IAdminService
    {
        Task<List<CandidateSummaryDto>> GetCandidatesAsync();
        Task<List<UserSummaryDto>> GetAllUsersAsync();
        Task<AdminDashboardActivityDto> GetDashboardActivityAsync();
        Task<PagedCandidateTestHistoryDto> GetCandidateTestHistoryPagedAsync(
            Guid candidateUserId,
            string filter,
            int page,
            int pageSize);
        Task<PagedUsersResponseDto> GetUsersPagedAsync(
            string role,
            string? search,
            int page,
            int pageSize);
    }
}
