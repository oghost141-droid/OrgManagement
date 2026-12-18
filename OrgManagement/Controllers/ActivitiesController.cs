
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Data;
using OrgManagement.Models;
using OrgManagement.Services;
using SkiaSharp;
using System.Security.Claims;

namespace OrgManagement.Controllers
{
    public class ActivitiesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly NotificationService _notificationService;

        private static readonly string[] AllowedPosterTypes =
            { ".jpg", ".jpeg", ".png" };

        private const long MaxPosterSize = 5 * 1024 * 1024;

        public ActivitiesController(
            ApplicationDbContext context,
            NotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        // Current logged-in user
        private int? CurrentUserId =>
            int.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out var id) ? id : null;

        // Dropdown list of organizations
        private void LoadOrganizations(int? selectedId = null)
        {
            ViewBag.OrganizationID = new SelectList(
                _context.Organizations.OrderBy(o => o.OrganizationName),
                "OrganizationID",
                "OrganizationName",
                selectedId);
        }

        // Check activity visibility
        private bool CanViewActivity(
            int approvalStatusId, int creatorId)
        {
            return approvalStatusId == 2 ||
                User.IsInRole("Admin") ||
                (User.IsInRole("OrganizationAdmin") &&
                 creatorId == CurrentUserId);
        }

        // Validate uploaded poster using SkiaSharp
        private async Task<(byte[] Data, string ContentType)?>
            ValidatePosterAsync(IFormFile? posterFile)
        {
            if (posterFile == null || posterFile.Length == 0)
            {
                ModelState.AddModelError(
                    "posterFile",
                    "Please upload an activity poster.");

                return null;
            }

            if (posterFile.Length > MaxPosterSize)
            {
                ModelState.AddModelError(
                    "posterFile",
                    "The poster must not exceed 5 MB.");

                return null;
            }

            var extension = Path.GetExtension(
                posterFile.FileName).ToLowerInvariant();

            if (extension != ".jpg" &&
                extension != ".jpeg" &&
                extension != ".png")
            {
                ModelState.AddModelError(
                    "posterFile",
                    "Only JPG, JPEG, and PNG files are allowed.");

                return null;
            }

            using var stream = new MemoryStream();

            await posterFile.CopyToAsync(stream);

            byte[] imageData = stream.ToArray();

            using var data = SKData.CreateCopy(imageData);
            using var codec = SKCodec.Create(data);

            if (codec == null)
            {
                ModelState.AddModelError(
                    "posterFile",
                    "Invalid or damaged image.");

                return null;
            }

            string contentType = codec.EncodedFormat switch
            {
                SKEncodedImageFormat.Jpeg => "image/jpeg",
                SKEncodedImageFormat.Png => "image/png",
                _ => string.Empty
            };

            if (string.IsNullOrEmpty(contentType) ||
                (extension == ".png" &&
                 contentType != "image/png") ||
                (extension != ".png" &&
                 contentType != "image/jpeg"))
            {
                ModelState.AddModelError(
                    "posterFile",
                    "Invalid image format.");

                return null;
            }

            if (codec.Info.Width <= 0 ||
                codec.Info.Height <= 0 ||
                codec.Info.Width > 4096 ||
                codec.Info.Height > 4096)
            {
                ModelState.AddModelError(
                    "posterFile",
                    "Image dimensions must not exceed 4096 x 4096 pixels.");

                return null;
            }

            var info = new SKImageInfo(
                codec.Info.Width,
                codec.Info.Height,
                SKColorType.Rgba8888,
                SKAlphaType.Premul);

            using var bitmap = new SKBitmap(info);

            if (bitmap.GetPixels() == IntPtr.Zero)
            {
                ModelState.AddModelError(
                    "posterFile",
                    "Unable to process the uploaded image.");

                return null;
            }

            var result = codec.GetPixels(
                info, bitmap.GetPixels());

            if (result != SKCodecResult.Success)
            {
                ModelState.AddModelError(
                    "posterFile",
                    "The uploaded image is damaged or invalid.");

                return null;
            }

            return (imageData, contentType);
        }

