using System.Runtime.InteropServices;

namespace GrbBelts;

public static class Program
{
    /// <summary>The console's width when lines are printed: the player may have made the window wider. Very long lines are hard to read.</summary>
    static int Wide() { try { return Math.Clamp(Console.WindowWidth - 1, 40, 110); } catch (IOException) { return 0; } }

    static void Paint(Tone t)
    {
        try
        {
            Console.ResetColor(); bool light = Console.BackgroundColor is ConsoleColor.White or ConsoleColor.Gray or ConsoleColor.Yellow or ConsoleColor.Cyan;
            if (t != Tone.Plain) Console.ForegroundColor = (t, light) switch { (Tone.Question, false) => ConsoleColor.Cyan, (Tone.Question, true) => ConsoleColor.DarkCyan, (Tone.Warning, false) => ConsoleColor.Yellow, (Tone.Warning, true) => ConsoleColor.DarkYellow, (_, false) => ConsoleColor.Red, _ => ConsoleColor.DarkRed };
        }
        catch (IOException) { }
    }

    public static int Main(string[] args)
    {
        // a typed or pasted path may hold any character
        try { if (!Console.IsInputRedirected) Console.InputEncoding = System.Text.Encoding.Unicode; if (!Console.IsOutputRedirected) Console.OutputEncoding = System.Text.Encoding.Unicode; } catch (IOException) { }
        // the window closed, Ctrl+C, the PC shut down: a file that isn't finished goes first, then the program ends as it would have
        var stops = new[] { PosixSignal.SIGHUP, PosixSignal.SIGINT, PosixSignal.SIGQUIT, PosixSignal.SIGTERM }.Select(s => PosixSignalRegistration.Create(s, _ => HalfDone.Drop())).ToArray();
        var window = new Window(Console.In, Console.Out); bool screen = !Console.IsOutputRedirected; if (screen) window.Width = Wide;
        if (screen && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR"))) window.Colour = Paint;
        int code = new App(window, Running.Games, () => OperatingSystem.IsWindows() ? Stores.Find() : []) { Wait = !Console.IsInputRedirected && args.Length < 2 }.Run(args);
        foreach (var s in stops) s.Dispose();
        return code;
    }
}
