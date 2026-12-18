    using System.ComponentModel.DataAnnotations;

    namespace OrgManagement.Models
    {
        public class User
        {
            [Key]
            public int UserID { get; set; }

            [Required]
            [StringLength(100)]
            public string UserName { get; set; } = string.Empty;

            [Required]
            [EmailAddress]
            [StringLength(256)]
            public string Email { get; set; } = string.Empty;

            [Required]
            public string PasswordHash { get; set; } = string.Empty;

            // Organization relationship
            public int? OrganizationID { get; set; }

            public Organization? Organization { get; set; }
        }
    }