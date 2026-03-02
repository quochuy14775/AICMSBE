namespace AIECMSApi.DTOs.Requests.Users
{
    public class LinkParentStudentRequest
    {
        public long ParentId { get; set; }
        public List<long> StudentIds { get; set; }
    }
} 