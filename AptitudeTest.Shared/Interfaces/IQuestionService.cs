using AptitudeTest.Shared.DTOs;
namespace AptitudeTest.Shared.Interfaces
{
    public interface IQuestionService
    {
        Task<IEnumerable<QuestionResponseDto>> GetAllQuestionsAsync(bool includeSoftDeleted = false);
        Task<QuestionResponseDto> CreateQuestionAsync(QuestionCreateDto dto);
        Task<QuestionResponseDto?> ToggleQuestionStatusAsync(Guid questionId);
        Task<BulkQuestionUploadResultDto> BulkUploadQuestionsAsync(Stream fileStream, string fileName);
    }
}

