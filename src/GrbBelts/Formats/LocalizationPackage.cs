using System.Buffers.Binary;

namespace GrbBelts.Formats;

/// <summary>A LocalizationPackage record (type 0x6E3C9C6F): the texts of one language, read, and one text inserted or removed.
/// <para>For a record whose body starts at B = 13 + nameLen, bytes 0 .. B+41 are kept (but the record len at 4 and the blob length at B+37); the blob (from
/// B+41) is BIG-endian: u16 T, u16 N; the dictionary, N × (u16 a, u16 b), entry 0 empty and token t being entry t + 1: b = 0 is the character a, else the pair "entry b
/// then entry a"; u16 K, the number of blocks; K × (u32 Base, u32 DataOff, u32 IndexOff); K × [u16 count, count × (u16 off, u16 key), u16 size];
/// the string data, one token stream. ID = the block's base + key; a block's first text (key 0, offset 0) has no index entry. Tokens: a byte below T is one
/// itself; a byte t from T to FE and the byte x behind it are the token T + (t − T)·256 + x (T is 254 in most languages, lower where the characters are many); FF h l are the
/// token h·256 + l.</para>
/// <para>Mod tools write the package anew with a block per text: the same head and descriptors, then per
/// block u16 0, u16 size, u32 0 and its tokens, each one byte (T = 255, a dictionary of single characters). Older ones (1.2.8) put up to 50 texts into a block: its index as in the
/// game's form, u32 0, its tokens. The game goes by the two offsets in a block's row, so it reads both. <b>The game looks at the first K blocks only,</b> so K
/// has to grow with each text added in this form, or the game never comes to it.</para></summary>
public sealed class LocalizationPackage
{
    public const uint RecordType = 0x6E3C9C6F;

    /// <summary>A block: its texts in order, the first one (key 0) included.</summary>
    sealed class Block { public uint Base; public int Start; public List<(ushort Key, int Pos)> Entries = []; }

    byte[] _prefix = [], _data = [];
    bool _apart;    // a mod tool's form: each block's texts right behind its index, not behind all of them
    ushort _tokens;
    uint _zero;
    int _stated;    // the number of blocks as the record has it; it can be lower than what is there, and is put right when the package is written
    readonly List<(ushort A, ushort B)> _dict = [];
    readonly List<Block> _blocks = [];

    static InvalidDataException Bad(string what) => new("text package: " + what);

    /// <summary>Where the reading is, for the message when it stops: the byte, what is read there, and the package's own numbers. Never a text.</summary>
    sealed class Place { public long At; public string What = "its head", Form = ""; }

