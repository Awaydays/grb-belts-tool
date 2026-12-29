namespace GrbBelts.Formats;

/// <summary>LZO1X streams: a reader and a writer, written from a description of the format, not from its reference code.</summary>
public static class Lzo1x
{
    // ---------------------------------------------------------------- reading

    /// <summary>What the previous instruction left behind: it decides what a lead byte 0-15 means.</summary>
    enum After { Start, Plain, ShortTail, LongTail }

    /// <summary>One stream to exactly <paramref name="outLen"/> bytes. A malformed stream throws <see cref="InvalidDataException"/> whose message
    /// names its class (input-overrun, output-overrun, lookbehind, bad-end, input-left, output-short).</summary>
    public static byte[] Decompress(ReadOnlySpan<byte> src, int outLen)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(outLen);
        var r = new Unpacker(src, new byte[outLen]);
        r.Run();
        return r.Out;
    }

    static InvalidDataException Bad(string cls, string what) => new($"LZO1X stream: {cls}: {what}");

    ref struct Unpacker(ReadOnlySpan<byte> src, byte[] dst)
    {
        readonly ReadOnlySpan<byte> s = src;
        public readonly byte[] Out = dst;
        int at;      // the next stream byte
        int made;    // P: output bytes produced so far

        int Room => Out.Length - made;

        byte Next(string what)
        {
            if (at >= s.Length) throw Bad("input-overrun", $"{what} needed at stream byte {at} of {s.Length}");
            return s[at++];
        }

        /// <summary>A length extension: zero bytes worth 255 each, closed by a non-zero byte that is added to the base.</summary>
        long Extended(int start)
        {
            long zeros = 0;
            while (true)
            {
                byte b = Next("a length extension byte");
                if (b != 0) return start + 255 * zeros + b;
                zeros++;
                if (start + 255 * zeros > Room) throw Bad("output-overrun", $"a length extension already counts {start + 255 * zeros} bytes with {Room} left at output {made}");
            }
        }

        void Literals(long n, string what)
        {
            if (n > Room) throw Bad("output-overrun", $"{what} of {n} byte(s) with {Room} left at output {made}");
            if (n > s.Length - at) throw Bad("input-overrun", $"{what} of {n} byte(s) with {s.Length - at} stream byte(s) left");
            s.Slice(at, (int)n).CopyTo(Out.AsSpan(made));
            at += (int)n; made += (int)n;
        }

        void Copy(long length, int distance)
        {
            if (distance > made) throw Bad("lookbehind", $"a copy {distance} back with {made} byte(s) produced");
            if (length > Room) throw Bad("output-overrun", $"a copy of {length} byte(s) with {Room} left at output {made}");
            for (int k = 0; k < length; k++, made++) Out[made] = Out[made - distance];   // one byte at a time, so an overlapping copy repeats its bytes
        }

        /// <summary>T literals after a copy; the context that follows.</summary>
        After Tail(int t)
        {
            Literals(t, "trailing literals");
            return t == 0 ? After.Plain : After.ShortTail;
        }

        public void Run()
        {
            var ctx = After.Start;
            while (true)
            {
                int lead = Next("a lead byte");
                if (ctx == After.Start && lead >= 18)   // a first literal run
                {
                    int n = lead - 17;
                    Literals(n, "a first literal run");
                    ctx = n <= 3 ? After.ShortTail : After.LongTail;
                }
                else if (lead < 16)
                {
                    if (ctx is After.Start or After.Plain)   // a literal run
                    {
                        long n = lead == 0 ? Extended(18) : lead + 3;
                        Literals(n, "a literal run");
                        ctx = After.LongTail;
                    }
                    else   // the 2-byte near copy (short-tail), the 3-byte copy (long-tail)
                    {
                        int b = Next("a distance byte");
                        bool near = ctx == After.ShortTail;
                        Copy(near ? 2 : 3, (near ? 1 : 2049) + (lead >> 2) + 4 * b);
                        ctx = Tail(lead & 3);
                    }
                }
                else if (lead >= 64)   // the short copy
                {
                    int b = Next("a distance byte");
                    Copy((lead >> 5) + 1, 1 + ((lead >> 2) & 7) + 8 * b);
                    ctx = Tail(lead & 3);
                }
                else if (lead >= 32)   // the middle copy
                {
                    int field = lead & 31;
                    long n = field == 0 ? Extended(33) : field + 2;
                    int v = Next("a distance byte"); v |= Next("a distance byte") << 8;
                    Copy(n, (v >> 2) + 1);
                    ctx = Tail(v & 3);
                }
                else   // the far copy, or the end marker
                {
                    int high = (lead >> 3) & 1, field = lead & 7;
                    long n = field == 0 ? Extended(9) : field + 2;
                    int v = Next("a distance byte"); v |= Next("a distance byte") << 8;
                    int d = v >> 2;
                    if (high == 0 && d == 0)
                    {
                        if (lead != 0x11 || v != 0) throw Bad("bad-end", $"an end marker that is not exactly 11 00 00 (lead {lead}, value {v}) at stream byte {at - 3}");
                        if (at != s.Length) throw Bad("input-left", $"{s.Length - at} byte(s) after the end marker");
                        if (made != Out.Length) throw Bad("output-short", $"the end marker after {made} of {Out.Length} byte(s)");
                        return;
                    }
                    Copy(n, 16384 + 16384 * high + d);
                    ctx = Tail(v & 3);
                }
            }
        }
    }

    // ---------------------------------------------------------------- writing

    const int Slots = 16384, MaxBack = 16384, ShortMaxBack = 2048;

    /// <summary>The stream for <paramref name="src"/>, whether or not it is shorter than the input.</summary>
    public static byte[] Compress(ReadOnlySpan<byte> src)
    {
        var w = new Packer(src.Length);
        var slot = new int[Slots];
        Array.Fill(slot, -1);
        int n = src.Length, i = 0, gapFrom = 0;
        while (n - i >= 3)
        {
            int h = SlotOf(src, i);
            int cand = slot[h];
            slot[h] = i;
            int len = 0, dist = i - cand;
            if (cand >= 0 && dist <= MaxBack)
                while (i + len < n && src[cand + len] == src[i + len]) len++;
            bool asShort = len is >= 3 and <= 8 && dist <= ShortMaxBack;
            if (!asShort && len < 4) { i++; continue; }
            w.Gap(src[gapFrom..i]);
            if (asShort) w.ShortCopy(len, dist); else w.MiddleCopy(len, dist);
            for (int p = i + 1; p < i + len && n - p >= 3; p++) slot[SlotOf(src, p)] = p;
            i += len;
            gapFrom = i;
        }
        w.Gap(src[gapFrom..]);
        return w.End();
    }

    /// <summary>The match finder's slot: the three bytes at <paramref name="i"/> as a 24-bit little-endian number, times 2,654,435,761 (low 32 bits), shifted right by 18.</summary>
    static int SlotOf(ReadOnlySpan<byte> s, int i) => (int)(((uint)(s[i] | s[i + 1] << 8 | s[i + 2] << 16) * 2654435761u) >> 18);

    sealed class Packer(int capacity)
    {
        readonly List<byte> o = new(capacity / 2 + 16);
        int tailAt = -1;   // the byte of the last copy whose low two bits carry T (none before the first copy)

        /// <summary>The literals before a copy or at the end.</summary>
        public void Gap(ReadOnlySpan<byte> lit)
        {
            int n = lit.Length;
            if (n == 0) return;
            if (o.Count == 0 && n <= 238) o.Add((byte)(17 + n));   // a first literal run
            else if (n <= 3) o[tailAt] |= (byte)n;                  // after a copy: its T field
            else if (n <= 18) o.Add((byte)(n - 3));                 // a literal run
            else { o.Add(0); Extension(n - 18); }
            foreach (byte b in lit) o.Add(b);
        }

        public void ShortCopy(int len, int dist)
        {
            int d = dist - 1;
            tailAt = o.Count;
            o.Add((byte)((len - 1) << 5 | (d & 7) << 2));
            o.Add((byte)(d >> 3));
        }

        public void MiddleCopy(int len, int dist)
        {
            if (len <= 33) o.Add((byte)(32 | (len - 2)));
            else { o.Add(32); Extension(len - 33); }
            int v = (dist - 1) * 4;
            tailAt = o.Count;
            o.Add((byte)v);
            o.Add((byte)(v >> 8));
        }

        /// <summary>A length extension with the fewest zero bytes: <paramref name="value"/> (1 or more) = 255 x zeros + the closing byte (1-255).</summary>
        void Extension(int value)
        {
            int zeros = (value - 1) / 255;
            for (int k = 0; k < zeros; k++) o.Add(0);
            o.Add((byte)(value - 255 * zeros));
        }

        public byte[] End()
        {
            o.Add(0x11); o.Add(0); o.Add(0);   // the end marker
            return [.. o];
        }
    }
}
