namespace AIECMSApi.DTOs.Responses.Academic
{
    public class ScheduleAttendanceDetailsResponse
    {
        public long ScheduleId { get; set; }
        public long CourseId { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public DateTime ClassDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string RoomName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public long PrimaryTeacherId { get; set; }
        public string PrimaryTeacherName { get; set; } = string.Empty;
        public long? SubTeacherId { get; set; }
        public string? SubTeacherName { get; set; }
        public List<ScheduleTeacherAttendanceResponse> TeacherAttendances { get; set; } = new List<ScheduleTeacherAttendanceResponse>();
        public List<ScheduleStudentAttendanceResponse> StudentAttendances { get; set; } = new List<ScheduleStudentAttendanceResponse>();
        public ScheduleAttendanceStatistics AttendanceStatistics { get; set; } = new ScheduleAttendanceStatistics();
    }

    public class ScheduleTeacherAttendanceResponse
    {
        public long Id { get; set; }
        public long TeacherId { get; set; }
        public string TeacherName { get; set; } = string.Empty;
        public DateTime? CheckInTime { get; set; }
        public DateTime? CheckOutTime { get; set; }
        public bool IsPresent { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? VerificationMethod { get; set; }
        public DateTime? ReportTime { get; set; }
        public string? ReportReason { get; set; }
        public string? ReportStatus { get; set; }
        public long? ReviewedByAcademicManagerId { get; set; }
        public DateTime? ReviewTime { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class ScheduleStudentAttendanceResponse
    {
        public long StudentId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string StudentCode { get; set; } = string.Empty;
        public long? AttendanceId { get; set; }
        public DateTime? AttendanceTime { get; set; }
        public bool IsPresent { get; set; }
        public string VerificationMethod { get; set; } = string.Empty;
        public bool HasAttendanceRecord { get; set; }
        public DateTime? CreatedAt { get; set; }
    }

    public class ScheduleAttendanceStatistics
    {
        public int TotalEnrolledStudents { get; set; }
        public int PresentStudents { get; set; }
        public int AbsentStudents { get; set; }
        public double AttendanceRate { get; set; }
        public int TotalTeachers { get; set; }
        public int PresentTeachers { get; set; }
        public double TeacherAttendanceRate { get; set; }
    }
}
