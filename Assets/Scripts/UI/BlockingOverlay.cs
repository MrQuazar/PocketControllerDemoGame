/// Lets any full-screen overlay mark itself "blocking" so PauseMenu doesn't
/// open over it, without knowing about every overlay type individually.
/// Each Show() must be matched by exactly one Hide() from the same overlay.
public static class BlockingOverlay
{
    static int _activeCount;
    public static bool AnyActive => _activeCount > 0;

    public static void Show() => _activeCount++;
    public static void Hide() => _activeCount = _activeCount > 0 ? _activeCount - 1 : 0;
}
