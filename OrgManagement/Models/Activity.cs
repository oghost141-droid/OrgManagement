using System.ComponentModel.DataAnnotations;

namespace OrgManagement.Models
{
    public class Activity
    {
        [Key]
        public int ActivityID { get; set; }

        public int CreatedByUserID { get; set; }

        public int? ReviewedByUserID { get; set; }

        [Required]
        public string PosterURL { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string ActivityName { get; set; } = string.Empty;

        [Required]
        public string CatchyPhrase { get; set; } = string.Empty;

        public DateTime ActivityDate { get; set; }

        [Required]
        public string Description { get; set; } = string.Empty;

        [Required]
        public string ContactLink { get; set; } = string.Empty;

        public int EventStatusID { get; set; }

        public int ApprovalStatusID { get; set; }

        [Range(1, int.MaxValue)]
        public int MaxParticipants { get; set; }

        public User CreatedByUser { get; set; } = null!;

        public User? ReviewedByUser { get; set; }

        public EventStatus EventStatus { get; set; } = null!;

        public ApprovalStatus ApprovalStatus { get; set; } = null!;
    }
}