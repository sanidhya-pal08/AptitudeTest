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
        public Dictionary<string, int> CategoryQuestionCounts { get; set; } = new Dictionary<string, int>();
        public int EasyPercentage { get; set; }
        public int MediumPercentage { get; set; }
        public int HardPercentage { get; set; }
        public bool NegativeMarkingEnabled { get; set; }

        [Range(TestConfigurationConstants.MinTimeLimitMinutes, TestConfigurationConstants.MaxTimeLimitMinutes,
               ErrorMessage = "Time limit must be between 5 and 180 minutes.")]
        public int TimeLimitMinutes { get; set; } = TestConfigurationConstants.DefaultTimeLimitMinutes;

        public bool ShuffleQuestions { get; set; } = true;
        public bool ShuffleOptions { get; set; } = true;

        public bool EnableIntegrityChecks { get; set; } = false;
        public bool DetectTabSwitch { get; set; } = true;
        public bool BlockCopyPaste { get; set; } = true;
        public bool RequireFullscreen { get; set; } = true;

        [Range(TestConfigurationConstants.MinMaxWarnings, TestConfigurationConstants.MaxMaxWarnings,
               ErrorMessage = "Max warnings must be between 1 and 10.")]
        public int MaxWarnings { get; set; } = TestConfigurationConstants.DefaultMaxWarnings;
    }
}
