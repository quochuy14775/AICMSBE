namespace AIECMSApi.DTOs.Responses.Teachers
{
    public class TeacherAttendanceResponse
    {
        public bool Success { get; set; }
        public required string Message { get; set; }
        public long TeacherId { get; set; }
        public required string TeacherName { get; set; }
        public DateTime AttendanceDate { get; set; }
        public DateTime? AttendanceTime { get; set; } // Renamed from CheckInTime to reflect single attendance
        public float SimilarityScore { get; set; }
        public float Threshold { get; set; }
        public bool IsMatch { get; set; }
        public required string AttendanceStatus { get; set; } // "Attended", "Lated", "Absent", "Failed", etc.
    }
}
