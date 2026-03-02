namespace AIECMSApi.DTOs.Responses.Teachers
{
    public class TeacherAttendanceReportResponse
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public long TeacherAttendanceId { get; set; }
        public long TeacherId { get; set; }
        public string TeacherName { get; set; }
        public long ScheduleId { get; set; }
        public string CourseName { get; set; }
        public DateTime ClassDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string ReportReason { get; set; }
        public string ReportStatus { get; set; } // Pending, Approved, Rejected
        public DateTime ReportTime { get; set; }
        public long? ReviewedByAcademicManagerId { get; set; }
        public string? ReviewedByAcademicManagerName { get; set; }
        public DateTime? ReviewTime { get; set; }
    }
}
