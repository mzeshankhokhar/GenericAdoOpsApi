namespace GenericAdoOpsApi.API.Settings;

public sealed class UserValidationSettings
{
    public bool Enabled { get; set; } = true;

    // UserManagement DB table
    public string UsersTable { get; set; } = "Users";
    public string UserIdColumn { get; set; } = "Id";
}
