using AptitudeTest.Shared.Constants;
using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System;
using System.Threading.Tasks;

namespace AptitudeTest.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = AppRoles.Candidate)]
    public class DashboardController : ControllerBase
    {
        private readonly IDashboardService _dashboardService;

        public DashboardController(IDashboardService dashboardService)
        {
            _dashboardService = dashboardService;
        }

        [HttpGet("me")]
        public async Task<IActionResult> GetMyDashboard()
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim))
                    return Unauthorized();

                var userId = Guid.Parse(userIdClaim);
                var data = await _dashboardService.GetCandidateDashboardAsync(userId);
                
                return Ok(data);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = "An error occurred fetching dashboard data." });
            }
        }

        [HttpGet("me/tests")]
        public async Task<IActionResult> GetMyTestHistoryPaged(
            [FromQuery] string dateFilter = "All",
            [FromQuery] bool sortDesc = true,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 5,
            [FromQuery] int tzOffsetMinutes = 0)
        {
            try
            {
                var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userIdClaim))
                    return Unauthorized();

                var userId = Guid.Parse(userIdClaim);
                var paged = await _dashboardService.GetCandidateTestHistoryPagedAsync(
                    userId, dateFilter, sortDesc, page, pageSize, tzOffsetMinutes);

                return Ok(paged);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = "An error occurred fetching test history." });
            }
        }
    }
}
