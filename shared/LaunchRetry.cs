using System;

// One launch per host window or explicit reactivation, shared by both watchers.
internal sealed class LaunchRetry
{
    private static readonly int[] DelaysMs = { 2000, 4000, 8000 };
    private int failures;
    private long nextAttemptAt;
    private bool launched;
    private IntPtr lastHost;
    private bool away;

    internal void RequestLaunch()
    {
        launched = false;
        away = false;
        failures = 0;
        nextAttemptAt = 0;
    }

    internal bool ShouldAttempt(IntPtr host, bool foreground, bool petRunning, long now)
    {
        // A fast restart can replace the window between two scans without a zero handle.
        if (host != lastHost)
        {
            lastHost = host;
            RequestLaunch();
        }
        if (host == IntPtr.Zero) return false;
        if (petRunning)
        {
            launched = true;
            away = false;
            return false;
        }
        // Only a trip away and back while the pet is absent should undo a manual exit.
        if (launched && !foreground) away = true;
        if (away && foreground) RequestLaunch();
        return !launched && failures <= DelaysMs.Length && now >= nextAttemptAt;
    }

    internal void RecordAttempt(bool started, long now)
    {
        if (started) { launched = true; away = false; return; }
        if (failures < DelaysMs.Length) nextAttemptAt = now + DelaysMs[failures];
        failures++;
    }

    internal static bool SelfTest()
    {
        var r = new LaunchRetry();
        var a = new IntPtr(1);
        var b = new IntPtr(2);
        if (r.ShouldAttempt(IntPtr.Zero, false, false, 0) || !r.ShouldAttempt(a, true, false, 0)) return false;
        r.RecordAttempt(false, 0);
        if (r.ShouldAttempt(a, true, false, 1999) || !r.ShouldAttempt(a, true, false, 2000)) return false;
        r.RecordAttempt(true, 2000);
        if (r.ShouldAttempt(a, true, true, 3000) || r.ShouldAttempt(a, true, false, 5000)) return false;
        if (r.ShouldAttempt(a, false, false, 7000) || !r.ShouldAttempt(a, true, false, 8000)) return false;
        r.RecordAttempt(true, 8000);
        if (!r.ShouldAttempt(b, true, false, 9000)) return false;
        r.RecordAttempt(true, 9000);
        r.RequestLaunch();
        if (!r.ShouldAttempt(b, true, false, 10000)) return false;
        r.RequestLaunch();
        if (r.ShouldAttempt(b, true, true, 11000)) return false;
        if (r.ShouldAttempt(IntPtr.Zero, false, false, 12000)) return false;
        return r.ShouldAttempt(b, true, false, 13000);
    }
}
