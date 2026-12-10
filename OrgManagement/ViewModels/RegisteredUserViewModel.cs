namespace OrgManagement.ViewModels
{
    public class RegisteredUserViewModel
    {
        public int UserID { get; set; }

        public string UserName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public List<string> Roles { get; set; } = new();
    }
}