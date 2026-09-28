using AptitudeTest.Shared.Interfaces;
using AptitudeTest.Shared.Enums;
namespace AptitudeTest.Domain.Entities
{
    public class CandidateProfile : IMustHaveTenant
    {
        public string TenantId { get; set; } = string.Empty;
        public Guid UserId { get; set; } // PK + FK (logical only — User lives in Auth DB)

        public virtual User User { get; set; }
        public int Points { get; set; }
        public CandidateLevel Level { get; set; }
        public decimal Accuracy { get; set; }
        public ICollection<Test> Tests { get; set; } = new List<Test>();
        public ICollection<QuestionStatByCategory> QuestionStatsByCategory { get; set; } = new List<QuestionStatByCategory>();
    }

}




