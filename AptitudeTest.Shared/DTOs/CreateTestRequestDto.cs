using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using AptitudeTest.Shared.Constants;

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

        [Range(TestConfigurationConstants.MinTimeLimitMinutes, TestConfigurationConstants.MaxTimeLimitMinutes,
               ErrorMessage = "Time limit must be between 5 and 180 minutes.")]
        public int TimeLimitMinutes { get; set; } = TestConfigurationConstants.DefaultTimeLimitMinutes;
    }
}
