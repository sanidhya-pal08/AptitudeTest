using AptitudeTest.Shared.DTOs;
using System;
using System.Threading.Tasks;

namespace AptitudeTest.Shared.Interfaces
{
    public interface IDashboardService
    {
        Task<DashboardResponseDto> GetCandidateDashboardAsync(Guid candidateUserId);
    }
}
