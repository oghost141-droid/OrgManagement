using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using OrgManagement.Data;
using OrgManagement.ViewModels;

namespace OrgManagement.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Admin Dashboard
        public async Task<IActionResult> Index()
        {
            var model = new AdminDashboardViewModel
            {
                TotalUsers = await _context.Users.CountAsync(),

                TotalActivities = await _context.Activities.CountAsync(),

                PendingActivities = await _context.Activities
                    .CountAsync(a => a.ApprovalStatusID == 1),

                ApprovedActivities = await _context.Activities
                    .CountAsync(a => a.ApprovalStatusID == 2),

                PendingRequests = await _context.Activities
                    .AsNoTracking()
                    .Include(a => a.CreatedByUser)
                    .Where(a => a.ApprovalStatusID == 1)
                    .OrderBy(a => a.ActivityDate)
                    .ToListAsync()
            };

            return View(model);
        }

        // Registered Users
        [HttpGet]
        public async Task<IActionResult> Users()
        {
            var users = await _context.Users
                .AsNoTracking()
                .OrderBy(u => u.UserID)
                .Select(u => new RegisteredUserViewModel
                {
                    UserID = u.UserID,
                    UserName = u.UserName,
                    Email = u.Email,

                    Roles = _context.UserRoles
                        .Where(ur => ur.UserID == u.UserID)
                        .Select(ur => ur.Role.RoleName)
                        .ToList()
                })
                .ToListAsync();

            return View(users);
        }

        // Approve Activity
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int activityid)
        {
            return await ReviewActivity(activityid, 2);
        }

        // Reject Activity
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int activityid)
        {
            return await ReviewActivity(activityid, 3);
        }

        // Process Activity Review
        private async Task<IActionResult> ReviewActivity(
            int activityid, int status)
        {
            if (!int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out int adminId))
            {
                return Forbid();
            }

            bool isAdmin = await _context.UserRoles
                .AnyAsync(ur =>
                    ur.UserID == adminId &&
                    ur.Role.RoleName == "Admin");

            if (!isAdmin)
                return Forbid();

            int updated = await _context.Activities
                .Where(a =>
                    a.ActivityID == activityid &&
                    a.ApprovalStatusID == 1)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(a => a.ApprovalStatusID, status)
                    .SetProperty(a => a.ReviewedByUserID, (int?)adminId));

            if (updated == 0)
            {
                TempData["ErrorMessage"] =
                    "Activity not found or already reviewed.";

                return RedirectToAction(nameof(Index));
            }

            TempData["SuccessMessage"] = status == 2
                ? "Activity successfully approved!"
                : "Activity successfully rejected!";

            return RedirectToAction(nameof(Index));
        }
    }
}