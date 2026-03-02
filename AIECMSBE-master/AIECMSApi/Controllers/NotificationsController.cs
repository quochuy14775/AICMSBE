using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AIECMSApi.Models;
using AIECMSApi.Repositories;

namespace AIECMSApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class NotificationsController : ControllerBase
    {
        private readonly IRepository<Notification> _notificationRepository;
        private readonly ICurrentUser _currentUser;
        public NotificationsController(IRepository<Notification> notificationRepository, ICurrentUser currentUser)
        {
            _notificationRepository = notificationRepository;
            _currentUser = currentUser;
        }

        // GET: api/notifications?top=10&skip=0&isRead=false
        [HttpGet]
        public async Task<IActionResult> GetUserNotifications(
            int top = 10,
            int skip = 0,
            bool? isRead = null)
        {
            var userId = _currentUser.GetCurrentUserId();
            var query = _notificationRepository.Query()
                .Where(n => n.UserId == userId);

            if (isRead.HasValue)
                query = query.Where(n => n.IsRead == isRead.Value);

            var total = await query.CountAsync();

            var notifications = await query
                .OrderByDescending(n => n.CreatedAt)
                .Skip(skip)
                .Take(top)
                .ToListAsync();

            return Ok(new
            {
                total,
                notifications
            });
        }

        [HttpPost("{id}/mark-read")]
        public async Task<IActionResult> MarkAsRead(long id)
        {
            var userId = _currentUser.GetCurrentUserId();
            var notification = await _notificationRepository.Query().FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId);
            if (notification == null) return NotFound();
            notification.IsRead = true;
            await _notificationRepository.SaveChangesAsync();
            return NoContent();
        }
    }
} 