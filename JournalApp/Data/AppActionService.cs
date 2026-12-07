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
    /// Raises the on-screen keyboard for whatever the page has focused.
    /// The WebView only does that by itself when the focus follows a touch, and a shortcut that opens straight into a text field isn't one.
    /// </summary>
    public void ShowKeyboard()
    {
#if ANDROID
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (Platform.CurrentActivity?.Window is not { } window || FindWebView(window.DecorView) is not { } webView)
                return;

            // Coming in from the launcher the WebView doesn't hold native focus, and without it the keyboard opens with no field to type into.
            webView.RequestFocus();
            AndroidX.Core.View.WindowCompat.GetInsetsController(window, webView).Show(AndroidX.Core.View.WindowInsetsCompat.Type.Ime());
        });
#endif
    }

#if ANDROID
    static Android.Webkit.WebView FindWebView(Android.Views.View view)
    {
        if (view is Android.Webkit.WebView webView)
            return webView;

        if (view is Android.Views.ViewGroup group)
        {
            for (var i = 0; i < group.ChildCount; i++)
            {
                if (FindWebView(group.GetChildAt(i)) is { } found)
                    return found;
            }
        }

        return null;
    }
#endif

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
