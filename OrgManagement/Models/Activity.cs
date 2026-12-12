using System.ComponentModel.DataAnnotations;

namespace OrgManagement.Models
{
    public class Activity
    {
        [Key]
        public int ActivityID { get; set; }

        public int CreatedByUserID { get; set; }
        public int? OrganizationID { get; set; }
        public int? ReviewedByUserID { get; set; }

        // Retain existing poster URLs
        public string PosterURL { get; set; } = string.Empty;

        // Uploaded poster image
        public byte[]? PosterImage { get; set; }

        // Image format
        [StringLength(50)]
        public string? PosterContentType { get; set; }

        [Required(ErrorMessage = "Activity Name must be provided.")]
        [StringLength(150, MinimumLength = 5,
            ErrorMessage = "Activity Name must be between 5 and 150 characters")]
        public string ActivityName { get; set; } = string.Empty;

        [Required(ErrorMessage = "A short description about the activity must be provided.")]
        public string CatchyPhrase { get; set; } = string.Empty;

        // Activity start date and time
        public DateTime ActivityDate { get; set; }

        // Activity end date and time
        public DateTime? ActivityEndDate { get; set; }

        [Required(ErrorMessage = "Activity description must be provided.")]
        public string Description { get; set; } = string.Empty;

        [Required(ErrorMessage = "Contact person must be included")]
        public string ContactLink { get; set; } = string.Empty;

        public int EventStatusID { get; set; }

        public int ApprovalStatusID { get; set; }

        [Range(1, int.MaxValue)]
        public int MaxParticipants { get; set; }

        [Required(ErrorMessage = "Email of the Activity's creator is required.")]
        public User CreatedByUser { get; set; } = null!;

        public User? ReviewedByUser { get; set; }

        public EventStatus EventStatus { get; set; } = null!;

        public ApprovalStatus ApprovalStatus { get; set; } = null!;

        public Organization? Organization { get; set; }
    }
}