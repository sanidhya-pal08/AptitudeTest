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

        [HttpPost]
        [Authorize(Roles = "Admin")] // Only Admins can create new questions
        public async Task<IActionResult> CreateQuestion([FromBody] QuestionCreateDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var newQuestion = await _questionService.CreateQuestionAsync(dto);
                return CreatedAtAction(nameof(GetAllQuestions), new { id = newQuestion.Id }, newQuestion);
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
            var csv = "Difficulty,Category,SubTopic,QuestionText,OptionA,OptionB,OptionC,OptionD,CorrectOption,Explanation\r\n" +
                      "Easy,Quantitative Aptitude,Percentages,\"What is 15% of 200?\",20,30,40,25,B,\"15% of 200 = (15 / 100) * 200 = 30.\"\r\n" +
                      "Medium,Quantitative Aptitude,Algebra,\"If 2x + 5 = 15, what is the value of x?\",3,4,5,6,C,\"Subtract 5 to get 2x = 10, then divide by 2 to get x = 5.\"\r\n" +
                      "Hard,Logical Reasoning,Logical Reasoning,\"If all roses are flowers and some flowers fade quickly, do all roses fade quickly?\",Yes,No,Cannot be determined,Never,B,\"Only some flowers fade quickly, which does not guarantee that roses do.\"\r\n";

            var bytes = System.Text.Encoding.UTF8.GetBytes(csv);
            return File(bytes, "text/csv", "sample_questions.csv");
        }
    }
}
