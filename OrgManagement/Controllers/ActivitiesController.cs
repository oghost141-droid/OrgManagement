using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Models;
using OrgManagement.Data;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;


namespace OrgManagement.Controllers
{
    public class ActivitiesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ActivitiesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Activities/Index
        public async Task<IActionResult> Index(string? status)
        {
            var query = _context.Activities
                .Include(a => a.EventStatus)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status))
            {
                query = query.Where(a => a.EventStatus.StatusType == status);
            }

            ViewBag.CurrentStatus = status;
            return View(await query.OrderBy(a => a.ActivityDate).ToListAsync());
        }

        // GET: Activities/Details
        public async Task<IActionResult> Details(int? activityid)
        {
            if (activityid == null) return NotFound();

            var activity = await _context.Activities
                .Include(a => a.CreatedByUser)
                .Include(a => a.EventStatus)
                .Include(a => a.ApprovalStatus)
                .FirstOrDefaultAsync(m => m.ActivityID == activityid);
            if (activity == null) return NotFound();

            // Used by the Volunteer buttons in Part 3
            ViewBag.ParticipantCount = await _context.ActivityParticipants
                .CountAsync(p => p.ActivityID == activityid);
            ViewBag.HasJoined = CurrentUserId != null && await _context.ActivityParticipants
                .AnyAsync(p => p.ActivityID == activityid && p.UserID == CurrentUserId);

            return View(activity);
        }

        // GET: Activities/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: ACTIVITYS/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("ActivityID,CreatedByUserID,ReviewedByUserID,PosterURL,ActivityName,CatchyPhrase,ActivityDate,Description,ContactLink,EventStatusID,ApprovalStatusID,MaxParticipants,CreatedByUser,ReviewedByUser,EventStatus,ApprovalStatus")] Activity activity)
        {
            ModelState.Remove(nameof(Activity.CreatedByUserID));
            ModelState.Remove("CreatedByUser.UserName");
            ModelState.Remove("CreatedByUser.PasswordHash");
            ModelState.Remove(nameof(Activity.ReviewedByUser));
            ModelState.Remove(nameof(Activity.EventStatus));
            ModelState.Remove(nameof(Activity.ApprovalStatus));

            var email = activity.CreatedByUser?.Email?.Trim();

            if (string.IsNullOrWhiteSpace(email))
            {
                ModelState.AddModelError("CreatedByUser.Email", "Email of the Activity's creator is required.");
            }
            else
            {
                var orgAdmin = await _context.Users
                    .FirstOrDefaultAsync(u => u.Email == email);

                if (orgAdmin == null)
                {
                    ModelState.AddModelError("CreatedByUser.Email", "No user found with that email.");
                }
                else
                {
                    var isOrgAdmin = await _context.UserRoles
                .AnyAsync(ur => ur.UserID == orgAdmin.UserID && ur.Role.RoleName == "OrganizationAdmin");

                    if (!isOrgAdmin)
                    {
                        ModelState.AddModelError("CreatedByUser.Email", "This user is not an Organization Admin.");
                    }
                    else
                    {
                        activity.CreatedByUser = orgAdmin;
                        activity.CreatedByUserID = orgAdmin.UserID;
                        ModelState.Remove(nameof(Activity.CreatedByUser));
                    }
                }
            }

            // Automatically assign default status IDs on creation
            activity.EventStatusID = 1;
            activity.ApprovalStatusID = 1;

            if (ModelState.IsValid)
            {
                _context.Add(activity);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(activity);
        }

        // GET: Activities/Edit
        [Authorize(Roles = "OrganizationAdmin")]
        public async Task<IActionResult> Edit(int? activityid)
        {
            if (activityid == null) return NotFound();

            var activity = await _context.Activities.FindAsync(activityid);
            if (activity == null) return NotFound();
            if (activity.CreatedByUserID != CurrentUserId) return Forbid();

            return View(activity);
        }

        //POST: Actvivties/Edit
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "OrganizationAdmin")]
        public async Task<IActionResult> Edit(int? activityid,
            [Bind("ActivityID,PosterURL,ActivityName,CatchyPhrase,ActivityDate,Description,ContactLink,MaxParticipants")] Activity form)
        {
            if (activityid != form.ActivityID) return NotFound();

            // These aren't on the form, so don't validate them
            ModelState.Remove(nameof(Activity.CreatedByUser));
            ModelState.Remove(nameof(Activity.ReviewedByUser));
            ModelState.Remove(nameof(Activity.EventStatus));
            ModelState.Remove(nameof(Activity.ApprovalStatus));

            var activity = await _context.Activities.FindAsync(activityid);
            if (activity == null) return NotFound();
            if (activity.CreatedByUserID != CurrentUserId) return Forbid();

            if (ModelState.IsValid)
            {
                // Copy only the fields the creator is allowed to change
                activity.PosterURL = form.PosterURL;
                activity.ActivityName = form.ActivityName;
                activity.CatchyPhrase = form.CatchyPhrase;
                activity.ActivityDate = form.ActivityDate;
                activity.Description = form.Description;
                activity.ContactLink = form.ContactLink;
                activity.MaxParticipants = form.MaxParticipants;

                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(form);
        }

        // GET: Activities/Delete
        [Authorize(Roles = "Admin,OrganizationAdmin")]
        public async Task<IActionResult> Delete(int? activityid)
        {
            if (activityid == null) return NotFound();

            var activity = await _context.Activities
                .Include(a => a.EventStatus)
                .Include(a => a.ApprovalStatus)
                .FirstOrDefaultAsync(m => m.ActivityID == activityid);
            if (activity == null) return NotFound();

            if (!User.IsInRole("Admin") && activity.CreatedByUserID != CurrentUserId)
                return Forbid();

            return View(activity);
        }

        // POST: ACTIVITYS/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,OrganizationAdmin")]
        public async Task<IActionResult> DeleteConfirmed(int? activityid)
        {
            var activity = await _context.Activities.FindAsync(activityid);
            if (activity == null) return RedirectToAction(nameof(Index));

            if (!User.IsInRole("Admin") && activity.CreatedByUserID != CurrentUserId)
                return Forbid();

            _context.Activities.Remove(activity);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool ActivityExists(int? activityid)
        {
            return _context.Activities.Any(e => e.ActivityID == activityid);
        }

        private int? CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

        private void LoadStatusLists(Activity activity)
        {
            ViewData["EventStatusID"] = new SelectList(_context.EventStatuses, "EventStatusID", "StatusType", activity.EventStatusID);
            ViewData["ApprovalStatusID"] = new SelectList(_context.ApprovalStatuses, "ApprovalStatusID", "ApprovalType", activity.ApprovalStatusID);
        }

        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Volunteer")]
        public async Task<IActionResult> Leave(int activityid)
        {
            var userId = CurrentUserId!.Value;
            var row = await _context.ActivityParticipants
                .FirstOrDefaultAsync(p => p.ActivityID == activityid && p.UserID == userId);

            if (row != null)
            {
                _context.ActivityParticipants.Remove(row);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Details), new { activityid });
        }
    }
}