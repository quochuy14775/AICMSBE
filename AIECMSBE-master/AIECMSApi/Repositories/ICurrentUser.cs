using AIECMSApi.Models;

namespace AIECMSApi.Repositories
{
    public interface ICurrentUser
    {
        User GetCurrentUser();
        long GetCurrentUserId();
    }
}
