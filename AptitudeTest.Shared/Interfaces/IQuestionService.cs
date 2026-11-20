using AptitudeTest.Shared.DTOs;

namespace AptitudeTest.Shared.Interfaces
{
    public interface IQuestionService
    {
        Task<IEnumerable<QuestionResponseDto>> GetAllQuestionsAsync(bool includeSoftDeleted = false);
        Task<QuestionResponseDto?> GetQuestionByIdAsync(Guid questionId);
        Task<QuestionResponseDto> CreateQuestionAsync(QuestionCreateDto dto);
        Task<QuestionResponseDto?> UpdateQuestionAsync(Guid questionId, QuestionCreateDto dto);
        Task<QuestionResponseDto?> ToggleQuestionStatusAsync(Guid questionId);
        Task<(bool Success, string Message)> DeleteQuestionAsync(Guid questionId);
        Task<BulkQuestionUploadResultDto> BulkUploadQuestionsAsync(Stream fileStream, string fileName);
        Task<List<CurriculumCategoryDto>> GetCurriculumAsync();
    }
}
