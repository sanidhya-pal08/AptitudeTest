using System.Collections.Generic;

namespace AptitudeTest.Shared.DTOs
{
    public class BulkUploadRowErrorDto
    {
        public int RowNumber { get; set; }
        public string Column { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    public class BulkQuestionUploadResultDto
    {
        public int TotalProcessed { get; set; }
        public int SuccessCount { get; set; }
        public int FailedCount { get; set; }
        public List<string> Errors { get; set; } = new();
        public List<BulkUploadRowErrorDto> RowErrors { get; set; } = new();
    }
}
