using AIECMSApi.DTOs.Responses.Teachers;

namespace AIECMSApi.DTOs.Responses.Academic
{
    public class TeachersAttendanceSummaryResponse
    {
        public OverallStatistics OverallStatistics { get; set; } = new();
        public List<TeacherSummary> TeachersSummary { get; set; } = new();
        public PaginationMetadata Pagination { get; set; } = new();
    }

    public class PaginationMetadata
    {
        public int CurrentPage { get; set; }
        public int PageSize { get; set; }
        public int TotalItems { get; set; }
        public int TotalPages { get; set; }
        public bool HasNextPage { get; set; }
        public bool HasPreviousPage { get; set; }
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
