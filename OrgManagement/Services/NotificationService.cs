using Microsoft.EntityFrameworkCore;
using OrgManagement.Data;
using OrgManagement.Models;

namespace OrgManagement.Services
{
    public class NotificationService
    {
        private readonly ApplicationDbContext _context;

        public NotificationService(ApplicationDbContext context)
        {
            _context = context;
        }

        // Notify an individual volunteer
        public void NotifyUser(
            int userId,
            int activityId,
            string message,
            string type)
        {
            var notification = new Notification
            {
                UserID = userId,
                ActivityID = activityId,
                Message = message,
                Type = type,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            };

            _context.Notifications.Add(notification);
        }

        // Notify all registered volunteers
        public async Task NotifyParticipantsAsync(
            int activityId,
            string message,
            string type)
        {
            var userIds = await _context.ActivityParticipants
                .Where(p => p.ActivityID == activityId)
                .Select(p => p.UserID)
                .Distinct()
                .ToListAsync();

            foreach (var userId in userIds)
            {
                NotifyUser(
                    userId,
                    activityId,
                    message,
                    type
                );
            }
        }
    }
}