using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace GrbBelts.Formats;

/// <summary>Decompression through the game's own oo2core_7_win64.dll. Nothing is compressed with it.</summary>
public sealed unsafe class OodleDecompressor : IDisposable
{
    public const string DllName = "oo2core_7_win64.dll";
    /// <summary>The one DLL this program loads: the game's since its 2026-09-29 update. Any other is refused, never loaded.</summary>
    public const string PinnedSha256 = "abc990aa59898fc6fa154239347250fe698f5b7a7857dd968796e4545db7bdef";
    const int ExtraBuffer = 64 * 1024;

    IntPtr _lib;
    readonly delegate* unmanaged<byte*, long, byte*, long, int, int, int, void*, long, void*, void*, void*, long, int, long> _decompress;

    OodleDecompressor(string path)
    {
        _lib = NativeLibrary.Load(path);
        _decompress = (delegate* unmanaged<byte*, long, byte*, long, int, int, int, void*, long, void*, void*, void*, long, int, long>)NativeLibrary.GetExport(_lib, "OodleLZ_Decompress");
    }

    /// <summary>Hashed, then loaded only if it is the pinned one; the file stays open (no writer allowed) until it is mapped, so it can't change in between.</summary>
    public static OodleDecompressor Load(string gameFolder)
    {
        string dll = Path.Combine(gameFolder, DllName);
        if (!File.Exists(dll)) throw new RefusalException("OODLE", TextTable.StopNoDll(DllName));
        using var held = new FileStream(dll, FileMode.Open, FileAccess.Read, FileShare.Read);
        string sha = Convert.ToHexStringLower(SHA256.HashData(held));
        if (sha != PinnedSha256)
            throw new RefusalException("OODLE", TextTable.StopVersion, $"{DllName}: {held.Length} bytes, SHA-256 {sha}; it needs the one from the game's update of 29 September 2026", TextTable.StopNothing);
        try { return new OodleDecompressor(dll); }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        { throw new RefusalException("OODLE", TextTable.StopBadDll, $"{DllName}: {ex.Message}"); }
    }

    public void Decompress(ReadOnlySpan<byte> comp, Span<byte> raw)
    {
        var buf = System.Buffers.ArrayPool<byte>.Shared.Rent(raw.Length + ExtraBuffer);
        try
        {
            long got;
            fixed (byte* c = comp)
            fixed (byte* r = buf)
                got = _decompress(c, comp.Length, r, raw.Length, 1, 0, 0, null, 0, null, null, null, 0, 3);
            if (got != raw.Length) throw new InvalidDataException($"OodleLZ_Decompress returned {got}, expected {raw.Length}");
            buf.AsSpan(0, raw.Length).CopyTo(raw);
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(buf); }
    }

    /// <summary>Freed once, however often this is called: a second Free would take the DLL from another holder of it.</summary>
    public void Dispose() { if (Interlocked.Exchange(ref _lib, 0) is not 0 and var l) NativeLibrary.Free(l); }
}
