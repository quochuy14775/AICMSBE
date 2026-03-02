namespace AIECMSApi.DTOs.Responses.Users
{
    public class TeacherResponse
    {
        public string Id { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
        public string Qualification { get; set; }
        public string Specialization { get; set; }
        public bool IsActive { get; set; }
    }
} 