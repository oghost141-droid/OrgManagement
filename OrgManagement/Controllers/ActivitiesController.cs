using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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

        // GET: ACTIVITYS
        public async Task<IActionResult> Index()
        {
            return View(await _context.Activities.ToListAsync());
        }

        // GET: ACTIVITYS/Details/5
        public async Task<IActionResult> Details(int? activityid)
        {
            if (activityid == null)
            {
                return NotFound();
            }

            var activity = await _context.Activities
                .FirstOrDefaultAsync(m => m.ActivityID == activityid);
            if (activity == null)
            {
                return NotFound();
            }

            return View(activity);
        }

        // GET: ACTIVITYS/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: ACTIVITYS/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("ActivityID,CreatedByUserID,ReviewedByUserID,PosterURL,ActivityName,CatchyPhrase,ActivityDate,Description,ContactLink,EventStatusID,ApprovalStatusID,MaxParticipants,CreatedByUser,ReviewedByUser,EventStatus,ApprovalStatus")] Activity activity)
        {
            if (ModelState.IsValid)
            {
                _context.Add(activity);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(activity);
        }

        // GET: ACTIVITYS/Edit/5
        public async Task<IActionResult> Edit(int? activityid)
        {
            if (activityid == null)
            {
                return NotFound();
            }

            var activity = await _context.Activities.FindAsync(activityid);
            if (activity == null)
            {
                return NotFound();
            }
            return View(activity);
        }

        // POST: ACTIVITYS/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int? activityid, [Bind("ActivityID,CreatedByUserID,ReviewedByUserID,PosterURL,ActivityName,CatchyPhrase,ActivityDate,Description,ContactLink,EventStatusID,ApprovalStatusID,MaxParticipants,CreatedByUser,ReviewedByUser,EventStatus,ApprovalStatus")] Activity activity)
        {
            if (activityid != activity.ActivityID)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(activity);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ActivityExists(activity.ActivityID))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            return View(activity);
        }

        // GET: ACTIVITYS/Delete/5
        public async Task<IActionResult> Delete(int? activityid)
        {
            if (activityid == null)
            {
                return NotFound();
            }

            var activity = await _context.Activities
                .FirstOrDefaultAsync(m => m.ActivityID == activityid);
            if (activity == null)
            {
                return NotFound();
            }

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
    }
}