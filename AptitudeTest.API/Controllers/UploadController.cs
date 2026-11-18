using AptitudeTest.Shared.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace AptitudeTest.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UploadController : ControllerBase
    {
        private const long MaxImageBytes = 5 * 1024 * 1024; // 5 MB
        private readonly IFileStorageService _fileStorageService;

        public UploadController(IFileStorageService fileStorageService)
        {
            _fileStorageService = fileStorageService;
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("image")]
        [RequestSizeLimit(MaxImageBytes + 1024 * 64)]
        public async Task<IActionResult> UploadImage(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { Error = "No image file provided." });

            if (file.Length > MaxImageBytes)
                return BadRequest(new { Error = "Image size exceeds the 5 MB limit." });

            try
            {
                await using var stream = file.OpenReadStream();
                var relativeUrl = await _fileStorageService.SaveImageAsync(stream, file.FileName, file.ContentType);
                return Ok(new { Url = relativeUrl });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = $"Failed to upload image: {ex.Message}" });
            }
        }
    }
}
