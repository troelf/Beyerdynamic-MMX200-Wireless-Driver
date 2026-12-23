namespace Mmx200Companion.Core.Shell;

/// <summary>
/// How often to try to create the icon in the notification area. Windows refuses it while the
/// taskbar is not ready yet, as it can be right after the user has signed in.
/// </summary>
public sealed class IconRetry
{
    /// <summary>The time between two attempts.</summary>
    public static readonly TimeSpan Delay = TimeSpan.FromSeconds(2);

    // The first one at once, the others during the minute after it.
    private const int MaxAttempts = 31;

    /// <summary>The failed attempts since the start or the last success.</summary>
    public int Failures { get; private set; }

    /// <summary>
    /// To be called after a failed attempt. Returns how long to wait for the next one; null to give up.
    /// </summary>
    public TimeSpan? OnFailed() => ++Failures < MaxAttempts ? Delay : null;

    /// <summary>To be called after a successful attempt.</summary>
    public void OnSucceeded() => Failures = 0;
}
