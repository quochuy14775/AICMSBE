namespace AIECMSApi.DTOs.Responses.Teachers
{
    public class ValidateCodeResponse
    {
        public bool IsValid { get; set; }
        public string Message { get; set; } = string.Empty;
        public long RoomId { get; set; }
        public string RoomName { get; set; } = string.Empty;
        public ScheduleInfo? CurrentSchedule { get; set; }
        public List<ScheduleInfo> RelatedSchedules { get; set; } = new List<ScheduleInfo>();
    }

    public class ScheduleInfo
    {
        public long ScheduleId { get; set; }
        public long CourseId { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string? AttendanceStatus { get; set; }
    }
} 