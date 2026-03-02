using AIECMSApi.DTOs.Responses.Teachers;

namespace AIECMSApi.DTOs.Responses.Academic
{
    public class TeacherAttendanceDetailResponse
    {
        public TeacherInfo Teacher { get; set; } = null!;
        public int TotalSchedules { get; set; }
        public int TotalClasses { get; set; }
        public int AttendedClasses { get; set; }
        public int LateClasses { get; set; }
        public int AbsentClasses { get; set; }
        public double AttendanceRate { get; set; }
        public double LateRate { get; set; }
        public double AbsentRate { get; set; }
        public List<StatusDistribution> StatusDistribution { get; set; } = new();
        public List<MonthlyTrend> MonthlyTrend { get; set; } = new();
        public List<AttendanceRecord> AttendanceRecords { get; set; } = new();
    }

    public class TeacherInfo
    {
        public long Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
    }

    public class AttendanceRecord
    {
        public long ScheduleId { get; set; }
        public DateTime ClassDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string CourseName { get; set; } = string.Empty;
        public string RoomName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime? CheckInTime { get; set; }
        public DateTime? CheckOutTime { get; set; }
    }
}
