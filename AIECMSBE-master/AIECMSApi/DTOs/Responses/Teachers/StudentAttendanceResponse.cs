namespace AIECMSApi.DTOs.Responses.Teachers
{
    public class StudentAttendanceResponse
    {
        public long StudentId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public bool IsPresent { get; set; }
        public float SimilarityScore { get; set; }
        public string Message { get; set; } = string.Empty;
        public bool IsManual { get; set; } = false;
    }
} 