using static GrbBelts.Formats.Bin;

namespace GrbBelts.Formats;

/// <summary>The look-key registry: record 0xBD6 of the game's start-up file.
/// <para>A head (it ends with the u32 E, 30 bytes on when the record has no name), then E groups, each <c>[u8 0][u64 editor ID][u32 0x0196529F][u8 B][u32 n]</c> and n objects of 21 B
/// <c>[u32 number][u32 0][u32 0xA31AA51D][u32 key][u32 parent][u8 X]</c>, groups in ascending editor-ID order (group 0 is the head's own and holds the roots);
/// then the parent lists, which follow from the groups.</para>
/// <para>In the game's own the numbers run 0, 1, 2, … over all objects in the order they stand in, the lists' too. A mod's can have objects of its own in the groups whose numbers go on behind the
/// last one. The game takes both: its reader (+240C80) puts each object into a table by its number and never compares two; it makes the parent lists anew from the groups (+298440). So
/// a number only has to be there once.</para></summary>
public sealed class LookRegistry
{
    public const ulong RecordId = 0xBD6;
    const uint EntryClass = 0x0196529F, ObjectClass = 0xA31AA51D, ParentClass = 0x569068DB, First = 0xF8000000, Last = 0xF8FFFFFF;
    /// <summary>From the end of the record's name on. The game's own has no name; a mod tool that rebuilds the datafile from single files may give it one.</summary>
    const int HeadLen = 18, EntryLen = 18, MemberLen = 21;

    public sealed record Member(uint Key, uint Parent, byte X)
    {
        /// <summary>Its number in the file it was read from; null for one that this program adds. It says nothing about the key, so two members with other numbers are the same.</summary>
        internal uint? Number { get; init; }
        public bool Equals(Member? o) => o is not null && (Key, Parent, X) == (o.Key, o.Parent, o.X);
        public override int GetHashCode() => HashCode.Combine(Key, Parent, X);
    }
    public sealed class Group { public ulong EditorId; public byte B; public List<Member> Members = []; }

    byte[] _head = [];
    public List<Group> Groups = [];
    /// <summary>The numbers run in the order the objects stand in, as in the game's own. Else each keeps its own, and new ones get those behind <see cref="_most"/>.</summary>
    bool _runs = true; uint _most = First;
    /// <summary>The numbers in the parents' lists: of the parent's object, of its list, and of each child.</summary>
    readonly Dictionary<uint, (uint Of, uint List, Dictionary<uint, uint> Kids)> _lists = [];

