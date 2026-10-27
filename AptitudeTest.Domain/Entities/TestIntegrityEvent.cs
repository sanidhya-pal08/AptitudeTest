using AptitudeTest.Shared.Interfaces;
using System;

namespace AptitudeTest.Domain.Entities
{
    public class TestIntegrityEvent : IMustHaveTenant
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string TenantId { get; set; } = string.Empty;
        public Guid TestId { get; set; }
        public Test? Test { get; set; }
        public string EventType { get; set; } = string.Empty; // "TabSwitch", "FullscreenExit", "FullscreenUnavailable", "CopyPasteAttempt"
        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
        public double? TimeSpentAwaySeconds { get; set; }
        public int WarningNumber { get; set; }
        public string? Details { get; set; }
    }
}
