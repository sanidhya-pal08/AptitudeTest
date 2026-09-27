using AptitudeTest.Shared.DTOs;
namespace AptitudeTest.Shared.Interfaces
{
    public interface IQuestionService
    {
        Task<IEnumerable<QuestionResponseDto>> GetAllQuestionsAsync();
        Task<QuestionResponseDto> CreateQuestionAsync(QuestionCreateDto dto);
    }
}

