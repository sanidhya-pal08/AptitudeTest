using System;

namespace AptitudeTest.Shared.DTOs
{
    public class ReportIntegrityEventDto
    {
        public string EventType { get; set; } = string.Empty; // "TabSwitch", "FullscreenExit", "FullscreenUnavailable", "CopyPasteAttempt"
        public double? TimeSpentAwaySeconds { get; set; }
        public string? Details { get; set; }
    }
}
