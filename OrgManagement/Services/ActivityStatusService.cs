using Microsoft.EntityFrameworkCore;
using OrgManagement.Data;

namespace OrgManagement.Services
{
    public class ActivityStatusService
    {
        private readonly ApplicationDbContext _context;

        public ActivityStatusService(ApplicationDbContext context)
        {
            _context = context;
        }

        // Philippine date and time
        public static DateTime PhilippineNow()
        {
            return DateTime.UtcNow.AddHours(8);
        }

        public async Task UpdateStatusesAsync()
        {
            var now = PhilippineNow();

            // Mark finished activities as Completed
            await _context.Activities
                .Where(a =>
                    a.ApprovalStatusID == 2 &&
                    (a.EventStatusID == 1 ||
                     a.EventStatusID == 2) &&
                    a.ActivityEndDate.HasValue &&
                    a.ActivityEndDate.Value > a.ActivityDate &&
                    a.ActivityEndDate.Value <= now)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(a => a.EventStatusID, 3));

            // Mark started activities as Ongoing
            await _context.Activities
                .Where(a =>
                    a.ApprovalStatusID == 2 &&
                    a.EventStatusID == 1 &&
                    a.ActivityDate <= now &&
                    (!a.ActivityEndDate.HasValue ||
                     a.ActivityEndDate.Value > now))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(a => a.EventStatusID, 2));
        }
    }
}