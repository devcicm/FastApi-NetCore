namespace FastApi_NetCore.Core.Configuration
{
    public class DemoConfig
    {
        public Dictionary<string, DemoUserCredentials> Users { get; set; } = new();
    }

    public class DemoUserCredentials
    {
        public string Password { get; set; } = string.Empty;
        public string[] Roles { get; set; } = Array.Empty<string>();
    }
}
