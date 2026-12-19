using System.Text;
using LirinsWorkshop.Core.Util;

namespace LirinsWorkshop.Speech;

/// <summary>
/// The one place that speaks. Uses Tolk when it finds a running screen reader, otherwise a UI Automation
/// notification (which Narrator and other UIA screen readers read). Never both for one message, never SAPI.
/// Only background results and progress are spoken; focus, list items, buttons and dialog text are left to the
/// screen reader. In test mode nothing is spoken: every message is appended to a text file instead.
/// </summary>
public sealed class Announcer : IDisposable
{
    private readonly string? _testFile;
    private bool _tolkLoaded;
    private Control? _notificationSource;
    public bool Enabled { get; set; } = true;

    private Announcer(string? testFile) => _testFile = testFile;

    public static Announcer ForTests(string file) => new(file);

    public static Announcer Create()
    {
        var a = new Announcer(null);
        try
        {
            Tolk.Tolk_TrySAPI(false);
            Tolk.Tolk_PreferSAPI(false);
            Tolk.Tolk_Load();
            a._tolkLoaded = true;
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            Log.Warn("Tolk could not be loaded; UI Automation notifications are used: " + e.Message);
        }
        return a;
    }

    /// <summary>The control that raises UI Automation notifications (the main window's status line).</summary>
    public void SetNotificationSource(Control c) => _notificationSource = c;

    /// <summary>Speaks a message. Errors interrupt current speech; everything else is queued.</summary>
    public void Say(string text, bool isError = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (_testFile is not null)
        {
            lock (this) File.AppendAllText(_testFile, (isError ? "ERROR: " : "") + text + Environment.NewLine, Encoding.UTF8);
            return;
        }
        if (!Enabled) return;
        try
        {
            if (_tolkLoaded && Tolk.DetectScreenReader() is not null)
            {
                Tolk.Tolk_Output(text, isError);
                return;
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            _tolkLoaded = false;
        }
        RaiseUiaNotification(text, isError);
    }

    private void RaiseUiaNotification(string text, bool important)
    {
        var c = _notificationSource;
        if (c is null || c.IsDisposed || !c.IsHandleCreated) return;
        void Raise() => c.AccessibilityObject.RaiseAutomationNotification(
            System.Windows.Forms.Automation.AutomationNotificationKind.Other,
            important ? System.Windows.Forms.Automation.AutomationNotificationProcessing.ImportantAll
                      : System.Windows.Forms.Automation.AutomationNotificationProcessing.All,
            text);
        if (c.InvokeRequired) c.BeginInvoke(Raise); else Raise();
    }

    public string? ScreenReaderName
    {
        get
        {
            try { return _tolkLoaded ? Tolk.DetectScreenReader() : null; }
            catch (Exception) { return null; }
        }
    }

    public void Dispose()
    {
        if (_tolkLoaded)
        {
            try { Tolk.Tolk_Unload(); } catch (Exception) { }
            _tolkLoaded = false;
        }
    }
}
