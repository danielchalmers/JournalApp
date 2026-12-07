using Android.App;
using Android.Content.PM;
using Android.OS;
using JournalApp.Platforms.Android;

namespace JournalApp;

[IntentFilter([Platform.Intent.ActionAppAction], Categories = [global::Android.Content.Intent.CategoryDefault])]
[Activity(Theme = "@style/Maui.SplashTheme", LaunchMode = LaunchMode.SingleInstance, MainLauncher = true, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    KeyEventService _keyEventService;
    OnBackPressedCallbackProxy _backCallback;

    protected override void OnCreate(Bundle savedInstanceState)
    {
        // The WebView's selection handles, magnifier and caret are native chrome tinted from the activity theme, and the theme is read once when the view is created.
        // The theme's own accent is the stock Orchid, so it only needs an overlay while the palette is actually coming from the wallpaper instead.
        if (Preferences.Default.Get("device_colors", true) && OperatingSystem.IsAndroidVersionAtLeast(31))
            Theme.ApplyStyle(Resource.Style.JournalApp_DeviceAccent, force: true);

        base.OnCreate(savedInstanceState);

        // Keeps the system splash up until the first page has drawn, so a cold start is one screen instead of the splash followed by a loading screen.
        // After three seconds it lets go regardless, and the web loading screen covers whatever is still taking that long.
        var splashHoldTimer = Stopwatch.StartNew();
        var content = FindViewById(global::Android.Resource.Id.Content);
        content.ViewTreeObserver.AddOnPreDrawListener(new SplashHold(content, () => App.FirstRender.Task.IsCompleted || splashHoldTimer.ElapsedMilliseconds > 3000));

        // The web layer dodges the keyboard itself by watching the visual viewport, so keep the window static and let CSS animate the dodge.
        // Pre-11 WebViews don't track the ime in the visual viewport, so fall back to the legacy resize there.
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
            Window.SetSoftInputMode(global::Android.Views.SoftInput.AdjustNothing);
        else
            Window.SetSoftInputMode(global::Android.Views.SoftInput.AdjustResize);

        // Without this the 3-button bar gets a system scrim whose tone is fixed when the window is created, so it goes stale when the theme changes while the app is open.
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
            Window.NavigationBarContrastEnforced = false;

        _keyEventService = IPlatformApplication.Current.Services.GetService<KeyEventService>();

        _backCallback = new OnBackPressedCallbackProxy(() =>
        {
            // Go back to the last app if no dialogs or pages were handled.
            if (!_keyEventService.OnBackButtonPressed())
                MoveTaskToBack(false);
        });

        OnBackPressedDispatcher.AddCallback(this, _backCallback);

        _keyEventService.DepthChanged += UpdateBackCallback;
        UpdateBackCallback();
    }

    // MAUI forwards a shortcut tapped while the app is running by itself, but one that launches the app is only read from the activity here.
    protected override void OnResume()
    {
        base.OnResume();
        Platform.OnResume(this);
    }

    protected override void OnDestroy()
    {
        _keyEventService.DepthChanged -= UpdateBackCallback;

        base.OnDestroy();
    }

    // With nothing of ours to close, the callback steps aside so the system handles back itself and can play its back-to-home preview.
    // Before Android 12 the system would finish the activity instead of keeping it in the background, so the callback stays on there.
    void UpdateBackCallback()
    {
        // Posted rather than set inline, so the change never lands in the middle of a back press that is still being dispatched.
        Window?.DecorView?.Post(() => _backCallback.Enabled = !OperatingSystem.IsAndroidVersionAtLeast(31) || _keyEventService.CurrentDepth > 0);
    }
}