    /// <summary>Strict: anything <see cref="Serialize"/> would not write back byte for byte is refused.</summary>
    public static LookRegistry Parse(byte[] x)
    {
        int pos = 0, e = 0, k = 0;
        try
        {
            pos = TemplateRecord.BodyOf(x) - 1 + HeadLen; e = (int)U32(x, pos - 4);
            var reg = new LookRegistry { _head = x[..pos] }; var numbers = new List<uint>();
            for (; k < e; k++)
            {
                if (x[pos] != 0 || U32(x, pos + 9) != EntryClass) throw new InvalidDataException($"look registry: slot {k} at {pos} is not of the known form");
                var g = new Group { EditorId = U64(x, pos + 1), B = x[pos + 13] };
                uint n = U32(x, pos + 14); pos += EntryLen;
                for (uint j = 0; j < n; j++, pos += MemberLen) { numbers.Add(U32(x, pos)); g.Members.Add(new Member(U32(x, pos + 12), U32(x, pos + 16), x[pos + 20]) { Number = numbers[^1] }); }
                reg.Groups.Add(g);
            }
            uint lists = U32(x, pos); pos += 4;
            for (uint i = 0; i < lists; i++)
            {
                uint of = U32(x, pos), parent = U32(x, pos + 12), list = U32(x, pos + 17), n = U32(x, pos + 29); numbers.Add(of); numbers.Add(list); pos += 33; var kids = new Dictionary<uint, uint>();
                for (uint j = 0; j < n; j++, pos += 16) { numbers.Add(U32(x, pos)); kids[U32(x, pos + 12)] = numbers[^1]; }
                reg._lists[parent] = (of, list, kids);
            }
            reg._runs = numbers.Select((n, i) => n == (First | (uint)i)).All(same => same);
            if (!reg._runs)
            {
                if (numbers.Any(n => n is < First or > Last)) throw new InvalidDataException("look registry: an object has a number of an unknown kind");
                if (numbers.Distinct().Count() != numbers.Count) throw new InvalidDataException("look registry: two objects have the same number");
                reg._most = numbers.Max();
            }
            if (reg.Groups.Count == 0) throw new InvalidDataException("look registry: it is not of the known form: it has no groups");
            var y = reg.Serialize(); if (!y.AsSpan().SequenceEqual(x)) throw new InvalidDataException($"look registry: it is not of the known form: written again it has {y.Length} bytes and not {x.Length}, and the first other byte is {y.AsSpan().CommonPrefixLength(x)}");
            return reg;
        }
        catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException) { throw new InvalidDataException($"look registry: it ends inside its structure, at byte {pos} of {x.Length}, in group {Math.Min(k + 1, e)} of {e}"); }
    }

    public byte[] Serialize()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        uint h = First, next = _most; var used = new HashSet<uint>();
        void Obj(uint cls, uint? was) { w.Write(_runs ? h++ : was is { } n && used.Add(n) ? n : ++next <= Last ? next : throw new InvalidDataException("look registry: there is no number left for a new object")); w.Write(0u); w.Write(cls); }
        w.Write(_head);
        foreach (var g in Groups)
        {
            w.Write((byte)0); w.Write(g.EditorId); w.Write(EntryClass); w.Write(g.B); w.Write(g.Members.Count);
            foreach (var m in g.Members) { Obj(ObjectClass, m.Number); w.Write(m.Key); w.Write(m.Parent); w.Write(m.X); }
        }
        // one list per parent in the order of its first child, its children in the groups' order, each once
        var kids = new Dictionary<uint, List<uint>>(); var parents = new List<uint>();
        foreach (var m in Groups.SelectMany(g => g.Members).Where(m => m.Parent != 0))
        {
            if (!kids.TryGetValue(m.Parent, out var l)) { kids[m.Parent] = l = []; parents.Add(m.Parent); }
            if (!l.Contains(m.Key)) l.Add(m.Key);
        }
        w.Write(parents.Count);
        foreach (var p in parents)
        {
            var was = _lists.TryGetValue(p, out var v) ? v : default((uint Of, uint List, Dictionary<uint, uint> Kids)?);
            Obj(ParentClass, was?.Of); w.Write(p); w.Write((byte)1);
            Obj(TemplateRecord.KeyListClass, was?.List); w.Write(kids[p].Count);
            foreach (var k in kids[p]) { Obj(TemplateRecord.KeyMarker, was is { } a && a.Kids.TryGetValue(k, out uint n) ? n : null); w.Write(k); }
        }
        w.Flush();
        var r = ms.ToArray();
        W32(r, 4, (uint)(r.Length - TemplateRecord.BodyOf(r))); W32(r, _head.Length - 4, (uint)Groups.Count);
        return r;
    }

    public bool Has(uint key) => Groups.Any(g => g.Members.Any(m => m.Key == key || m.Parent == key));

    void RequireAbsent(uint key) { if (key == 0 || Has(key)) throw new InvalidDataException($"look registry: the key 0x{key:X8} is already there"); }

    /// <summary>A new root (parent 0) in group 0 right after the root <paramref name="after"/>, with its X.</summary>
    public void InsertRoot(uint key, uint after)
    {
        RequireAbsent(key);
        var g0 = Groups[0].Members;
        int i = g0.FindIndex(m => m.Key == after && m.Parent == 0);
        if (i < 0) throw new InvalidDataException($"look registry: 0x{after:X8} is not a root");
        g0.Insert(i + 1, new Member(key, 0, g0[i].X));
    }

    /// <summary>A new group at its place in ascending editor-ID order.</summary>
    public void AddGroup(ulong editorId, byte b, List<Member> members)
    {
        foreach (var m in members) RequireAbsent(m.Key);
        if (Groups.Any(g => g.EditorId == editorId)) throw new InvalidDataException($"look registry: the group 0x{editorId:X} is already there");
        int at = Groups.FindIndex(1, g => g.EditorId > editorId);
        Groups.Insert(at < 0 ? Groups.Count : at, new Group { EditorId = editorId, B = b, Members = members });
    }

    /// <summary>The one group holding <paramref name="key"/>, or null when there is not exactly one.</summary>
    public Group? GroupOf(uint key) => Groups.Where(g => g.Members.Any(m => m.Key == key)).ToList() is [var g] ? g : null;

    /// <summary>Every member whose key is in <paramref name="keys"/> removed, then every group of <paramref name="editorIds"/> left empty.</summary>
    public void Remove(IReadOnlySet<uint> keys, IReadOnlySet<ulong> editorIds)
    {
        foreach (var g in Groups) g.Members.RemoveAll(m => keys.Contains(m.Key));
        Groups.RemoveAll(g => editorIds.Contains(g.EditorId) && g.Members.Count == 0);
    }

    /// <summary>The list <paramref name="into"/> with just those of these keys and groups that <paramref name="from"/> has, each at the place it has there: behind the same member, or at its group's end.
    /// Everything else in it stays. A group that isn't one of these and that it lacks isn't made: it would stay behind when they are taken out.</summary>
    public static byte[] Carried(byte[] into, byte[] from, IReadOnlySet<uint> keys, IReadOnlySet<ulong> editorIds)
    {
        // (read again without them: else the new ones' numbers would go on behind their own old ones, and the same would never come out twice)
        var to = Parse(into); to.Remove(keys, editorIds); to = Parse(to.Serialize()); var of = Parse(from);
        for (int k = 0; k < of.Groups.Count; k++)
        {
            var g = of.Groups[k]; if (!g.Members.Any(m => keys.Contains(m.Key))) continue;
            var mine = k == 0 ? to.Groups[0] : to.Groups.Find(q => q.EditorId == g.EditorId); if (mine is null) { if (!editorIds.Contains(g.EditorId)) continue; to.AddGroup(g.EditorId, g.B, []); mine = to.Groups.Find(q => q.EditorId == g.EditorId)!; }
            for (int i = 0; i < g.Members.Count; i++)
                if (g.Members[i] is var m && keys.Contains(m.Key)) mine.Members.Insert(i > 0 && mine.Members.FindIndex(q => q.Equals(g.Members[i - 1])) is >= 0 and var at ? at + 1 : mine.Members.Count, new Member(m.Key, m.Parent, m.X));
        }
        return to.Serialize();
    }
}
