namespace AIECMSApi.DTOs.Requests.Users
{
    public class FaceComparisonRequest
    {
        public long UserId { get; set; }
        public required string AttendanceImageBase64 { get; set; }
    }

    public class FaceRegistrationResponse
    {
        public bool Success { get; set; }
        public required string Message { get; set; }
        public long? UserId { get; set; }
        public float? EmbeddingConfidence { get; set; }
        public int? ProcessedImagesCount { get; set; }
        public DateTime? CreatedAt { get; set; }
    }
}
