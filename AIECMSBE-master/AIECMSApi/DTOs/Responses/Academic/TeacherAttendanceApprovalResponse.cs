namespace AIECMSApi.DTOs.Responses.Academic
{
    public class TeacherAttendanceApprovalResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public long TeacherAttendanceId { get; set; }
        public long TeacherId { get; set; }
        public string TeacherName { get; set; }
        public string PreviousStatus { get; set; }
        public string NewStatus { get; set; }
        public bool IsApproved { get; set; }
        public long ReviewedByAcademicManagerId { get; set; }
        public string ReviewedByAcademicManagerName { get; set; }
        public DateTime ReviewTime { get; set; }
        public string? Comment { get; set; }
    }
}