        // Display uploaded poster from database
        [HttpGet]
        public async Task<IActionResult> Poster(int activityid)
        {
            var poster = await _context.Activities
                .AsNoTracking()
                .Where(a => a.ActivityID == activityid)
                .Select(a => new
                {
                    a.PosterImage,
                    a.PosterContentType,
                    a.ApprovalStatusID,
                    a.CreatedByUserID
                })
                .FirstOrDefaultAsync();

            if (poster == null)
                return NotFound();

            if (!CanViewActivity(
                poster.ApprovalStatusID,
                poster.CreatedByUserID))
            {
                return NotFound();
            }

            if (poster.PosterImage == null ||
                poster.PosterImage.Length == 0)
            {
                return NotFound();
            }

            if (poster.PosterContentType != "image/jpeg" &&
                poster.PosterContentType != "image/png")
            {
                return NotFound();
            }

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Cache-Control"] = "no-store";

            return File(
                poster.PosterImage,
                poster.PosterContentType);
        }

        // Display Activities
        public async Task<IActionResult> Index(string? status)
        {
            var query = _context.Activities
                .Include(a => a.EventStatus)
                .Include(a => a.Organization)
                .Include(a => a.ApprovalStatus)
                .AsNoTracking()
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
                .Include(a => a.Organization)
                .FirstOrDefaultAsync(
                    a => a.ActivityID == activityid);

            if (activity == null)
                return NotFound();

            if (!CanViewActivity(
                activity.ApprovalStatusID,
                activity.CreatedByUserID))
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
            LoadOrganizations();

            return View();
        }

