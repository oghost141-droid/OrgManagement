using Microsoft.AspNetCore.Mvc;
using OrgManagement.Models.Features;

namespace OrgManagement.Controllers
{
    public class ActivityController : Controller
    {
        public IActionResult Index(string? status)
        {
            var now = DateTime.Now;

            // Sample data: one activity for each status
            var activities = new List<OrgActivity>
            {
                new() { Id = 1, Title = "Tree Planting Drive", Description = "Community tree planting at the barangay park.",
                        StartDate = now.AddDays(5), EndDate = now.AddDays(5).AddHours(4) },
                new() { Id = 2, Title = "Relief Goods Packing", Description = "Packing relief goods for families affected by the typhoon.",
                        StartDate = now.AddHours(-2), EndDate = now.AddHours(3) },
                new() { Id = 3, Title = "Coastal Clean-up", Description = "Clean-up drive along the coastline.",
                        StartDate = now.AddDays(-7), EndDate = now.AddDays(-7).AddHours(5) },
                new() { Id = 4, Title = "Community Health Fair", Description = "Free health check-ups and medical consultations.",
                        StartDate = now.AddDays(2), EndDate = now.AddDays(2).AddHours(6) },
            };

            if (!string.IsNullOrEmpty(status))
                activities = activities.Where(a => a.Status == status).ToList();

            ViewBag.CurrentStatus = status;
            return View(activities);
        }
    }
}