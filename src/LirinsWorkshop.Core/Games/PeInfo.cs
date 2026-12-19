namespace LirinsWorkshop.Core.Games;

public static class PeInfo
{
    /// <summary>Returns "x86", "x64", "arm64" or null by reading the machine field of a PE file header.</summary>
    public static string? GetArchitecture(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var br = new BinaryReader(fs);
            if (fs.Length < 64 || br.ReadUInt16() != 0x5A4D) return null;
            fs.Position = 0x3C;
            int peOffset = br.ReadInt32();
            if (peOffset <= 0 || peOffset > fs.Length - 6) return null;
            fs.Position = peOffset;
            if (br.ReadUInt32() != 0x00004550) return null;
            return br.ReadUInt16() switch
            {
                0x014C => "x86",
                0x8664 => "x64",
                0xAA64 => "arm64",
                _ => null,
            };
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    /// <summary>Reads FileVersion (falls back to ProductVersion) from a Windows version resource.</summary>
    public static string? GetFileVersion(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
            var v = info.ProductVersion;
            if (string.IsNullOrWhiteSpace(v)) v = info.FileVersion;
            return string.IsNullOrWhiteSpace(v) ? null : v.Split('+')[0].Trim();
        }
        catch (IOException) { return null; }
    }
}