        // Create Activity with poster upload
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "OrganizationAdmin")]
        [RequestSizeLimit(7 * 1024 * 1024)]
        public async Task<IActionResult> Create(
            [Bind("ActivityName,CatchyPhrase,ActivityDate,ActivityEndDate,Description,ContactLink,MaxParticipants,OrganizationID")]
            Activity activity,
            IFormFile? posterFile)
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
            ModelState.Remove(nameof(Activity.PosterURL));
            ModelState.Remove(nameof(Activity.Organization));

            if (activity.ActivityDate <=
                ActivityStatusService.PhilippineNow())
            {
                ModelState.AddModelError(
                    nameof(Activity.ActivityDate),
                    "Activity date must be in the future.");
            }

            if (!activity.ActivityEndDate.HasValue)
            {
                ModelState.AddModelError(
                    nameof(Activity.ActivityEndDate),
                    "Activity end date is required.");
            }
            else if (activity.ActivityEndDate.Value <=
                     activity.ActivityDate)
            {
                ModelState.AddModelError(
                    nameof(Activity.ActivityEndDate),
                    "End date must be later than the start date.");
            }

            var poster = await ValidatePosterAsync(posterFile);

            if (!ModelState.IsValid || poster == null)
            {
                LoadOrganizations(activity.OrganizationID);

                return View(activity);
            }

            // Store uploaded poster
            activity.PosterImage = poster.Value.Data;
            activity.PosterContentType = poster.Value.ContentType;
            activity.PosterURL = string.Empty;

            // Automatically assign creator
            activity.CreatedByUserID = userId;
            activity.CreatedByUser = orgAdmin;

            // Default statuses
            activity.EventStatusID = 1;
            activity.ApprovalStatusID = 1;
            activity.ReviewedByUserID = null;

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

        // Edit Activity with optional poster replacement
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "OrganizationAdmin")]
        [RequestSizeLimit(7 * 1024 * 1024)]
        public async Task<IActionResult> Edit(
            int? activityid,
            [Bind("ActivityID,ActivityName,CatchyPhrase,ActivityDate,ActivityEndDate,Description,ContactLink,MaxParticipants")]
            Activity form,
            IFormFile? posterFile)
        {
            if (activityid != form.ActivityID)
                return NotFound();

            ModelState.Remove(nameof(Activity.CreatedByUser));
            ModelState.Remove(nameof(Activity.ReviewedByUser));
            ModelState.Remove(nameof(Activity.EventStatus));
            ModelState.Remove(nameof(Activity.ApprovalStatus));
            ModelState.Remove(nameof(Activity.PosterURL));

            // Validate replacement image if provided
            (byte[] Data, string ContentType)? poster = null;

            if (posterFile != null)
            {
                poster = await ValidatePosterAsync(posterFile);
            }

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

            if (activity.EventStatusID != 1 ||
                activity.ActivityDate <=
                ActivityStatusService.PhilippineNow())
            {
                ModelState.AddModelError("",
                    "Only upcoming activities can be edited.");
            }

            if (form.ActivityDate <=
                ActivityStatusService.PhilippineNow())
            {
                ModelState.AddModelError(
                    nameof(Activity.ActivityDate),
                    "Activity date must be in the future.");
            }

            if (!form.ActivityEndDate.HasValue)
            {
                ModelState.AddModelError(
                    nameof(Activity.ActivityEndDate),
                    "Activity end date is required.");
            }
            else if (form.ActivityEndDate.Value <=
                     form.ActivityDate)
            {
                ModelState.AddModelError(
                    nameof(Activity.ActivityEndDate),
                    "End date must be later than the start date.");
            }

            // Require a poster if none exists
            if (poster == null &&
                (activity.PosterImage == null ||
                 activity.PosterImage.Length == 0) &&
                string.IsNullOrWhiteSpace(activity.PosterURL))
            {
                ModelState.AddModelError(
                    "posterFile",
                    "Please upload an activity poster.");
            }

            if (!ModelState.IsValid)
            {
                form.PosterImage = activity.PosterImage;
                form.PosterContentType = activity.PosterContentType;
                form.PosterURL = activity.PosterURL;

                return View(form);
            }

            // Replace poster only when a new file is uploaded
            if (poster != null)
            {
                activity.PosterImage = poster.Value.Data;
                activity.PosterContentType = poster.Value.ContentType;
                activity.PosterURL = string.Empty;
            }

            activity.ActivityName = form.ActivityName;
            activity.CatchyPhrase = form.CatchyPhrase;
            activity.ActivityDate = form.ActivityDate;
            activity.ActivityEndDate = form.ActivityEndDate;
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
                .Include(a => a.Organization)
                .FirstOrDefaultAsync(
                    a => a.ActivityID == activityid);

            if (activity == null)
                return NotFound();

            if (!User.IsInRole("Admin") &&
                activity.CreatedByUserID != CurrentUserId)
            {
                return Forbid();
            }

            return View(activity);
        }

        // Delete Activity
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,OrganizationAdmin")]
        public async Task<IActionResult> DeleteConfirmed(
            int? activityid)
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            var activity = await _context.Activities
                .FindAsync(activityid);

            if (activity == null)
                return RedirectToAction(nameof(Index));

            if (!User.IsInRole("Admin") &&
                activity.CreatedByUserID != CurrentUserId)
            {
                return Forbid();
            }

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
            await transaction.CommitAsync();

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
                activity.ActivityDate <=
                ActivityStatusService.PhilippineNow())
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

            _notificationService.NotifyUser(
                userId,
                activityid,
                $"You successfully joined {activity.ActivityName}.",
                "Joined"
            );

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

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            var row = await _context.ActivityParticipants
                .Include(p => p.Activity)
                .FirstOrDefaultAsync(p =>
                    p.ActivityID == activityid &&
                    p.UserID == userId);

            if (row != null)
            {
                _context.ActivityParticipants.Remove(row);

                _notificationService.NotifyUser(
                    userId,
                    activityid,
                    $"You have left {row.Activity.ActivityName}.",
                    "Left"
                );

                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Successfully left the activity!";
            }

            await transaction.CommitAsync();

            bool isApproved = await _context.Activities
                .AnyAsync(a =>
                    a.ActivityID == activityid &&
                    a.ApprovalStatusID == 2);

            if (!isApproved)
                return RedirectToAction(nameof(Index));

            return RedirectToAction(
                nameof(Details),
                new { activityid });
        }

        // Update Activity Status with improved error handling
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,OrganizationAdmin")]
        public async Task<IActionResult> UpdateActivityStatus(
            int activityid,
            string updateType,
            DateTime? newDate)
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

            // Only admins or the activity creator can update it.
            if (!User.IsInRole("Admin") &&
                activity.CreatedByUserID != userId)
            {
                return Forbid();
            }

            // Return validation errors to Activity Details
            IActionResult ShowError(string error)
            {
                TempData["StatusErrorMessage"] = error;

                return RedirectToAction(
                    nameof(Details),
                    new { activityid });
            }

            if (!ModelState.IsValid)
            {
                return ShowError(
                    "Please enter a valid date and time.");
            }

            // Only approved activities may be updated.
            if (activity.ApprovalStatusID != 2)
            {
                return ShowError(
                    "This activity is not yet approved.");
            }

            // Completed and cancelled activities are final.
            if (activity.EventStatusID == 3 ||
                activity.EventStatusID == 4)
            {
                return ShowError(
                    "This activity can no longer be updated.");
            }

            string message;
            string notificationType;

            switch (updateType)
            {
                case "Postponed":

                    if (activity.EventStatusID != 1 ||
                        activity.ActivityDate <=
                        ActivityStatusService.PhilippineNow())
                    {
                        return ShowError(
                            "Only upcoming activities can be postponed.");
                    }

                    activity.EventStatusID = 5;

                    notificationType = "Postponed";

                    message =
                        $"{activity.ActivityName} has been postponed.";

                    break;

                case "Cancelled":

                    activity.EventStatusID = 4;

                    notificationType = "Cancelled";

                    message =
                        $"{activity.ActivityName} has been cancelled.";

                    break;

                case "Rescheduled":

                    if (activity.EventStatusID != 1 &&
                        activity.EventStatusID != 5)
                    {
                        return ShowError(
                            "This activity cannot be rescheduled.");
                    }

                    if (activity.EventStatusID == 1 &&
                        activity.ActivityDate <=
                        ActivityStatusService.PhilippineNow())
                    {
                        return ShowError(
                            "This activity has already started.");
                    }

                    // Empty date and time validation
                    if (!newDate.HasValue)
                    {
                        return ShowError(
                            "Please select a date and time before rescheduling.");
                    }

                    // Past date and time validation
                    if (newDate.Value <=
                        ActivityStatusService.PhilippineNow())
                    {
                        return ShowError(
                            "The new schedule must be in the future.");
                    }

                    // Same schedule validation
                    if (activity.EventStatusID == 1 &&
                        activity.ActivityDate == newDate.Value)
                    {
                        return ShowError(
                            "Please select a different date and time.");
                    }

                    // Preserve the original activity duration
                    if (activity.ActivityEndDate.HasValue &&
                        activity.ActivityEndDate.Value >
                        activity.ActivityDate)
                    {
                        TimeSpan duration =
                            activity.ActivityEndDate.Value -
                            activity.ActivityDate;

                        activity.ActivityEndDate =
                            newDate.Value.Add(duration);
                    }

                    activity.ActivityDate = newDate.Value;
                    activity.EventStatusID = 1;

                    notificationType = "Rescheduled";

                    message =
                        $"{activity.ActivityName} has been " +
                        $"rescheduled to {newDate.Value:MMM d, yyyy h:mm tt}.";

                    break;

                default:

                    return ShowError(
                        "Invalid activity status update.");
            }

            await _notificationService.NotifyParticipantsAsync(
                activityid,
                message,
                notificationType
            );

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                "Activity updated. Registered volunteers have been notified.";

            return RedirectToAction(
                nameof(Details),
                new { activityid });
        }
    }
}