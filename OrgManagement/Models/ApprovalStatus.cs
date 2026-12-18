using System.ComponentModel.DataAnnotations;

namespace OrgManagement.Models
{
    public class ApprovalStatus
    {
        [Key]
        public int ApprovalStatusID { get; set; }

        [Required]
        [StringLength(50)]
        public string ApprovalType { get; set; } = string.Empty;
    }
}