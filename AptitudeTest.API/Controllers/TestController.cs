using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.DTOs;
using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Threading.Tasks;
using System;

namespace AptitudeTest.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class TestController : ControllerBase
    {
        private readonly ITestService _testService;

        public TestController(ITestService testService)
        {
            _testService = testService;
        }

        [Authorize(Policy = AppPolicies.RequireTenantAdmin)]
        [HttpPost("Assign")]
        public async Task<IActionResult> AssignTest([FromBody] CreateTestRequestDto request)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized("User ID not found in token.");
                var adminId = Guid.Parse(userIdClaim);

                var result = await _testService.CreateAndAssignTestAsync(request, adminId);
                return Ok(new { Message = result });
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { Error = ex.Message });
            }
            catch (Exception ex)
            {
                return BadRequest(new { Error = ex.Message });
            }
        }

        [Authorize(Roles = AppRoles.Candidate)]
        [HttpGet("assigned")]
        public async Task<IActionResult> GetAssignedTests()
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();

                var tests = await _testService.GetAssignedTestsAsync(Guid.Parse(userIdClaim));
                return Ok(tests);
            }
            catch (Exception ex)
            {
                return BadRequest(new { Error = ex.Message });
            }
        }

        [Authorize(Roles = AppRoles.Candidate)]
        [HttpPost("start-from-config/{configId:guid}")]
        public async Task<IActionResult> StartTestFromConfig(Guid configId)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();

                var testId = await _testService.StartTestFromConfigurationAsync(configId, Guid.Parse(userIdClaim));
                return Ok(new { TestId = testId });
            }
            catch (ArgumentException ex)
            {
                return NotFound(new { Error = ex.Message });
            }
            catch (Exception ex)
            {
                return BadRequest(new { Error = ex.Message });
            }
        }

        [Authorize(Roles = AppRoles.Candidate)]
        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetTest(Guid id)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();

                var test = await _testService.GetTestForCandidateAsync(id, Guid.Parse(userIdClaim));
                return Ok(test);
            }
            catch (Exception ex)
            {
                return BadRequest(new { Error = ex.Message });
            }
        }
        
        [Authorize(Roles = AppRoles.Candidate)]
        [HttpPost("{id:guid}/answer")]
        public async Task<IActionResult> SaveAnswer(Guid id, [FromBody] SaveAnswerRequestDto request)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();

                await _testService.SaveProgressAnswerAsync(id, Guid.Parse(userIdClaim), request);
                return Ok();
            }
            catch (Exception ex)
            {
                return BadRequest(new { Error = ex.Message });
            }
        }

        [Authorize(Roles = AppRoles.Candidate)]
        [HttpPost("{id:guid}/flag")]
        public async Task<IActionResult> ToggleFlag(Guid id, [FromBody] ToggleFlagRequestDto request)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();

                await _testService.ToggleQuestionFlagAsync(id, Guid.Parse(userIdClaim), request);
                return Ok();
            }
            catch (Exception ex)
            {
                return BadRequest(new { Error = ex.Message });
            }
        }

        [Authorize(Roles = AppRoles.Candidate)]
        [HttpPost("{id:guid}/reorder")]
        public async Task<IActionResult> ReorderQuestions(Guid id, [FromBody] ReorderQuestionsRequestDto request)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();

                await _testService.ReorderQuestionsAsync(id, Guid.Parse(userIdClaim), request);
                return Ok();
            }
            catch (Exception ex)
            {
                return BadRequest(new { Error = ex.Message });
            }
        }

        [Authorize(Roles = AppRoles.Candidate)]
        [HttpPost("{id:guid}/Submit")]
        public async Task<IActionResult> SubmitTest(Guid id, [FromBody] SubmitTestRequestDto request)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();

                var result = await _testService.SubmitTestAsync(id, Guid.Parse(userIdClaim), request);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { Error = ex.Message });
            }
        }

        [Authorize(Roles = AppRoles.Candidate)]
        [HttpPost("{id:guid}/integrity-event")]
        public async Task<IActionResult> ReportIntegrityEvent(Guid id, [FromBody] ReportIntegrityEventDto request)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();

                var response = await _testService.ReportIntegrityEventAsync(id, Guid.Parse(userIdClaim), request);
                return Ok(response);
            }
            catch (ArgumentException ex)
            {
                return NotFound(new { Error = ex.Message });
            }
            catch (Exception ex)
            {
                return BadRequest(new { Error = ex.Message });
            }
        }

        [Authorize(Roles = $"{AppRoles.Candidate},{AppRoles.TenantAdmin}")]
        [HttpGet("{id:guid}/review")]
        public async Task<IActionResult> GetTestReview(Guid id)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim)) return Unauthorized();

                bool isAdmin = User.IsInRole(AppRoles.TenantAdmin);
                var review = await _testService.GetTestReviewAsync(id, Guid.Parse(userIdClaim), isAdmin);
                return Ok(review);
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { Error = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return NotFound(new { Error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { Error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = ex.Message });
            }
        }
    }
}
