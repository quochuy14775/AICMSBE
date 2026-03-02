namespace AIECMSApi.DTOs.Responses.Academic
{
    public class PendingTeacherAttendanceResponse
    {
        public long Id { get; set; }
        public long TeacherId { get; set; }
        public string TeacherName { get; set; }
        public string TeacherEmail { get; set; }
        public long ScheduleId { get; set; }
        public string CourseName { get; set; }
        public string SubjectName { get; set; }
        public DateTime ClassDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string RoomName { get; set; }
        public DateTime? CheckInTime { get; set; }
        public DateTime? CheckOutTime { get; set; }
        public string Status { get; set; }
        public string ReportReason { get; set; }
        public string ReportStatus { get; set; } // Should be "Pending"
        public DateTime ReportTime { get; set; }
    }
}
