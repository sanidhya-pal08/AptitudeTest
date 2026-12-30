using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace AptitudeTest.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Policy = AppPolicies.RequireTenantAdmin)]
    public class AdminController : ControllerBase
    {
        private readonly IAdminService _adminService;

        public AdminController(IAdminService adminService)
        {
            _adminService = adminService;
        }

        [HttpGet("Candidates")]
        public async Task<IActionResult> GetCandidates()
        {
            try
            {
                var candidates = await _adminService.GetCandidatesAsync();
                return Ok(candidates);
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { Error = ex.Message });
            }
            catch (Exception)
            {
                return StatusCode(500, new { Error = "An error occurred fetching candidates." });
            }
        }

        [HttpGet("Users")]
        public async Task<IActionResult> GetUsers()
        {
            try
            {
                var users = await _adminService.GetAllUsersAsync();
                return Ok(users);
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { Error = ex.Message });
            }
            catch (Exception)
            {
                return StatusCode(500, new { Error = "An error occurred fetching users." });
            }
        }

        [HttpGet("users/paged")]
        public async Task<IActionResult> GetUsersPaged(
            [FromQuery] string role = AppRoles.TenantAdmin,
            [FromQuery] string? search = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10)
        {
            try
            {
                var paged = await _adminService.GetUsersPagedAsync(role, search, page, pageSize);
                return Ok(paged);
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { Error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = "An error occurred fetching users: " + ex.Message });
            }
        }

        [HttpGet("dashboard-activity")]
        public async Task<IActionResult> GetDashboardActivity()
        {
            try
            {
                var activity = await _adminService.GetDashboardActivityAsync();
                return Ok(activity);
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { Error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = "An error occurred fetching dashboard activity: " + ex.Message });
            }
        }

        [HttpGet("candidates/{candidateUserId:guid}/tests")]
        public async Task<IActionResult> GetCandidateTestHistoryPaged(
            Guid candidateUserId,
            [FromQuery] string filter = "All",
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 5)
        {
            try
            {
                var paged = await _adminService.GetCandidateTestHistoryPagedAsync(candidateUserId, filter, page, pageSize);
                return Ok(paged);
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { Error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = "An error occurred fetching candidate test history: " + ex.Message });
            }
        }
    }
}
