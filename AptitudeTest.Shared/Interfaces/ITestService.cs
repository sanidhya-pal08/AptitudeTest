using AptitudeTest.Shared.DTOs;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;

namespace AptitudeTest.Shared.Interfaces
{
    public interface ITestService
    {
        Task<string> CreateAndAssignTestAsync(CreateTestRequestDto request, Guid adminUserId);
        Task<Guid> StartTestFromConfigurationAsync(Guid configId, Guid candidateUserId);
        Task<TestResponseDto> GetTestForCandidateAsync(Guid testId, Guid candidateUserId);
        Task<List<TestResponseDto>> GetAssignedTestsAsync(Guid candidateUserId);
        Task<TestResultDto> SubmitTestAsync(Guid testId, Guid candidateUserId, SubmitTestRequestDto request);
        Task SaveProgressAnswerAsync(Guid testId, Guid candidateUserId, SaveAnswerRequestDto request);
        Task ToggleQuestionFlagAsync(Guid testId, Guid candidateUserId, ToggleFlagRequestDto request);
        Task ReorderQuestionsAsync(Guid testId, Guid candidateUserId, ReorderQuestionsRequestDto request);
        Task<TestReviewDto> GetTestReviewAsync(Guid testId, Guid candidateUserId, bool isAdmin = false);
        Task<IntegrityEventResponseDto> ReportIntegrityEventAsync(Guid testId, Guid candidateUserId, ReportIntegrityEventDto request);
    }
}
