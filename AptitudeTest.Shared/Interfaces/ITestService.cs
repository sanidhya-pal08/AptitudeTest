using AptitudeTest.Shared.DTOs;
using System.Threading.Tasks;

namespace AptitudeTest.Shared.Interfaces
{
    public interface ITestService
    {
        Task<string> CreateAndAssignTestAsync(CreateTestRequestDto request, Guid adminUserId);
    }
}
