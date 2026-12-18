using System.ComponentModel.DataAnnotations;

namespace OrgManagement.Models
{
    public class EventStatus
    {
        [Key]
        public int EventStatusID { get; set; }

        [Required]
        [StringLength(50)]
        public string StatusType { get; set; } = string.Empty;
    }
}