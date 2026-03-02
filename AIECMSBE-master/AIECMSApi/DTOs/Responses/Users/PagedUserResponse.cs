namespace AIECMSApi.DTOs.Responses.Users
{
    public class PagedUserResponse
    {
        public List<UserInfoResponse> Users { get; set; }
        public int TotalItems { get; set; }
        public int CurrentPage { get; set; }
        public int PageSize { get; set; }
    }
}
