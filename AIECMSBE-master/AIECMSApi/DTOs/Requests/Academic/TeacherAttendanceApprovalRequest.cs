namespace AIECMSApi.DTOs.Requests.Academic
{
    public class TeacherAttendanceApprovalRequest
    {
        public long TeacherAttendanceId { get; set; }
        public bool IsApproved { get; set; } // true for approve, false for reject
        public string? Comment { get; set; } // Optional comment from Academic Manager
    }
}
