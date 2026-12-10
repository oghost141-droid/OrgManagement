using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using OrgManagement.Models;
using OrgManagement.Data;

namespace OrgManagement.Controllers
{
    public class ActivitiesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ActivitiesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Current logged-in user
        private int? CurrentUserId =>
            int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out var id) ? id : null;

        // Display Activities
        public async Task<IActionResult> Index(string? status)
        {
            var query = _context.Activities
                .Include(a => a.EventStatus)
                .Include(a => a.ApprovalStatus)
                .AsQueryable();

            if (!User.IsInRole("Admin"))
            {
                if (User.IsInRole("OrganizationAdmin") &&
                    CurrentUserId is int userId)
                {
                    query = query.Where(a =>
                        a.ApprovalStatusID == 2 ||
                        a.CreatedByUserID == userId);
                }
                else
                {
                    query = query.Where(a =>
                        a.ApprovalStatusID == 2);
                }
            }

            if (!string.IsNullOrEmpty(status))
            {
                query = query.Where(a =>
                    a.EventStatus.StatusType == status);
            }

            ViewBag.CurrentStatus = status;

            return View(await query
                .OrderBy(a => a.ActivityDate)
                .ToListAsync());
        }

        // Activity Details
        public async Task<IActionResult> Details(int? activityid)
        {
            if (activityid == null)
                return NotFound();

            var activity = await _context.Activities
                .Include(a => a.CreatedByUser)
                .Include(a => a.EventStatus)
                .Include(a => a.ApprovalStatus)
                .FirstOrDefaultAsync(
                    a => a.ActivityID == activityid);

            if (activity == null)
                return NotFound();

            bool isAdmin = User.IsInRole("Admin");

            bool isOwner =
                User.IsInRole("OrganizationAdmin") &&
                activity.CreatedByUserID == CurrentUserId;

            if (activity.ApprovalStatusID != 2 &&
                !isAdmin && !isOwner)
            {
                return NotFound();
            }

            ViewBag.ParticipantCount =
                await _context.ActivityParticipants
                    .CountAsync(p =>
                        p.ActivityID == activityid);

            ViewBag.HasJoined =
                CurrentUserId != null &&
                await _context.ActivityParticipants
                    .AnyAsync(p =>
                        p.ActivityID == activityid &&
                        p.UserID == CurrentUserId);

            return View(activity);
        }

        // Display Create Activity
        [HttpGet]
        [Authorize(Roles = "OrganizationAdmin")]
        public IActionResult Create()
        {
            return View();
        }

        // Create Activity
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "OrganizationAdmin")]
        public async Task<IActionResult> Create(
            [Bind("PosterURL,ActivityName,CatchyPhrase,ActivityDate,Description,ContactLink,MaxParticipants")]
            Activity activity)
        {
            if (CurrentUserId is not int userId)
                return Forbid();

            var orgAdmin = await _context.Users
                .FindAsync(userId);

            if (orgAdmin == null)
                return Forbid();

            bool isOrgAdmin = await _context.UserRoles
                .AnyAsync(ur =>
                    ur.UserID == userId &&
                    ur.Role.RoleName == "OrganizationAdmin");

            if (!isOrgAdmin)
                return Forbid();

            ModelState.Remove(nameof(Activity.CreatedByUser));
            ModelState.Remove(nameof(Activity.ReviewedByUser));
            ModelState.Remove(nameof(Activity.EventStatus));
            ModelState.Remove(nameof(Activity.ApprovalStatus));

            if (activity.ActivityDate <= DateTime.Now)
            {
                ModelState.AddModelError(
                    nameof(Activity.ActivityDate),
                    "Activity date must be in the future.");
            }

            // Automatically assign creator
            activity.CreatedByUserID = userId;
            activity.CreatedByUser = orgAdmin;

            // Default statuses
            activity.EventStatusID = 1;
            activity.ApprovalStatusID = 1;
            activity.ReviewedByUserID = null;

            if (!ModelState.IsValid)
                return View(activity);

            _context.Activities.Add(activity);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Activity submitted for Admin approval.";

            return RedirectToAction(
                nameof(Details),
                new { activityid = activity.ActivityID });
        }

        // Display Edit Activity
        [HttpGet]
        [Authorize(Roles = "OrganizationAdmin")]
        public async Task<IActionResult> Edit(int? activityid)
        {
            if (activityid == null)
                return NotFound();

            var activity = await _context.Activities
                .FindAsync(activityid);

            if (activity == null)
                return NotFound();

            if (activity.CreatedByUserID != CurrentUserId)
                return Forbid();

            return View(activity);
        }

        // Edit Activity
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "OrganizationAdmin")]
        public async Task<IActionResult> Edit(
            int? activityid,
            [Bind("ActivityID,PosterURL,ActivityName,CatchyPhrase,ActivityDate,Description,ContactLink,MaxParticipants")]
            Activity form)
        {
            if (activityid != form.ActivityID)
                return NotFound();

            ModelState.Remove(nameof(Activity.CreatedByUser));
            ModelState.Remove(nameof(Activity.ReviewedByUser));
            ModelState.Remove(nameof(Activity.EventStatus));
            ModelState.Remove(nameof(Activity.ApprovalStatus));

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            var activity = await _context.Activities
                .FindAsync(activityid);

            if (activity == null)
                return NotFound();

            if (activity.CreatedByUserID != CurrentUserId)
                return Forbid();

            int participantCount =
                await _context.ActivityParticipants
                    .CountAsync(p =>
                        p.ActivityID == activityid);

            // Protect existing registrations
            if (participantCount > 0)
            {
                ModelState.AddModelError("",
                    "This activity cannot be edited while volunteers are registered.");
            }

            if (activity.EventStatusID != 1)
            {
                ModelState.AddModelError("",
                    "Only upcoming activities can be edited.");
            }

            if (form.ActivityDate <= DateTime.Now)
            {
                ModelState.AddModelError(
                    nameof(Activity.ActivityDate),
                    "Activity date must be in the future.");
            }

            if (!ModelState.IsValid)
                return View(form);

            activity.PosterURL = form.PosterURL;
            activity.ActivityName = form.ActivityName;
            activity.CatchyPhrase = form.CatchyPhrase;
            activity.ActivityDate = form.ActivityDate;
            activity.Description = form.Description;
            activity.ContactLink = form.ContactLink;
            activity.MaxParticipants = form.MaxParticipants;

            // Require Admin reapproval
            activity.ApprovalStatusID = 1;
            activity.ReviewedByUserID = null;

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                "Activity updated and submitted for reapproval.";

            return RedirectToAction(
                nameof(Details),
                new { activityid });
        }

        // Display Delete Activity
        [HttpGet]
        [Authorize(Roles = "Admin,OrganizationAdmin")]
        public async Task<IActionResult> Delete(int? activityid)
        {
            if (activityid == null)
                return NotFound();

            var activity = await _context.Activities
                .Include(a => a.EventStatus)
                .Include(a => a.ApprovalStatus)
                .FirstOrDefaultAsync(
                    a => a.ActivityID == activityid);

            if (activity == null)
                return NotFound();

            if (!User.IsInRole("Admin") &&
                activity.CreatedByUserID != CurrentUserId)
                return Forbid();

            return View(activity);
        }

        // Delete Activity
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,OrganizationAdmin")]
        public async Task<IActionResult> DeleteConfirmed(
            int? activityid)
        {
            var activity = await _context.Activities
                .FindAsync(activityid);

            if (activity == null)
                return RedirectToAction(nameof(Index));

            if (!User.IsInRole("Admin") &&
                activity.CreatedByUserID != CurrentUserId)
                return Forbid();

            bool hasParticipants =
                await _context.ActivityParticipants
                    .AnyAsync(p =>
                        p.ActivityID == activityid);

            if (hasParticipants)
            {
                TempData["ErrorMessage"] =
                    "Cannot delete an activity with registered volunteers.";

                return RedirectToAction(
                    nameof(Details),
                    new { activityid });
            }

            _context.Activities.Remove(activity);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // Join Activity
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Volunteer")]
        public async Task<IActionResult> Join(int activityid)
        {
            if (CurrentUserId is not int userId)
                return Forbid();

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            var activity = await _context.Activities
                .FindAsync(activityid);

            if (activity == null)
                return NotFound();

            if (activity.ApprovalStatusID != 2)
                return NotFound();

            if (activity.EventStatusID != 1 ||
                activity.ActivityDate <= DateTime.Now)
            {
                TempData["ErrorMessage"] =
                    "This activity is not available for registration.";

                return RedirectToAction(
                    nameof(Details), new { activityid });
            }

            bool alreadyJoined =
                await _context.ActivityParticipants
                    .AnyAsync(p =>
                        p.ActivityID == activityid &&
                        p.UserID == userId);

            if (alreadyJoined)
            {
                TempData["ErrorMessage"] =
                    "You have already joined this activity.";

                return RedirectToAction(
                    nameof(Details), new { activityid });
            }

            int count = await _context.ActivityParticipants
                .CountAsync(p =>
                    p.ActivityID == activityid);

            if (count >= activity.MaxParticipants)
            {
                TempData["ErrorMessage"] =
                    "This activity is already full.";

                return RedirectToAction(
                    nameof(Details), new { activityid });
            }

            _context.ActivityParticipants.Add(
                new ActivityParticipant
                {
                    ActivityID = activityid,
                    UserID = userId
                });

            try
            {
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] =
                    "Successfully joined the activity!";
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();

                TempData["ErrorMessage"] =
                    "Unable to join. Please try again.";
            }

            return RedirectToAction(
                nameof(Details), new { activityid });
        }

        // Leave Activity
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Volunteer")]
        public async Task<IActionResult> Leave(int activityid)
        {
            if (CurrentUserId is not int userId)
                return Forbid();

            var row = await _context.ActivityParticipants
                .FirstOrDefaultAsync(p =>
                    p.ActivityID == activityid &&
                    p.UserID == userId);

            if (row != null)
            {
                _context.ActivityParticipants.Remove(row);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Successfully left the activity!";
            }

            bool isApproved = await _context.Activities
                .AnyAsync(a =>
                    a.ActivityID == activityid &&
                    a.ApprovalStatusID == 2);

            if (!isApproved)
                return RedirectToAction(nameof(Index));

            return RedirectToAction(
                nameof(Details), new { activityid });
        }
    }
}