    /// <summary>Strict: a record <see cref="Encode()"/> would not write back byte for byte is refused.</summary>
    public static LocalizationPackage Parse(byte[] r)
    {
        var at = new Place();
        try
        {
            var m = ParseCore(r, at); at.What = "the whole of it, written again"; at.At = r.Length;
            if (m._stated > m._blocks.Count) throw Bad("it is not of the known form: it states more blocks than it has room for" + at.Form);
            var y = m.Encode(m._stated);
            if (!y.AsSpan().SequenceEqual(r)) throw Bad($"it is not of the known form: written again it has {y.Length} bytes, and the first other byte is {y.AsSpan().CommonPrefixLength(r)} of {r.Length}{at.Form}");
            return m;
        }
        catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException or OverflowException) { throw Bad($"it ends inside its structure, at byte {at.At} of {r.Length}, at {at.What}{at.Form}"); }
    }

    static LocalizationPackage ParseCore(byte[] r, Place at)
    {
        ushort U16(byte[] r, int o) { at.At = o; return BinaryPrimitives.ReadUInt16BigEndian(r.AsSpan(o)); }
        uint U32(byte[] r, int o) { at.At = o; return BinaryPrimitives.ReadUInt32BigEndian(r.AsSpan(o)); }
        var m = new LocalizationPackage();
        if (r.Length < 13 || BinaryPrimitives.ReadUInt32LittleEndian(r) != RecordType) throw Bad("wrong record type");
        int b = 13 + checked((int)BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(8))) + 41;
        m._prefix = r[..b]; at.What = "its dictionary";
        m._tokens = U16(r, b); int n = U16(r, b + 2) - 1; m._zero = U32(r, b + 4); at.Form = $" (packed texts from byte {b}: {BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(b - 4))} bytes said, {r.Length - b} there; {m._tokens} one-byte tokens, {n} dictionary entries)";
        for (int i = 0; i < n; i++)
        {
            var (a, bb) = (U16(r, b + 8 + 4 * i), U16(r, b + 10 + 4 * i));
            if (bb != 0 && (a == 0 || a > n || bb > n)) throw Bad($"dictionary entry {i} names an entry outside the dictionary");
            m._dict.Add((a, bb));
        }
        // the descriptors: they end where the first block's index begins
        int s2 = 8 + 4 * n + 2; at.What = "its number of blocks and the first one's row"; m._stated = U16(r, b + s2 - 2); at.Form = at.Form[..^1] + $", {m._stated} blocks stated)";
        int idx0 = checked((int)U32(r, b + s2 + 8)), k = (idx0 - s2) / 12;
        uint dataOff = U32(r, b + s2 + 4); at.Form = at.Form[..^1] + $", room for {k}; the first one's index at {idx0} and its texts at {dataOff} of the packed ones)";
        if (n < 1 || k < 1) throw Bad("descriptor table" + at.Form);
        at.What = "the first block's index"; int more = U16(r, b + idx0);
        // (in the game's form the texts can begin at that place too: behind the index of a second block with one text. That index stands in front of them then)
        m._apart = dataOff == idx0 + 4L * (more + 1) + 4 && (k == 1 || U32(r, b + s2 + 20) >= dataOff); at.Form = at.Form[..^1] + $", {more + 1} texts in it: {(m._apart ? "a mod tool's form" : "not a mod tool's form")})";
        if (m._apart)
        {
            var all = new MemoryStream();
            for (int i = 0, q = idx0; i < k; i++)
            {
                uint id = U32(r, b + s2 + 12 * i); at.What = $"the index of block {i + 1} of {k} (ID 0x{id:X})"; int start = (int)all.Length, c = U16(r, b + q);
                var blk = new Block { Base = id, Start = start, Entries = [(0, start)] }; for (int j = 0; j < c; j++) blk.Entries.Add((U16(r, b + q + 4 + 4 * j), start + U16(r, b + q + 2 + 4 * j)));
                int size = U16(r, b + q + 2 + 4 * c); q += 4 * (c + 1) + 4; m._blocks.Add(blk);
                at.What = $"the {size} bytes of block {i + 1} of {k} (ID 0x{id:X})"; at.At = b + (long)q; all.Write(r, b + q, size);
                q += size;
            }
            m._data = all.ToArray();
            // several texts to a block: numbers that aren't in order would be written back as they are, so that they are is looked at here
            if (m._blocks.Any(x => x.Entries.Count > 1))
                for (int i = 0; i < k; i++)
                {
                    var l = m._blocks[i].Entries; var next = i + 1 < k ? m._blocks[i + 1] : null; at.What = $"the order of the texts in block {i + 1} of {k} (ID 0x{m._blocks[i].Base:X})";
                    // (the game reads one of these all the same and takes the last of the two; this program doesn't, but it isn't damage)
                    if (l.Skip(1).Zip(l).Where(z => z.First.Key == z.Second.Key).Select(z => (uint?)(m._blocks[i].Base + z.First.Key)).FirstOrDefault() is { } twice) throw Bad($"the ID 0x{twice:X} is there twice, in {at.What}{at.Form}");
                    if (l.Zip(l.Skip(1)).Any(z => z.Second.Key <= z.First.Key || z.Second.Pos < z.First.Pos) || l[^1].Pos > (next?.Start ?? m._data.Length) || next is not null && next.Base <= m._blocks[i].Base + (long)l[^1].Key) throw Bad($"it is not of the known form, in {at.What}{at.Form}");
                }
            return m;
        }
        at.What = "the rows of its blocks";
        for (int i = 0; i < k; i++) m._blocks.Add(new Block { Base = U32(r, b + s2 + 12 * i), Start = checked((int)(U32(r, b + s2 + 12 * i + 4) - dataOff)) });
        int p = idx0, now = 0;
        foreach (var blk in m._blocks)
        {
            at.What = $"the index of block {++now} of {k} (ID 0x{blk.Base:X})"; int c = U16(r, b + p); p += 2;
            blk.Entries.Add((0, blk.Start));
            for (int j = 0; j < c; j++, p += 4) blk.Entries.Add((U16(r, b + p + 2), blk.Start + U16(r, b + p)));
            p += 2;
        }
        at.What = "the texts behind the indexes"; at.At = b + p; m._data = r[(b + p)..];
        return m;
    }

    public byte[] Encode() => Encode(_blocks.Count);

    byte[] Encode(int stated)
    {
        var blob = new List<byte>();
        void W16(int v) { if (v is < 0 or > 0xFFFF) throw Bad($"a value of {v} does not fit its 16 bits"); blob.Add((byte)(v >> 8)); blob.Add((byte)v); }
        void W32(uint v) { W16((int)(v >> 16)); W16((int)(v & 0xFFFF)); }
        W16(_tokens); W16(_dict.Count + 1); W32(_zero);
        foreach (var (a, bb) in _dict) { W16(a); W16(bb); }
        W16(stated); int k = _blocks.Count, q = blob.Count + 12 * k;
        var idx = new List<int>();
        int SizeOf(int i) => (i + 1 < k ? _blocks[i + 1].Start : _data.Length) - _blocks[i].Start;
        for (int i = 0; i < k; i++) { idx.Add(q); q += 4 * _blocks[i].Entries.Count + (_apart ? 4 + SizeOf(i) : 0); }
        uint Data(int i) => (uint)(_apart ? idx[i] + 4 * _blocks[i].Entries.Count + 4 : q + _blocks[i].Start);
        for (int i = 0; i < k; i++) { W32(_blocks[i].Base); W32(Data(i)); W32((uint)idx[i]); }
        for (int i = 0; i < k; i++)
        {
            W16(_blocks[i].Entries.Count - 1);
            foreach (var (key, pos) in _blocks[i].Entries.Skip(1)) { W16(pos - _blocks[i].Start); W16(key); }
            W16(SizeOf(i));
            if (_apart) { W32(0); blob.AddRange(_data.AsSpan(_blocks[i].Start, SizeOf(i))); }
        }
        byte[] r = [.. _prefix, .. blob, .. _apart ? [] : _data];
        int nl = (int)BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(8));
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(4), (uint)(r.Length - 13 - nl));
        BinaryPrimitives.WriteUInt32LittleEndian(r.AsSpan(_prefix.Length - 4), (uint)(r.Length - _prefix.Length));
        return r;
    }

    public IEnumerable<uint> Ids => _blocks.SelectMany(b => b.Entries.Select(e => b.Base + e.Key));

    (int Block, int Index)? Find(uint id)
    {
        for (int b = 0; b < _blocks.Count; b++)
            if (_blocks[b].Entries.FindIndex(e => _blocks[b].Base + e.Key == id) is >= 0 and var i) return (b, i);
        return null;
    }

    /// <summary>Where a text's tokens end: the next text's start (the texts lie in index order).</summary>
    int EndOf(int b, int i)
    {
        if (i + 1 < _blocks[b].Entries.Count) return _blocks[b].Entries[i + 1].Pos;
        return b + 1 < _blocks.Count ? _blocks[b + 1].Start : _data.Length;
    }

    public string? TextOf(uint id)
    {
        if (Find(id) is not var (b, i)) return null;
        var t = new System.Text.StringBuilder();
        for (int p = _blocks[b].Entries[i].Pos, end = EndOf(b, i); p < end; p++)
        {
            int x = _data[p];
            if (x >= _tokens)
            {
                if (p + (x == 0xFF ? 2 : 1) >= _data.Length) throw Bad($"the text 0x{id:X} ends inside a token, at byte {p} of {_data.Length} of the texts");
                if (x == 0xFF) { x = _data[p + 1] << 8 | _data[p + 2]; p += 2; } else x = _tokens + (x - _tokens) * 256 + _data[++p];
            }
            t.Append(Expand(x, 0));
        }
        return t.ToString();
    }

    string Expand(int t, int depth)
    {
        if (t >= _dict.Count || depth > 64) throw Bad($"token {t} is not one of the dictionary's");
        var (a, b) = _dict[t];
        if (b == 0) return ((char)a).ToString();
        // (each of 64 entries could double the one before)
        return Expand(b - 1, depth + 1) + Expand(a - 1, depth + 1) is { Length: < 10_000 } s ? s : throw Bad($"token {t} stands for too long a text");
    }

    /// <summary>The text in tokens of the existing dictionary, the longest match first, in the byte form the decoder reads.</summary>
    byte[] Tokens(string text)
    {
        var byExp = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int t = 0; t < _dict.Count; t++) byExp.TryAdd(Expand(t, 0), t);
        int max = byExp.Keys.Max(x => x.Length);
        var o = new List<byte>();
        for (int i = 0; i < text.Length;)
        {
            int best = -1, len = Math.Min(max, text.Length - i);
            for (; len >= 1 && !byExp.TryGetValue(text.Substring(i, len), out best); len--) best = -1;
            if (best < 0) throw Bad($"the character '{text[i]}' is not in its dictionary");
            int over = best - _tokens;
            if (over < 0) o.Add((byte)best);
            else if (over < (0xFF - _tokens) * 256) { o.Add((byte)(_tokens + over / 256)); o.Add((byte)over); }
            else { o.Add(0xFF); o.Add((byte)(best >> 8)); o.Add((byte)best); }
            i += len;
        }
        return [.. o];
    }

    /// <summary>One new text at its ID's place; every later text moves down.</summary>
    public void Insert(uint id, string text)
    {
        int b = _blocks.FindLastIndex(x => x.Base <= id);
        if (b < 0 || Find(id) is not null) throw Bad($"the ID 0x{id:X} is not free");
        var blk = _blocks[b];
        int i = blk.Entries.Count(e => blk.Base + e.Key < id);
        int at = i < blk.Entries.Count ? blk.Entries[i].Pos : b + 1 < _blocks.Count ? _blocks[b + 1].Start : _data.Length;
        // in a mod tool's form a text behind a block's last one gets a block of its own, as the newer tools do it; one in the middle of a block goes into it
        var t = Tokens(text); bool own = _apart && i == blk.Entries.Count;
        int end = (b + 1 < _blocks.Count ? _blocks[b + 1].Start : _data.Length) + t.Length;
        if (!own && (id - blk.Base > 0xFFFF || end - blk.Start > 0xFFFF))
        {
            // a block holds 65,536 IDs and as many bytes: behind the last text a new one is begun (the Thai package needs that from about 60 names on)
            if (b + 1 < _blocks.Count || i < blk.Entries.Count) throw Bad("it has no room left for the belts' names");
            _blocks.Add(new Block { Base = id, Start = at, Entries = [(0, at)] }); _data = [.. _data, .. t]; return;
        }
        for (int j = i; j < blk.Entries.Count; j++) blk.Entries[j] = (blk.Entries[j].Key, blk.Entries[j].Pos + t.Length);
        foreach (var later in _blocks.Skip(b + 1)) { later.Start += t.Length; for (int j = 0; j < later.Entries.Count; j++) later.Entries[j] = (later.Entries[j].Key, later.Entries[j].Pos + t.Length); }
        if (own) _blocks.Insert(b + 1, new Block { Base = id, Start = at, Entries = [(0, at)] });
        else blk.Entries.Insert(i, ((ushort)(id - blk.Base), at));
        _data = [.. _data[..at], .. t, .. _data[at..]];
    }

    /// <summary>A text taken out: its entry and its tokens; every later text moves up.</summary>
    public void Remove(uint id)
    {
        if (Find(id) is not var (b, i)) return;
        int at = _blocks[b].Entries[i].Pos, n = EndOf(b, i) - at; bool whole = _blocks[b].Entries.Count == 1;
        if (whole) _blocks.RemoveAt(b);
        else
        {
            var e = _blocks[b].Entries; e.RemoveAt(i);
            // the first of a block: the next one is the first now
            if (i == 0) { ushort by = e[0].Key; _blocks[b].Base += by; for (int j = 0; j < e.Count; j++) e[j] = ((ushort)(e[j].Key - by), e[j].Pos); }
        }
        for (int k = b; k < _blocks.Count; k++)
        {
            if (k > b || whole) _blocks[k].Start -= n;
            for (int j = k == b && !whole ? i : 0; j < _blocks[k].Entries.Count; j++) _blocks[k].Entries[j] = (_blocks[k].Entries[j].Key, _blocks[k].Entries[j].Pos - n);
        }
        _data = [.. _data[..at], .. _data[(at + n)..]];
    }
}
