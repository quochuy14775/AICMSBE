namespace AIECMSApi.DTOs.Responses.Teachers
{
    public class TeachersAttendanceSummaryResponse
    {
        public OverallStatistics OverallStatistics { get; set; } = new();
        public List<TeacherSummary> TeachersSummary { get; set; } = new();
    }

    public class OverallStatistics
    {
        public int TotalTeachers { get; set; }
        public int TotalSchedules { get; set; }
        public int TotalClasses { get; set; }
        public int AttendedClasses { get; set; }
        public int LateClasses { get; set; }
        public int AbsentClasses { get; set; }
        public double AttendanceRate { get; set; }
        public double LateRate { get; set; }
        public double AbsentRate { get; set; }
    }

    public class TeacherSummary
    {
        public long TeacherId { get; set; }
        public string TeacherName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int TotalSchedules { get; set; }
        public int TotalClasses { get; set; }
        public int AttendedClasses { get; set; }
        public int LateClasses { get; set; }
        public int AbsentClasses { get; set; }
        public double AttendanceRate { get; set; }
        public double LateRate { get; set; }
        public double AbsentRate { get; set; }
        public string Status { get; set; } = string.Empty; // Good, Warning, Critical
    }
}
