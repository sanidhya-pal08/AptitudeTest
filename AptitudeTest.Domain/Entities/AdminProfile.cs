using AptitudeTest.Shared.Interfaces;
namespace AptitudeTest.Domain.Entities
{
    public class AdminProfile : IMustHaveTenant
    {
        public string TenantId { get; set; } = string.Empty;
        public Guid UserId { get; set; } 

        public virtual User User { get; set; }
        public ICollection<AdminActivityLogEntry> ActivityLog { get; set; } = new List<AdminActivityLogEntry>();
    }
}


