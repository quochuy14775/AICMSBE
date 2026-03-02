using AIECMSApi.Hubs;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.SignalR;

namespace AIECMSApi.Services
{
    public class NotificationService : INotificationService
    {
        private readonly IRepository<Notification> _notificationRepository;
        private readonly IHubContext<NotificationHub> _hubContext;

        public NotificationService(IRepository<Notification> notificationRepository, IHubContext<NotificationHub> hubContext)
        {
            _notificationRepository = notificationRepository;
            _hubContext = hubContext;
        }

        public async Task NotifyUserAsync(long userId, string message)
        {
            var notification = new Notification
            {
                UserId = userId,
                Message = message,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            };
            _notificationRepository.Add(notification);
            await _notificationRepository.SaveChangesAsync();

            // Send real-time notification
            await _hubContext.Clients.User(userId.ToString()).SendAsync("ReceiveNotification", notification);
        }

        public async Task NotifyUsersAsync(IEnumerable<long> userIds, string message)
        {
            var notifications = userIds.Select(id => new Notification
            {
                UserId = id,
                Message = message,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            }).ToList();

            _notificationRepository.AddRange(notifications);
            await _notificationRepository.SaveChangesAsync();

            foreach (var notification in notifications)
            {
                await _hubContext.Clients.User(notification.UserId.ToString()).SendAsync("ReceiveNotification", notification);
            }
        }

        public async Task NotifyUsersWithCustomMessagesAsync(IEnumerable<(long UserId, string Message)> userMessages)
        {
            var notifications = userMessages.Select(um => new Notification
            {
                UserId = um.UserId,
                Message = um.Message,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            }).ToList();

            _notificationRepository.AddRange(notifications);
            await _notificationRepository.SaveChangesAsync();

            foreach (var notification in notifications)
            {
                await _hubContext.Clients.User(notification.UserId.ToString()).SendAsync("ReceiveNotification", notification);
            }
        }
    }
} 