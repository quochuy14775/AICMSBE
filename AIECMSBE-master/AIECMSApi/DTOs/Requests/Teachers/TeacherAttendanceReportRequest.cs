namespace AIECMSApi.DTOs.Requests.Teachers
{
    public class TeacherAttendanceReportRequest
    {
        public long ScheduleId { get; set; }
        public string Reason { get; set; }
        public long? AcademicManagerId { get; set; } // Optional: specific Academic Manager to assign to
    }
}
