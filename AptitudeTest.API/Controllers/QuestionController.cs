using AptitudeTest.Shared.DTOs;
using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AptitudeTest.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")] // Only Admins have access to the question bank
    public class QuestionController : ControllerBase
    {
        private readonly IQuestionService _questionService;

        public QuestionController(IQuestionService questionService)
        {
            _questionService = questionService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllQuestions()
        {
            try
            {
                bool isAdmin = User.IsInRole("Admin");
                var questions = await _questionService.GetAllQuestionsAsync(isAdmin);
                return Ok(questions);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = ex.Message });
            }
        }

        [HttpGet("paged")]
        public async Task<IActionResult> GetPagedQuestions(
            [FromQuery] string difficulty = "Easy",
            [FromQuery] string? category = null,
            [FromQuery] string? subTopic = null,
            [FromQuery] string? statusFilter = "All",
            [FromQuery] string? search = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10)
        {
            try
            {
                bool isAdmin = User.IsInRole("Admin");
                var result = await _questionService.GetQuestionsPagedAsync(
                    isAdmin,
                    difficulty,
                    category,
                    subTopic,
                    statusFilter,
                    search,
                    page,
                    pageSize);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = ex.Message });
            }
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetQuestionById(Guid id)
        {
            try
            {
                var question = await _questionService.GetQuestionByIdAsync(id);
                if (question == null)
                    return NotFound(new { Error = "Question not found." });

                return Ok(question);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = ex.Message });
            }
        }

        [HttpPost]
        [Authorize(Roles = "Admin")] // Only Admins can create new questions
        public async Task<IActionResult> CreateQuestion([FromBody] QuestionCreateDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var newQuestion = await _questionService.CreateQuestionAsync(dto);
                return CreatedAtAction(nameof(GetQuestionById), new { id = newQuestion.Id }, newQuestion);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = ex.Message });
            }
        }

        [HttpPut("{id:guid}")]
        [Authorize(Roles = "Admin")] // Only Admins can edit questions
        public async Task<IActionResult> UpdateQuestion(Guid id, [FromBody] QuestionCreateDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var updated = await _questionService.UpdateQuestionAsync(id, dto);
                if (updated == null)
                    return NotFound(new { Error = "Question not found." });

                return Ok(updated);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = ex.Message });
            }
        }

        [HttpDelete("{id:guid}")]
        [Authorize(Roles = "Admin")] // Only Admins can delete questions
        public async Task<IActionResult> DeleteQuestion(Guid id)
        {
            try
            {
                var (success, message) = await _questionService.DeleteQuestionAsync(id);
                if (!success)
                    return NotFound(new { Error = message });

                return Ok(new { Message = message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = ex.Message });
            }
        }

        [HttpPatch("{id:guid}/toggle-status")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ToggleQuestionStatus(Guid id)
        {
            try
            {
                var updated = await _questionService.ToggleQuestionStatusAsync(id);
                if (updated == null)
                    return NotFound(new { Error = "Question not found." });

                return Ok(updated);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = ex.Message });
            }
        }

        [HttpPost("bulk-upload")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> BulkUpload([FromForm] IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { Error = "Please select a valid CSV or Excel file to upload." });

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (ext != ".csv" && ext != ".xlsx" && ext != ".xls" && ext != ".txt")
                return BadRequest(new { Error = "Only CSV (.csv) and Excel (.xlsx, .xls) files are supported." });

            try
            {
                using var stream = file.OpenReadStream();
                var result = await _questionService.BulkUploadQuestionsAsync(stream, file.FileName);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = $"Failed to process upload: {ex.Message}" });
            }
        }

        [HttpGet("sample-csv")]
        public IActionResult GetSampleCsv()
        {
            var csv = "Difficulty,Category,SubTopic,QuestionText,OptionA,OptionB,OptionC,OptionD,OptionE,CorrectOption,Explanation\r\n" +
                      "Hard,Quantitative Aptitude,Combinatorics,\"In how many ways can 5 books be arranged on a shelf?\",24,60,120,240,720,C,\"5! = 5 * 4 * 3 * 2 * 1 = 120.\"\r\n" +
                      "Medium,Quantitative Aptitude,Algebra,\"If 2x + 5 = 15, what is the value of x?\",3,4,5,6,,C,\"Subtract 5 to get 2x = 10, then divide by 2 to get x = 5.\"\r\n" +
                      "Easy,Verbal Ability,Grammar,\"The word 'quickly' is an adverb.\",True,False,,,,True,\"'Quickly' modifies verbs or adjectives, so it is an adverb.\"\r\n";

            var bytes = System.Text.Encoding.UTF8.GetBytes(csv);
            return File(bytes, "text/csv", "sample_questions.csv");
        }

        [HttpGet("curriculum")]
        public async Task<IActionResult> GetCurriculum()
        {
            try
            {
                var curriculum = await _questionService.GetCurriculumAsync();
                return Ok(curriculum);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = ex.Message });
            }
        }
    }
}
