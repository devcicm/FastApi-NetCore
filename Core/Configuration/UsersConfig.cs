namespace FastApi_NetCore.Core.Configuration
{
    public class UsersConfig
    {
        public Dictionary<string, UserCredentials> Users { get; set; } = new();
    }

    public class UserCredentials
    {
        public string PasswordHash { get; set; } = string.Empty;
        public string[] Roles { get; set; } = Array.Empty<string>();
        public bool IsEnabled { get; set; } = true;
        public string? Email { get; set; }
    }
}
