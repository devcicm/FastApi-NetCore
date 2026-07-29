namespace FastApi_NetCore.Core.Cpanel.Configuration
{
    public static class CpanelPermissions
    {
        public const string SettingsRead = "settings:read";
        public const string SettingsWrite = "settings:write";
        public const string SettingsSecretsWrite = "settings:secrets:write";
        public const string SettingsRestart = "settings:restart";
        public const string SettingsRollback = "settings:rollback";

        public const string FeaturesRead = "features:read";
        public const string FeaturesToggle = "features:toggle";
        public const string FeaturesConfigWrite = "features:config:write";

        public const string TenantsRead = "tenants:read";
        public const string TenantsWrite = "tenants:write";
        public const string TenantsDelete = "tenants:delete";

        public const string UsersRead = "users:read";
        public const string UsersWrite = "users:write";
        public const string UsersDelete = "users:delete";

        public const string ContractsRead = "contracts:read";
        public const string ContractsWrite = "contracts:write";
        public const string ContractsDelete = "contracts:delete";

        public const string WafRead = "waf:read";
        public const string WafToggle = "waf:toggle";
        public const string WafUnblockIp = "waf:unblock";

        public const string NotificationsRead = "notifications:read";
        public const string NotificationsWrite = "notifications:write";

        public const string RestartRead = "restart:read";
        public const string RestartExecute = "restart:execute";

        public const string HistoryRead = "history:read";
        public const string HistoryExport = "history:export";

        public const string All = "*";
    }

    public static class CpanelRoles
    {
        public const string AdminMaestro = "AdminMaestro";
        public const string AdminTenant = "AdminTenant";
        public const string Operator = "Operator";
        public const string Viewer = "Viewer";

        public static readonly Dictionary<string, string[]> RolePermissions = new()
        {
            [AdminMaestro] = new[]
            {
                CpanelPermissions.All
            },
            [AdminTenant] = new[]
            {
                CpanelPermissions.SettingsRead,
                CpanelPermissions.SettingsWrite,
                CpanelPermissions.FeaturesRead,
                CpanelPermissions.FeaturesToggle,
                CpanelPermissions.TenantsRead,
                CpanelPermissions.TenantsWrite,
                CpanelPermissions.UsersRead,
                CpanelPermissions.UsersWrite,
                CpanelPermissions.ContractsRead,
                CpanelPermissions.ContractsWrite,
                CpanelPermissions.WafRead,
                CpanelPermissions.NotificationsRead
            },
            [Operator] = new[]
            {
                CpanelPermissions.SettingsRead,
                CpanelPermissions.FeaturesRead,
                CpanelPermissions.TenantsRead,
                CpanelPermissions.ContractsRead,
                CpanelPermissions.WafRead,
                CpanelPermissions.NotificationsRead
            },
            [Viewer] = new[]
            {
                CpanelPermissions.TenantsRead,
                CpanelPermissions.ContractsRead,
                CpanelPermissions.WafRead
            }
        };

        public static bool HasPermission(string role, string permission)
        {
            if (RolePermissions.TryGetValue(role, out var permissions))
            {
                return permissions.Contains(CpanelPermissions.All) || permissions.Contains(permission);
            }
            return false;
        }

        public static string[] GetPermissionsForRole(string role)
        {
            return RolePermissions.TryGetValue(role, out var permissions) 
                ? permissions 
                : Array.Empty<string>();
        }
    }
}
