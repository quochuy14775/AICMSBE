namespace AIECMSApi.DTOs.Responses.Academic
{
    public class ActivationKeyResponse
    {
        public string ActivationKey { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
        public int ValidForMinutes { get; set; }
    }
} 