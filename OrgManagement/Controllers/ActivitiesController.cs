using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Models;
using OrgManagement.Data;
using Microsoft.AspNetCore.Mvc.Rendering;


namespace OrgManagement.Controllers
{
    public class ActivitiesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ActivitiesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: ACTIVITIES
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
                .Include(a => a.ReviewedByUser)
                .Include(a => a.EventStatus)
                .Include(a => a.ApprovalStatus)
                .FirstOrDefaultAsync(m => m.ActivityID == activityid);
            if (activity == null) return NotFound();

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
        public async Task<IActionResult> Edit(int? activityid)
        {
            if (activityid == null) return NotFound();

            var activity = await _context.Activities.FindAsync(activityid);
            if (activity == null) return NotFound();

            LoadStatusLists(activity);
            return View(activity);
        }

        // POST: Activities/Edit
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int? activityid, [Bind("ActivityID,CreatedByUserID,ReviewedByUserID,PosterURL,ActivityName,CatchyPhrase,ActivityDate,Description,ContactLink,EventStatusID,ApprovalStatusID,MaxParticipants")] Activity activity)
        {
            if (activityid != activity.ActivityID) return NotFound();

            // Navigation properties aren't posted by the form
            ModelState.Remove(nameof(Activity.CreatedByUser));
            ModelState.Remove(nameof(Activity.ReviewedByUser));
            ModelState.Remove(nameof(Activity.EventStatus));
            ModelState.Remove(nameof(Activity.ApprovalStatus));

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(activity);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ActivityExists(activity.ActivityID)) return NotFound();
                    throw;
                }
                return RedirectToAction(nameof(Index));
            }

            LoadStatusLists(activity);
            return View(activity);
        }

        // GET: Activities/Delete
        public async Task<IActionResult> Delete(int? activityid)
        {
            if (activityid == null) return NotFound();

            var activity = await _context.Activities
                .Include(a => a.EventStatus)
                .Include(a => a.ApprovalStatus)
                .FirstOrDefaultAsync(m => m.ActivityID == activityid);
            if (activity == null) return NotFound();

            return View(activity);
        }


        // POST: ACTIVITYS/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int? activityid)
        {
            var activity = await _context.Activities.FindAsync(activityid);
            if (activity != null)
            {
                _context.Activities.Remove(activity);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool ActivityExists(int? activityid)
        {
            return _context.Activities.Any(e => e.ActivityID == activityid);
        }

        private void LoadStatusLists(Activity activity)
        {
            ViewData["EventStatusID"] = new SelectList(_context.EventStatuses, "EventStatusID", "StatusType", activity.EventStatusID);
            ViewData["ApprovalStatusID"] = new SelectList(_context.ApprovalStatuses, "ApprovalStatusID", "ApprovalType", activity.ApprovalStatusID);
        }
    }
}