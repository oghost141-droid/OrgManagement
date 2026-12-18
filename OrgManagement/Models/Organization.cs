using System.ComponentModel.DataAnnotations;

namespace OrgManagement.Models
{
    public class Organization
    {
        [Key]
        public int OrganizationID { get; set; }

        [Required]
        [StringLength(150)]
        public string OrganizationName { get; set; } = string.Empty;

        [StringLength(30)]
        public string? Acronym { get; set; }

        [StringLength(1000)]
        public string? Description { get; set; }

        [StringLength(100)]
        public string? Category { get; set; }

        public string? LogoURL { get; set; }

        public ICollection<Activity> Activities { get; set; }
            = new List<Activity>();
    }
}
