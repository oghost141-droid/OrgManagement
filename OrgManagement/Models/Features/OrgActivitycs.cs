using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrgManagement.Models.Features
{
    public class OrgActivity
    {
        public int Id { get; set; }

        [Required]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        [Required]
        public DateTime StartDate { get; set; }

        [Required]
        public DateTime EndDate { get; set; }

        [NotMapped]
        public string Status
        {
            get
            {
                var now = DateTime.Now;
                if (now < StartDate) return "Upcoming";
                if (now <= EndDate) return "Ongoing";
                return "Completed";
            }
        }
    }
}