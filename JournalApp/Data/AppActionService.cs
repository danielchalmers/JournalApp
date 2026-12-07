namespace JournalApp;

/// <summary>
/// Carries a launcher shortcut from the platform to the web layer, which may not be running yet when the shortcut is tapped.
/// </summary>
public sealed class AppActionService(ILogger<AppActionService> logger)
{
    public const string NewNote = "new_note";
    public const string Trends = "trends";
    public const string Calendar = "calendar";

    /// <summary>
    /// The shortcut that is waiting to be handled, or null.
    /// </summary>
    public string Pending { get; private set; }

    /// <summary>
    /// Raised when a shortcut arrives, for whoever is already on screen to act on.
    /// </summary>
    public event Action Requested;

    public void Request(string id)
    {
        logger.LogInformation("App action {Id} requested", id);
        Pending = id;
        Requested?.Invoke();
    }

    /// <summary>
    /// Claims the waiting shortcut so nothing else handles it too.
    /// </summary>
    public string Take()
    {
        var id = Pending;
        Pending = null;
        return id;
    }
}
