/// <summary>
/// Static container for all Remote Config values.
/// Populated once by RemoteConfigManager on startup.
/// </summary>
public static class GameConfig
{
    // Build numbers for version comparison
    public static int    LatestBuild       = 1;
    public static int    MinimumBuild      = 1;
    public static string LatestVersion     = "1.0.0";

    // Optional update strings
    public static string UpdateTitle       = "New Update Available";
    public static string UpdateMessage     = "A newer version of the game is available with improvements and bug fixes.";

    // Force update strings
    public static string ForceTitle        = "Update Required";
    public static string ForceMessage      = "Please update to continue playing.";

    // Maintenance strings
    public static bool   MaintenanceMode    = false;
    public static string MaintenanceTitle   = "Maintenance";
    public static string MaintenanceMessage = "Servers are under maintenance. Please try again later.";
}
