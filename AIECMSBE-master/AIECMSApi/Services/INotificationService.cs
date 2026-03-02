using System.Collections.Generic;
using System.Threading.Tasks;

namespace AIECMSApi.Services
{
    public interface INotificationService
    {
        Task NotifyUserAsync(long userId, string message);
        Task NotifyUsersAsync(IEnumerable<long> userIds, string message);
        Task NotifyUsersWithCustomMessagesAsync(IEnumerable<(long UserId, string Message)> userMessages);
    }
} 