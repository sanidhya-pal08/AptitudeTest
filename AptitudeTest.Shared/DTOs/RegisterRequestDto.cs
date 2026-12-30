using System.ComponentModel.DataAnnotations;

namespace AptitudeTest.Shared.DTOs
{
    public class RegisterRequestDto
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Password { get; set; } = string.Empty;

        public string Role { get; set; } = "Candidate";

        /// <summary>
        /// Honored only for SuperAdmin callers; ignored/rejected on mismatch for TenantAdmin callers.
        /// </summary>
        public string? TenantId { get; set; }
    }
}
