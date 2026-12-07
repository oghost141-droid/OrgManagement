using System.ComponentModel.DataAnnotations;

namespace OrgManagement.Models
{
    public class Activity
    {
        [Key]
        public int ActivityID { get; set; }

        public int CreatedByUserID { get; set; }

        public int? ReviewedByUserID { get; set; }

        [Required(ErrorMessage = "A picture describing the Activity is required")]
        public string PosterURL { get; set; } = string.Empty;

        [Required(ErrorMessage = "Activity Name must be provided.")]
        [StringLength(50, MinimumLength = 5, ErrorMessage = "Activity Name must be between 5 and 50 characters")]
        public string ActivityName { get; set; } = string.Empty;

        [Required(ErrorMessage = "A short description about the activity must be provided.")]
        public string CatchyPhrase { get; set; } = string.Empty;

        public DateTime ActivityDate { get; set; }

        [Required (ErrorMessage = "Activity description must be provided.")]
        [StringLength(150, MinimumLength = 5, ErrorMessage = "Activity Name must be between 5 and 150 characters")]
        public string Description { get; set; } = string.Empty;

        [Required (ErrorMessage = "Contact person must be included")]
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