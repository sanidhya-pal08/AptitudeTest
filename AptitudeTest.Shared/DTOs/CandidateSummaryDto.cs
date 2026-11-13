using System;

namespace AptitudeTest.Shared.DTOs
{
    public class CandidateSummaryDto
    {
        public Guid UserId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Level { get; set; } = string.Empty;
        public string TenantId { get; set; } = string.Empty;
    }
}
