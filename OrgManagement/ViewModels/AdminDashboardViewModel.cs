using OrgManagement.Models;

namespace OrgManagement.ViewModels
{
    public class AdminDashboardViewModel
    {
        public int TotalUsers { get; set; }

        public int TotalActivities { get; set; }

        public int PendingActivities { get; set; }

        public int ApprovedActivities { get; set; }

        public List<Activity> PendingRequests { get; set; } = new();
    }
}