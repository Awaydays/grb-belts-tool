using System.Buffers.Binary;
using System.Numerics;

namespace GrbBelts.Formats;

/// <summary>What this program refuses to do, in words for the player. Nothing was changed when it is thrown, unless its words say so.</summary>
/// <param name="message">for the player: what is wrong and what to do about it</param>
/// <param name="why">the exact reason, for details.txt</param>
/// <param name="after">the sentence behind the message that nothing was changed or written, where that is so</param>
public sealed class RefusalException(string code, string message, string? why = null, string? after = null, Exception? inner = null) : Exception(after is null ? message : $"{message} {after}", inner)
{
    public string Code { get; } = code;
    public string? Why { get; } = why;
    /// <summary>The message without <see cref="After"/>: the game's files may be changed by the time it is shown.</summary>
    public string Problem { get; } = message;
    public string? After { get; } = after;
    /// <summary>What went wrong, for details.txt: with the names that the window leaves out.</summary>
    public static string Cause(Exception ex) => (ex as RefusalException)?.Why ?? ex.Message;
}

/// <summary>What the player is told besides: a sentence for the window, or one that only details.txt gets, because it changes nothing for the player.</summary>
public static class Note
{
    const char Sign = '\u0001';
    public static string Quiet(string what) => Sign + what;
    public static bool IsQuiet(string note) => note.StartsWith(Sign);
    public static string Text(string note) => note.TrimStart(Sign);
}

/// <summary>XXH64 with seed 0, and the stored form a name row keeps at +0x04.</summary>
public static class Xxh64
{
    const ulong K1 = 0x9E3779B185EBCA87UL, K2 = 0xC2B2AE3D27D4EB4FUL, K3 = 0x165667B19E3779F9UL, K4 = 0x85EBCA77C2B2AE63UL, K5 = 0x27D4EB2F165667C5UL;

    static ulong Mix(ulong acc, ulong lane) => BitOperations.RotateLeft(acc + lane * K2, 31) * K1;
    static ulong Lane(ReadOnlySpan<byte> d, int at) => BinaryPrimitives.ReadUInt64LittleEndian(d[at..]);

    public static ulong Hash(ReadOnlySpan<byte> d)
    {
        int n = d.Length, at = 0;
        ulong h;
        if (n >= 32)
        {
            ulong a1 = unchecked(K1 + K2), a2 = K2, a3 = 0, a4 = unchecked(0 - K1);
            for (; n - at >= 32; at += 32)
            {
                a1 = Mix(a1, Lane(d, at));
                a2 = Mix(a2, Lane(d, at + 8));
                a3 = Mix(a3, Lane(d, at + 16));
                a4 = Mix(a4, Lane(d, at + 24));
            }
            h = BitOperations.RotateLeft(a1, 1) + BitOperations.RotateLeft(a2, 7) + BitOperations.RotateLeft(a3, 12) + BitOperations.RotateLeft(a4, 18);
            foreach (ulong a in (ReadOnlySpan<ulong>)[a1, a2, a3, a4]) h = (h ^ Mix(0, a)) * K1 + K4;
        }
        else h = K5;
        h += (ulong)n;
        for (; n - at >= 8; at += 8) h = BitOperations.RotateLeft(h ^ Mix(0, Lane(d, at)), 27) * K1 + K4;
        if (n - at >= 4) { h = BitOperations.RotateLeft(h ^ BinaryPrimitives.ReadUInt32LittleEndian(d[at..]) * K1, 23) * K2 + K3; at += 4; }
        for (; at < n; at++) h = BitOperations.RotateLeft(h ^ d[at] * K5, 11) * K1;
        h ^= h >> 33; h *= K2;
        h ^= h >> 29; h *= K3;
        return h ^ (h >> 32);
    }

    /// <summary>The stored form: the canonical value's eight bytes in reverse order.</summary>
    public static ulong StoredForm(ulong canonical) => BinaryPrimitives.ReverseEndianness(canonical);
}

/// <summary>lzo_adler32 with s1 seeded 0: the check value before each chunk.</summary>
public static class LzoAdler32
{
    public static uint Compute(ReadOnlySpan<byte> d)
    {
        uint s1 = 0, s2 = 0;
        foreach (byte b in d) { s1 = (s1 + b) % 65521; s2 = (s2 + s1) % 65521; }
        return s1 | (s2 << 16);
    }
}

/// <summary>CRC-32 (IEEE 802.3) of ASCII text: the game's hash of a tag's name.</summary>
public static class Crc32
{
    public static uint Of(string ascii)
    {
        uint c = 0xFFFFFFFF;
        foreach (char x in ascii)
        {
            c ^= (byte)x;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        }
        return ~c;
    }
}

internal static class Bin
{
    public static uint U32(byte[] x, int o) => (uint)o <= x.Length - 4L ? BinaryPrimitives.ReadUInt32LittleEndian(x.AsSpan(o)) : throw Beyond(x, o, 4);
    public static ulong U64(byte[] x, int o) => (uint)o <= x.Length - 8L ? BinaryPrimitives.ReadUInt64LittleEndian(x.AsSpan(o)) : throw Beyond(x, o, 8);
    /// <summary>As a span throws it, with the place.</summary>
    static ArgumentOutOfRangeException Beyond(byte[] x, int o, int n) => new(null, $"it ends too early for {n} bytes at {o} of {x.Length}");
    public static void W32(byte[] x, int o, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(x.AsSpan(o), v);
    public static void W64(byte[] x, int o, ulong v) => BinaryPrimitives.WriteUInt64LittleEndian(x.AsSpan(o), v);
}
