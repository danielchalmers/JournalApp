using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Core.Platform;
using MudBlazor;
using MudBlazor.Utilities;
using Color = Microsoft.Maui.Graphics.Color;

namespace JournalApp;

public sealed partial class PreferenceService : IPreferences, IDisposable
{
    private readonly ILogger<PreferenceService> logger;
    private readonly IPreferences _preferenceStore;
    private readonly Application _application;
    private AppTheme? _theme;
    private MudTheme _mudTheme;
    private uint _mudThemeSeed;

    // Mood colors are HCT values generated with material-color-utilities on a "coral reef" hue sweep: turquoise water (210°, great) through coral (20°, awful).
    // The light ramp stays in bright tones (62-86) so the theme's dark text-primary reads on every cell, and the dark ramp uses deep jewel tones (42-50) so the light text-primary does the same. 🤔 (unset) intentionally has no color.
    // 😐 sits at the middle of the ramp as a true neutral grey so it reads as no signal either way.
    private static readonly Dictionary<string, string> _lightMoodColors = new()
    {
        ["🤩"] = "#2ACADF",
        ["😀"] = "#50DBD0",
        ["🙂"] = "#8BE3C0",
        ["😐"] = "#D9D9D9",
        ["😕"] = "#FFB783",
        ["😢"] = "#FF9474",
        ["😭"] = "#F26B6B",
    };

    private static readonly Dictionary<string, string> _darkMoodColors = new()
    {
        ["🤩"] = "#007E8C",
        ["😀"] = "#00857E",
        ["🙂"] = "#2A8668",
        ["😐"] = "#737373",
        ["😕"] = "#A65911",
        ["😢"] = "#A94C2F",
        ["😭"] = "#A94041",
    };

    public PreferenceService(ILogger<PreferenceService> logger, IPreferences preferenceStore)
    {
        this.logger = logger;
        _preferenceStore = preferenceStore;

        // Not available in unit tests.
        if (Application.Current != null)
        {
            _application = Application.Current;
            _application.RequestedThemeChanged += Application_RequestedThemeChanged;
        }

        ApplyPlatformTheme();
    }

    public AppTheme SelectedAppTheme
    {
        get
        {
            if (_theme == null)
            {
                if (Enum.TryParse<AppTheme>(_preferenceStore.Get("theme", string.Empty), out var parsed))
                    _theme = parsed;
                else
                    _theme = AppTheme.Unspecified;
            }

            return _theme.Value;
        }
        set
        {
            logger.LogInformation($"Changing theme from {_theme} to {value}");
            _preferenceStore.Set("theme", value.ToString());
            _theme = value;
            OnThemeChanged();
        }
    }

    public bool IsDarkMode => SelectedAppTheme switch
    {
        AppTheme.Unspecified => Application.Current?.RequestedTheme != AppTheme.Light,
        AppTheme.Light => false,
        _ => true,
    };

    public bool HideNotes
    {
        get => _preferenceStore.Get("hide_notes", false);
        set => _preferenceStore.Set("hide_notes", value);
    }

    /// <summary>
    /// Whether the device offers a Material You palette to derive the theme from (Android 12+).
    /// </summary>
    public bool SupportsDeviceColors => MaterialTheme.GetDeviceSeed() != null;

    /// <summary>
    /// Seeds the theme from the device's Material You palette instead of the stock Orchid seed.
    /// </summary>
    public bool UseDeviceColors
    {
        get => _preferenceStore.Get("device_colors", true);
        set
        {
            logger.LogInformation($"Changing device colors to {value}");
            _preferenceStore.Set("device_colors", value);
            OnThemeChanged();
        }
    }

    /// <summary>
    /// The active MudTheme, regenerated whenever the effective seed color changes.
    /// </summary>
    public MudTheme GetTheme()
    {
        var seed = UseDeviceColors ? MaterialTheme.GetDeviceSeed() ?? MaterialTheme.DefaultSeed : MaterialTheme.DefaultSeed;

        if (_mudTheme == null || seed != _mudThemeSeed)
        {
            logger.LogInformation($"Generating theme from seed #{seed:X8}");
            _mudTheme = MaterialTheme.FromSeed(seed);
            _mudThemeSeed = seed;
        }

        return _mudTheme;
    }

    /// <summary>
    /// The literal hex of the mode's primary color for consumers that can't use CSS variables, like chart configs.
    /// </summary>
    public string PrimaryColor => (IsDarkMode ? GetTheme().PaletteDark.Primary : GetTheme().PaletteLight.Primary).ToString(MudColorOutputFormats.Hex);

    /// <summary>
    /// Re-reads the device palette, which can change when the wallpaper does, and rethemes if the seed moved.
    /// </summary>
    public void RefreshDeviceColors()
    {
        if (_mudTheme == null || !UseDeviceColors)
            return;

        var seed = MaterialTheme.GetDeviceSeed() ?? MaterialTheme.DefaultSeed;

        if (seed != _mudThemeSeed)
            OnThemeChanged();
    }

    public SafetyPlan SafetyPlan
    {
        get => _preferenceStore.GetJson<SafetyPlan>("safety_plan");
        set
        {
            // Save the safety plan or discard if it's unchanged so it won't show in the main menu.
            if (value == new SafetyPlan())
                _preferenceStore.Set<string>("safety_plan", null);
            else
                _preferenceStore.SetJson("safety_plan", value);
        }
    }

