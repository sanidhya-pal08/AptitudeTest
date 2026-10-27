using System;

namespace AptitudeTest.Shared.DTOs
{
    public class IntegrityEventResponseDto
    {
        public int WarningCount { get; set; }
        public int MaxWarnings { get; set; }
        public int RemainingWarnings { get; set; }
        public bool IsDisqualified { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
