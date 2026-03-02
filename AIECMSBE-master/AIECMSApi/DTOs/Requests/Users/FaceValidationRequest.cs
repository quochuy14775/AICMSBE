namespace AIECMSApi.DTOs.Requests.Users
{
    public class FaceRegistrationRequest
    {
        public long UserId { get; set; }
        public required ImageRequest[] Images { get; set; }
    }

    public class ImageRequest
    {
        public int Angle { get; set; }
        public required string ImageBase64 { get; set; }
    }
} 