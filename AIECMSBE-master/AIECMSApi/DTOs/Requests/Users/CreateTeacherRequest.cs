namespace AIECMSApi.DTOs.Requests.Users
{
    public class CreateTeacherRequest
    {
        public string Username { get; set; }
        public string Email { get; set; }
        public string Password { get; set; }
        public string FullName { get; set; }
        public string PhoneNumber { get; set; }
        public string Qualification { get; set; }
        public string Specialization { get; set; }
    }
} 