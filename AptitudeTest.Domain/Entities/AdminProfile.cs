namespace AptitudeTest.Domain.Entities
{
    public class AdminProfile
    {
        public Guid UserId { get; set; } // PK + FK (logical only — User lives in Auth DB)

        public virtual User User { get; set; }
        public ICollection<AdminActivityLogEntry> ActivityLog { get; set; } = new List<AdminActivityLogEntry>();
    }
}

