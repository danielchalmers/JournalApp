using Android.Views;

namespace JournalApp.Platforms.Android;

/// <summary>
/// Suspends the window's first draw until the app is ready, which is how Android keeps the system splash on screen in the meantime.
/// </summary>
internal class SplashHold(global::Android.Views.View content, Func<bool> ready) : Java.Lang.Object, ViewTreeObserver.IOnPreDrawListener
{
    public bool OnPreDraw()
    {
        if (!ready())
            return false;

        content.ViewTreeObserver.RemoveOnPreDrawListener(this);
        return true;
    }
}
