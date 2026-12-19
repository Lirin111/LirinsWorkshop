using Xunit;

namespace LirinsWorkshop.UITests;

public class DebugTreeTests
{
    [Fact(Explicit = true)]
    public void DumpTreeAfterInstall()
    {
        using var s = new AppSession();
        s.Select("Example Access");
        s.Invoke("MainButton");
        for (int i = 0; i < 12; i++)
        {
            Thread.Sleep(1000);
            var lines = new List<string>();
            foreach (var top in s.Automation.GetDesktop().FindAllChildren(s.Cf.ByProcessId(s.Process.Id)))
            {
                lines.Add($"TOP {top.ControlType} {top.AutomationId} rect={top.BoundingRectangle} offscreen={top.Properties.IsOffscreen.ValueOrDefault}");
                foreach (var c in top.FindAllChildren()) lines.Add($"   {c.ControlType} '{c.AutomationId}' '{c.Name}'");
            }
            File.AppendAllLines(Path.Combine(Path.GetTempPath(), "lw-tree.txt"), lines.Prepend($"--- {i}"));
        }
    }
}
