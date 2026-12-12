using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Data;
using System.Security.Claims;

namespace OrgManagement.Controllers
{
    [Authorize(Roles = "Volunteer")]
    public class NotificationsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public NotificationsController(
            ApplicationDbContext context)
        {
            _context = context;
        }

        private int? CurrentUserId =>
            int.TryParse(
                User.FindFirstValue(
                    ClaimTypes.NameIdentifier),
                out var id
            ) ? id : null;

        // Display the volunteer's notifications.
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (CurrentUserId is not int userId)
                return Forbid();

            var notifications = await _context.Notifications
                .AsNoTracking()
                .Where(n => n.UserID == userId)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();

            return View(notifications);
        }

        // Mark one notification as read.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            if (CurrentUserId is not int userId)
                return Forbid();

            var notification = await _context.Notifications
                .FirstOrDefaultAsync(n =>
                    n.NotificationID == id &&
                    n.UserID == userId);

            if (notification == null)
                return NotFound();

            notification.IsRead = true;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // Mark all personal notifications as read.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllAsRead()
        {
            if (CurrentUserId is not int userId)
                return Forbid();

            await _context.Notifications
                .Where(n =>
                    n.UserID == userId &&
                    !n.IsRead)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        n => n.IsRead,
                        true
                    ));

            return RedirectToAction(nameof(Index));
        }
    }
}