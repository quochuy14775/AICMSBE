namespace AIECMSApi.DTOs.Responses.Teachers
{
    public class TeacherAttendanceStatisticsResponse
    {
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
        public int ScheduleNotYet { get; set; }
        public int ScheduleAttend { get; set; }
        public int CourseCompleted { get; set; }
        public int OngoingCourse { get; set; }
        public int CourseNotYet { get; set; }
        public TeacherInfo? Teacher { get; set; } // New: teacher info (optional)
    }

    public class StatusDistribution
    {
        public string Status { get; set; } = string.Empty;
        public int Count { get; set; }
        public double Percentage { get; set; }
    }

    public class MonthlyTrend
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public int TotalClasses { get; set; }
        public int AttendedClasses { get; set; }
        public double AttendanceRate { get; set; }
    }

    public class TeacherInfo
    {
        public long TeacherId { get; set; }
        public string? FullName { get; set; }
        public string? UserName { get; set; }
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
    }
}
