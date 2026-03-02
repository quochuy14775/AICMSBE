namespace AIECMSApi.DTOs.Requests.Teachers
{
    public class ManualStudentAttendanceRequest
    {
        public long ScheduleId { get; set; }
        public long StudentId { get; set; }
        public bool IsPresent { get; set; }
    }
} 