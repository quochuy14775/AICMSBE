namespace AIECMSApi.DTOs.Responses.Students
{
    public class StudentAttendanceStatisicsResponse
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
}