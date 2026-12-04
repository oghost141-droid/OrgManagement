using System.ComponentModel.DataAnnotations;

namespace OrgManagement.Models
{
    public class ActivityParticipant
    {
        [Key]
        public int ParticipantsID { get; set; }

        public int ActivityID { get; set; }

        public int UserID { get; set; }

        public Activity Activity { get; set; } = null!;

        public User User { get; set; } = null!;
    }
}