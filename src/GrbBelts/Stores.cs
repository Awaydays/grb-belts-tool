using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GrbBelts;

/// <summary>Where the stores record the game's folder, read only: Ubisoft Connect in the registry, Steam in its list of library folders.</summary>
internal static class Stores
{
    [SupportedOSPlatform("windows")]
    public static List<string> Find()
    {
        var o = new List<string>();
        try
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                using var hk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                foreach (var path in new[] { @"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs", @"SOFTWARE\Ubisoft\Launcher\Installs" })
                {
                    using var k = hk.OpenSubKey(path);
                    foreach (var sub in k?.GetSubKeyNames() ?? [])
                    {
                        using var g = k!.OpenSubKey(sub);
                        if (g?.GetValue("InstallDir") is string { Length: > 0 } d) o.Add(d.Replace('/', '\\'));
                    }
                }
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (k?.GetValue("SteamPath") is string { Length: > 0 } sp)
            {
                string root = sp.Replace('/', '\\'), vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
                var libs = new List<string> { root };
                if (File.Exists(vdf) && new FileInfo(vdf).Length < 1 << 20)
                    libs.AddRange(Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Select(m => Regex.Unescape(m.Groups[1].Value)));
                foreach (var lib in libs) o.Add(Path.Combine(lib, "steamapps", "common", "Ghost Recon Breakpoint"));
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException or ArgumentException) { }
        return o;
    }
}
