using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GrbBelts;

/// <summary>Whether the game runs from the folder that is to be changed. One that runs from another folder, such as the real game beside a copy, is in nobody's way.</summary>
internal static class Running
{
    /// <summary>The games that run now: each one's file with its folder, or only the name when Windows doesn't tell the folder.</summary>
    public static List<string> Games()
    {
        var o = new List<string>();
        foreach (var name in new[] { "GRB", "GRB_vulkan", "GRB_UPP", "GRB_UPP_vulkan" })
            foreach (var p in Process.GetProcessesByName(name)) { o.Add((OperatingSystem.IsWindows() ? FileOf(p.Id) : null) ?? name + ".exe"); p.Dispose(); }
        return o;
    }

    /// <summary>This running game is the one in the folder, also when one of the two is reached by another name (a link, a drive letter). What can't be told counts as yes.</summary>
    public static bool In(string game, string folder)
    {
        if (!Path.IsPathFullyQualified(game)) return true;
        string own = Path.Combine(folder, Path.GetFileName(game));
        if (string.Equals(Path.GetFullPath(own), Path.GetFullPath(game), StringComparison.OrdinalIgnoreCase)) return true;
        try
        {
            if (!File.Exists(own)) return false;
            using var a = File.OpenHandle(own, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var b = File.OpenHandle(game, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Append.Identity(a) is not { } x || Append.Identity(b) is not { } y || x == y;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
    }

    /// <summary>A process's file, asked for with the least rights: a game that guards itself gives no more.</summary>
    static string? FileOf(int process)
    {
        nint h = OpenProcess(0x1000, 0, process); if (h == 0) return null;
        try { var path = new char[32768]; int n = path.Length; return QueryFullProcessImageNameW(h, 0, path, ref n) != 0 && n > 0 ? new string(path, 0, n) : null; }
        finally { CloseHandle(h); }
    }

    [DllImport("kernel32")] static extern nint OpenProcess(uint access, int inherit, int process);
    [DllImport("kernel32")] static extern int CloseHandle(nint h);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern int QueryFullProcessImageNameW(nint process, uint flags, [Out] char[] path, ref int length);
}
