namespace JournalApp;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    public static Window Window { get; private set; }

    /// <summary>
    /// Completes once the first page has rendered, which is when the native splash can let go.
    /// </summary>
    public static TaskCompletionSource FirstRender { get; } = new();

    public static (DateTimeOffset LeftAt, DateOnly LastDate)? IndexDateState { get; set; }

    public int LaunchCount
    {
        get => Preferences.Get("launches", 0);
        set => Preferences.Set("launches", value);
    }

    protected override Window CreateWindow(IActivationState activationState)
    {
        // The page shows through the transparent WebView until the app paints, so it starts in the palette the app is about to use instead of the stock one.
        var preferences = IPlatformApplication.Current.Services.GetRequiredService<PreferenceService>();
        var window = new Window(new MainPage { BackgroundColor = preferences.PageBackground });
        Window = window;

        LaunchCount++;

        return window;
    }
}
