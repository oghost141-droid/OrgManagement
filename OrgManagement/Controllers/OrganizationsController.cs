
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Data;
using OrgManagement.Models;

namespace OrgManagement.Controllers
{
    public class OrganizationsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public OrganizationsController(
            ApplicationDbContext context)
        {
            _context = context;
        }

        // Display all organizations
        public async Task<IActionResult> Index(string? search)
        {
            var query = _context.Organizations
                .AsNoTracking()
                .AsQueryable();

            // Search organizations
            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                query = query.Where(o =>
                    o.OrganizationName.Contains(search) ||
                    (o.Acronym != null &&
                     o.Acronym.Contains(search)) ||
                    (o.Category != null &&
                     o.Category.Contains(search)));
            }

            ViewBag.CurrentSearch = search;

            var organizations = await query
                .OrderBy(o => o.OrganizationName)
                .ToListAsync();

            return View(organizations);
        }

        // Display organization and its approved activities
        public async Task<IActionResult> Details(int id)
        {
            var organization = await _context.Organizations
                .AsNoTracking()
                .FirstOrDefaultAsync(o =>
                    o.OrganizationID == id);

            if (organization == null)
                return NotFound();

            organization.Activities = await _context.Activities
                .AsNoTracking()
                .Where(a =>
                    a.OrganizationID == id &&
                    a.ApprovalStatusID == 2)
                .Include(a => a.EventStatus)
                .Include(a => a.ApprovalStatus)
                .OrderBy(a => a.ActivityDate)
                .ToListAsync();

            return View(organization);
        }
    }
}
