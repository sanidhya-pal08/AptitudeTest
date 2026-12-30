using AptitudeTest.Shared.Constants;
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
        private readonly IMediaUrlService _mediaUrlService;

        public UploadController(IFileStorageService fileStorageService, IMediaUrlService mediaUrlService)
        {
            _fileStorageService = fileStorageService;
            _mediaUrlService = mediaUrlService;
        }

        [Authorize(Policy = AppPolicies.RequireTenantAdminOrAbove)]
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
                var canonicalPath = await _fileStorageService.SaveImageAsync(stream, file.FileName, file.ContentType);
                var signedUrl = _mediaUrlService.SignUrl(canonicalPath);
                return Ok(new { Url = signedUrl, Path = canonicalPath });
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, new { Error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { Error = ex.Message });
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

        [AllowAnonymous]
        [HttpGet("/api/uploads/file")]
        public IActionResult GetSignedFile(
            [FromQuery] string? path,
            [FromQuery] long exp,
            [FromQuery] string? sig)
        {
            if (!_mediaUrlService.TryVerifySignedRequest(path, exp, sig, out var canonicalPath))
            {
                return StatusCode(403, new { Error = "Media URL signature is invalid or expired." });
            }

            var stream = _fileStorageService.OpenAuthorizedReadStream(canonicalPath, out var contentType);
            if (stream == null)
            {
                return NotFound();
            }

            Response.Headers.CacheControl = "private, max-age=300";
            return File(stream, contentType);
        }
    }
}
