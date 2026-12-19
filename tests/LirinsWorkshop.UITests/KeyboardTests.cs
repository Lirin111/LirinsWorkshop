using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using Xunit;

namespace LirinsWorkshop.UITests;

/// <summary>
/// Real key presses. These run only on a build machine (GitHub Actions Windows runner) where the environment variable
/// LW_KEYBOARD_TESTS=1 is set; they are skipped everywhere else, so they never touch a user's desktop.
/// </summary>
public class KeyboardTests
{
    public static bool Allowed => Environment.GetEnvironmentVariable("LW_KEYBOARD_TESTS") == "1";

    private static AppSession Start()
    {
        var s = new AppSession(interactive: true);
        s.Main.Focus();
        Thread.Sleep(500);
        return s;
    }

    /// <summary>The control that has focus. When the list has focus, UI Automation reports the focused row; that counts as the list.</summary>
    private static string Focused(AppSession s)
    {
        var e = s.Automation.FocusedElement();
        for (int i = 0; e is not null && i < 4; i++)
        {
            var id = e.AutomationId ?? "";
            if (id.Length > 0 && !id.StartsWith("ListViewItem") && !id.StartsWith("ListViewSubItem")) return id;
            e = e.Parent;
        }
        return "";
    }

    private static void Press(VirtualKeyShort k) { Keyboard.Type(k); Thread.Sleep(250); }

    [Fact(SkipUnless = nameof(Allowed), Skip = "Real keyboard tests run only on the build machine")]
    public void StartsWithFocusOnTheListAndTabGoesThroughEveryControlInOrder()
    {
        using var s = Start();
        AppSession.WaitUntil(() => Focused(s) == "ModList", TimeSpan.FromSeconds(5), "focus on the list at start");
        // Select a mod with an installed game, so the mod buttons are there.
        s.Select("Example Access");
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_L);
        Thread.Sleep(300);
        var order = new List<string>();
        for (int i = 0; i < 20; i++)
        {
            Press(VirtualKeyShort.TAB);
            var f = Focused(s);
            if (f == "ModList") break;
            order.Add(f);
        }
        Assert.Equal(
            ["DetailsBox", "MainButton", "PlayButton", "ManualButton", "ChooseFolderButton", "ModPageButton", "CheckButton", "SettingsButton", "HelpButton", "StatusBox", "ShowCombo", "SearchBox"],
            order);
    }

    [Fact(SkipUnless = nameof(Allowed), Skip = "Real keyboard tests run only on the build machine")]
    public void ShortcutsWork()
    {
        using var s = Start();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_F);
        Thread.Sleep(300);
        Assert.Equal("SearchBox", Focused(s));
        Keyboard.Type("melon");
        AppSession.WaitUntil(() => s.Rows.Length == 1, TimeSpan.FromSeconds(5), "search filter");
        Press(VirtualKeyShort.ESCAPE);
        AppSession.WaitUntil(() => s.Rows.Length == 8, TimeSpan.FromSeconds(5), "search cleared by Escape");

        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_L);
        Thread.Sleep(300);
        Assert.Equal("ModList", Focused(s));

        Press(VirtualKeyShort.F1);
        var help = AppSession.WaitFor(() => s.FindWindow("HelpForm"), TimeSpan.FromSeconds(5));
        Assert.NotNull(help);
        Press(VirtualKeyShort.ESCAPE);
        AppSession.WaitUntil(() => s.FindWindow("HelpForm") is null, TimeSpan.FromSeconds(5), "help closed by Escape");

        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.OEM_COMMA);
        var settings = AppSession.WaitFor(() => s.FindWindow("SettingsForm"), TimeSpan.FromSeconds(5));
        Assert.NotNull(settings);
        Press(VirtualKeyShort.ESCAPE);
        AppSession.WaitUntil(() => s.FindWindow("SettingsForm") is null, TimeSpan.FromSeconds(5), "settings closed");

        // Alt+H is Help.
        Keyboard.TypeSimultaneously(VirtualKeyShort.ALT, VirtualKeyShort.KEY_H);
        Assert.NotNull(AppSession.WaitFor(() => s.FindWindow("HelpForm"), TimeSpan.FromSeconds(5)));
        Press(VirtualKeyShort.ESCAPE);
    }

    [Fact(SkipUnless = nameof(Allowed), Skip = "Real keyboard tests run only on the build machine")]
    public void EnterInstallsDeleteAsksWithNoAsDefault()
    {
        using var s = Start();
        s.Select("Not Found Mod");
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_L);
        Press(VirtualKeyShort.RETURN);
        AppSession.WaitUntil(() => s.Status.Contains("is not installed, so the mod cannot be installed"), TimeSpan.FromSeconds(5), "Enter on a mod without game");

        s.Select("Example Access");
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_L);
        Press(VirtualKeyShort.RETURN);
        var result = AppSession.WaitFor(() => s.FindWindow("ResultForm"), TimeSpan.FromSeconds(30));
        Assert.NotNull(result);
        Press(VirtualKeyShort.ESCAPE);
        AppSession.WaitUntil(() => s.FindWindow("ResultForm") is null, TimeSpan.FromSeconds(5), "result closed");
        AppSession.WaitUntil(() => Focused(s) == "ModList", TimeSpan.FromSeconds(5), "focus back on the list");

        Press(VirtualKeyShort.DELETE);
        var q = AppSession.WaitFor(() => s.FindWindow("QuestionForm"), TimeSpan.FromSeconds(5));
        Assert.NotNull(q);
        Press(VirtualKeyShort.RETURN); // default button is No
        AppSession.WaitUntil(() => s.FindWindow("QuestionForm") is null, TimeSpan.FromSeconds(5), "question closed");
        Assert.True(s.IsShown("UninstallButton"), "No must keep the mod installed");

        // Applications key opens the menu with the actions of the mod.
        Press(VirtualKeyShort.APPS);
        var menu = AppSession.WaitFor(() => s.Automation.GetDesktop().FindFirstDescendant(s.Cf.ByControlType(FlaUI.Core.Definitions.ControlType.Menu)), TimeSpan.FromSeconds(5));
        Assert.NotNull(menu);
        Press(VirtualKeyShort.ESCAPE);
    }
}