    public DateTimeOffset LastExportDate
    {
        get
        {
            var lastExportString = _preferenceStore.Get<string>("last_export", null);

            if (DateTimeOffset.TryParse(lastExportString, out var parsed))
            {
                return parsed;
            }
            else
            {
                // We haven't tracked this or it's malformed so set it to now.
                LastExportDate = DateTimeOffset.Now;
                return DateTimeOffset.Now;
            }
        }
        set => _preferenceStore.Set("last_export", value.ToString("O"));
    }

    public event EventHandler<bool> ThemeChanged;

    private void Application_RequestedThemeChanged(object sender, AppThemeChangedEventArgs e) => HandleOsThemeChanged();

    /// <summary>
    /// Repaints for an OS theme change without touching the theme the user picked, which stays whatever they chose including System.
    /// </summary>
    internal void HandleOsThemeChanged() => OnThemeChanged();

    private void OnThemeChanged()
    {
        ApplyPlatformTheme();
        ThemeChanged?.Invoke(this, IsDarkMode);
    }

    /// <summary>
    /// The page background of the active palette and mode, for the native surfaces that sit behind the web layer.
    /// </summary>
    public Color PageBackground
    {
        get
        {
            var background = IsDarkMode ? GetTheme().PaletteDark.Background : GetTheme().PaletteLight.Background;
            return Color.FromRgb(background.R, background.G, background.B);
        }
    }

    /// <summary>
    /// Pushes the active theme out to the native chrome that the web layer can't reach.
    /// </summary>
    public void ApplyPlatformTheme()
    {
        if (_application == null)
            return;

        logger.LogDebug("Applying platform theme");

        // The window's appearance drives the native resources the WebView sits inside, so it follows the in-app choice rather than only the OS.
        if (_application.UserAppTheme != SelectedAppTheme)
            _application.UserAppTheme = SelectedAppTheme;

        var background = PageBackground;

        // The first frames, before the web layer has painted, show this page background through the transparent WebView.
        if (_application.Windows.Count > 0 && _application.Windows[0].Page is ContentPage page)
            page.BackgroundColor = background;

        if (OperatingSystem.IsAndroid())
        {
            // On Android 15 and up the window is edge to edge and the web layer draws behind the transparent bars, so a color here would paint an opaque strip over the app's own header.
            // Below that the status bar still has its own color, and setting it is also what keeps the system letterboxing the page there.
            if (!OperatingSystem.IsAndroidVersionAtLeast(35))
                StatusBar.SetColor(background);

            StatusBar.SetStyle(IsDarkMode ? StatusBarStyle.LightContent : StatusBarStyle.DarkContent);

#if ANDROID
            // The 3-button bar is transparent over the app, so its buttons have to follow the in-app theme the same way the status bar icons do.
            if (_application.Windows.Count > 0 && _application.Windows[0].Page is ContentPage navigationPage)
                CommunityToolkit.Maui.PlatformConfiguration.AndroidSpecific.NavigationBar.SetStyle(navigationPage, IsDarkMode ? NavigationBarStyle.LightContent : NavigationBarStyle.DarkContent);
#endif
        }
    }

    public string GetMoodColor(string emoji)
    {
        var moodColors = IsDarkMode ? _darkMoodColors : _lightMoodColors;

        if (string.IsNullOrEmpty(emoji) || !moodColors.TryGetValue(emoji, out var color))
            return "transparent";
        else
            return color;
    }

    /// <summary>
    /// Overwrites the given preferences and leaves everything else as it was.
    /// </summary>
    public void Set(IReadOnlyDictionary<string, string> preferences)
    {
        foreach (var (key, value) in preferences)
        {
            // These aren't stored as plain strings, so writing the backup text straight into the store would break the next typed read.
            switch (key)
            {
                case "theme":
                    if (Enum.TryParse<AppTheme>(value, out var theme) && Enum.IsDefined(theme))
                        SelectedAppTheme = theme;
                    break;
                case "device_colors":
                    if (bool.TryParse(value, out var deviceColors))
                        UseDeviceColors = deviceColors;
                    break;
                case "hide_notes":
                    if (bool.TryParse(value, out var hideNotes))
                        HideNotes = hideNotes;
                    break;
                default:
                    Set(key, value);
                    break;
            }

            logger.LogInformation($"Preference restored: {key}");
        }
    }

    /// <summary>
    /// The preferences that go into a backup, as text. Anything the user never set is skipped.
    /// </summary>
    public IEnumerable<KeyValuePair<string, string>> GetBackupValues()
    {
        foreach (var key in (string[])["safety_plan", "tip_click_mood_grid_day", "tip_add_new_category"])
        {
            var value = Get(key, string.Empty);

            if (!string.IsNullOrEmpty(value))
                yield return new(key, value);
        }

        if (ContainsKey("theme"))
            yield return new("theme", SelectedAppTheme.ToString());

        if (ContainsKey("device_colors"))
            yield return new("device_colors", UseDeviceColors.ToString());

        if (ContainsKey("hide_notes"))
            yield return new("hide_notes", HideNotes.ToString());
    }

    public void Dispose()
    {
        if (_application != null)
            _application.RequestedThemeChanged -= Application_RequestedThemeChanged;
    }

    public bool ContainsKey(string key, string sharedName = null) => _preferenceStore.ContainsKey(key, sharedName);
    public void Remove(string key, string sharedName = null) => _preferenceStore.Remove(key, sharedName);
    public void Clear(string sharedName = null) => _preferenceStore.Clear(sharedName);
    public void Set<T>(string key, T value, string sharedName = null) => _preferenceStore.Set(key, value, sharedName);
    public T Get<T>(string key, T defaultValue, string sharedName = null) => _preferenceStore.Get(key, defaultValue, sharedName);
}
