using AptitudeTest.Shared.Interfaces;
namespace AptitudeTest.Domain.Entities
{
    public class AdminActivityLogEntry : IMustHaveTenant
    {
        public string TenantId { get; set; } = string.Empty;
        public Guid Id { get; set; }
        public Guid AdminProfileUserId { get; set; }
        public string Action { get; set; }
        public DateTime Timestamp { get; set; }
    }
}


