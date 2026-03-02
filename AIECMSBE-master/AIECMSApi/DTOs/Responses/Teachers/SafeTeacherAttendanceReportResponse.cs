namespace AIECMSApi.DTOs.Responses.Teachers
{
    public class SafeTeacherAttendanceReportResponse
    {
        public long Id { get; set; }
        public long TeacherId { get; set; }
        public long ScheduleId { get; set; }
        public DateTime? CheckInTime { get; set; }
        public bool IsPresent { get; set; }
        public string? VerificationMethod { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string? Status { get; set; }
        public DateTime? ReportTime { get; set; }
        public string? ReportReason { get; set; }
        public string? ReportStatus { get; set; }
        public long? ReviewedByAcademicManagerId { get; set; }
        public DateTime? ReviewTime { get; set; }

        // Safe Teacher Information (no sensitive data)
        public SafeTeacherInfo Teacher { get; set; }

        // Safe Schedule Information
        public SafeScheduleInfo Schedule { get; set; }
    }

    public class SafeTeacherInfo
    {
        public long Id { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
        public string UserName { get; set; }
    }

    public class SafeScheduleInfo
    {
        public long Id { get; set; }
        public long CourseId { get; set; }
        public long TeacherId { get; set; }
        public long? SubTeacherId { get; set; }
        public DateTime ClassDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string Status { get; set; }
        public long RoomId { get; set; }

        // Safe Course Information
        public SafeCourseInfo Course { get; set; }

        // Safe Room Information
        public SafeRoomInfo Room { get; set; }
    }

    public class SafeCourseInfo
    {
        public long Id { get; set; }
        public string Name { get; set; }
    }

    public class SafeRoomInfo
    {
        public long Id { get; set; }
        public string Name { get; set; }
    }
}
