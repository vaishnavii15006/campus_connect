namespace CampusConnect.Shared;

/// <summary>
/// Centralized feature flag names managed via Azure App Configuration and Feature Management.
/// </summary>
public static class FeatureFlags
{
    public const string OnlineFeePayment = "OnlineFeePayment";
}

/// <summary>
/// Application role names shared across MVC session auth and microservices JWT auth.
/// </summary>
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Faculty = "Faculty";
    public const string Student = "Student";
}
