using AptitudeTest.Shared.DTOs;

namespace AptitudeTest.Shared.Interfaces
{
    public interface IQuestionService
    {
        Task<IEnumerable<QuestionResponseDto>> GetAllQuestionsAsync(bool includeSoftDeleted = false);
        Task<PagedQuestionsResponseDto> GetQuestionsPagedAsync(
            bool includeSoftDeleted,
            string difficulty,
            string? category,
            string? subTopic,
            string? statusFilter,
            string? search,
            int page,
            int pageSize);
        Task<QuestionResponseDto?> GetQuestionByIdAsync(Guid questionId);
        Task<QuestionResponseDto> CreateQuestionAsync(QuestionCreateDto dto);
        Task<QuestionResponseDto?> UpdateQuestionAsync(Guid questionId, QuestionCreateDto dto);
        Task<QuestionResponseDto?> ToggleQuestionStatusAsync(Guid questionId);
        Task<(bool Success, string Message)> DeleteQuestionAsync(Guid questionId);
        Task<BulkQuestionUploadResultDto> BulkUploadQuestionsAsync(Stream fileStream, string fileName);
        Task<List<CurriculumCategoryDto>> GetCurriculumAsync();
    }
}
