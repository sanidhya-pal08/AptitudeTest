using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace AptitudeTest.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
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
            catch (Exception ex)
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
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = "An error occurred fetching users." });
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
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = "An error occurred fetching dashboard activity: " + ex.Message });
            }
        }
    }
}
