using System;
using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class CreateTestRequestDto
    {
        public List<Guid> CandidateUserIds { get; set; } = new List<Guid>();
        public List<string> Topics { get; set; } = new List<string>();
        public int TotalQuestions { get; set; }
        public int EasyCount { get; set; }
        public int MediumCount { get; set; }
        public int HardCount { get; set; }
        public bool NegativeMarkingEnabled { get; set; }
    }
}
