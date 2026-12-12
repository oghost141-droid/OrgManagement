using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Data;
using System.Security.Claims;

namespace OrgManagement.ViewComponents
{
    public class NotificationBellViewComponent : ViewComponent
    {
        private readonly ApplicationDbContext _context;

        public NotificationBellViewComponent(
            ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            int unreadCount = 0;

            var user = HttpContext.User;

            if (user.IsInRole("Volunteer") &&
                int.TryParse(
                    user.FindFirstValue(
                        ClaimTypes.NameIdentifier),
                    out int userId))
            {
                unreadCount = await _context.Notifications
                    .CountAsync(n =>
                        n.UserID == userId &&
                        !n.IsRead);
            }

            return View(unreadCount);
        }
    }
}