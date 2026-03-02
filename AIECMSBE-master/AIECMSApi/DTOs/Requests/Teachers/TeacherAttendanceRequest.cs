namespace AIECMSApi.DTOs.Requests.Teachers
{
    public class TeacherAttendanceRequest
    {
        public required long ScheduleId { get; set; }
        public required string ImageBase64 { get; set; }
        public required string AttendanceCode { get; set; }
        // Action field removed - teacher only needs to take attendance once
    }
}
