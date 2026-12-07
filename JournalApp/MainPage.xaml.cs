using Microsoft.AspNetCore.Components.WebView;

namespace JournalApp;

public partial class MainPage : ContentPage
{
    public MainPage()
    {
        InitializeComponent();

#if ANDROID
        // The page is edge to edge and the web layer pads itself with the CSS safe-area insets, which Android WebView only reports from version 144.
        // An older WebView would draw the header under the status bar, so there the page keeps the letterbox it had before.
        var webViewVersion = Android.Webkit.WebView.CurrentWebViewPackage?.VersionName;
        if (!int.TryParse(webViewVersion?.Split('.')[0], out var major) || major < 144)
            SafeAreaEdges = new SafeAreaEdges(SafeAreaRegions.Container);
#endif
    }

    // The native WebView paints white before Blazor's first frame, which flashes hard against a dark splash, so let the themed page background show through instead.
    private void OnBlazorWebViewInitialized(object sender, BlazorWebViewInitializedEventArgs e)
    {
#if ANDROID
        e.WebView.SetBackgroundColor(Android.Graphics.Color.Transparent);
#elif WINDOWS
        e.WebView.DefaultBackgroundColor = Microsoft.UI.Colors.Transparent;
#endif
    }
}
