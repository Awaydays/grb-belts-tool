using static GrbBelts.Formats.Bin;

namespace GrbBelts.Formats;

/// <summary>The look-key registry: record 0xBD6 of the game's start-up file.
/// <para>A head (it ends with the u32 E, 30 bytes on when the record has no name), then E groups, each <c>[u8 0][u64 editor ID][u32 0x0196529F][u8 B][u32 n]</c> and n objects of 21 B
/// <c>[u32 handle][u32 0][u32 0xA31AA51D][u32 key][u32 parent][u8 X]</c>, groups in ascending editor-ID order (group 0 is the head's own and holds the roots);
/// then the parent lists, which follow from the groups. The handles run 0, 1, 2, … over all objects in write order.</para></summary>
public sealed class LookRegistry
{
    public const ulong RecordId = 0xBD6;
    const uint EntryClass = 0x0196529F, ObjectClass = 0xA31AA51D, ParentClass = 0x569068DB;
    /// <summary>From the end of the record's name on. The game's own has no name; a mod tool that rebuilds the datafile from single files may give it one.</summary>
    const int HeadLen = 18, EntryLen = 18, MemberLen = 21;

    public sealed record Member(uint Key, uint Parent, byte X);
    public sealed class Group { public ulong EditorId; public byte B; public List<Member> Members = []; }

    byte[] _head = [];
    public List<Group> Groups = [];

    /// <summary>Strict: anything <see cref="Serialize"/> would not write back byte for byte is refused.</summary>
    public static LookRegistry Parse(byte[] x)
    {
        try
        {
            int pos = TemplateRecord.BodyOf(x) - 1 + HeadLen, e = (int)U32(x, pos - 4);
            var reg = new LookRegistry { _head = x[..pos] };
            for (int k = 0; k < e; k++)
            {
                if (x[pos] != 0 || U32(x, pos + 9) != EntryClass) throw new InvalidDataException($"look registry: slot {k} at {pos} is not of the known form");
                var g = new Group { EditorId = U64(x, pos + 1), B = x[pos + 13] };
                uint n = U32(x, pos + 14); pos += EntryLen;
                for (uint j = 0; j < n; j++, pos += MemberLen) g.Members.Add(new Member(U32(x, pos + 12), U32(x, pos + 16), x[pos + 20]));
                reg.Groups.Add(g);
            }
            if (reg.Groups.Count == 0 || !reg.Serialize().AsSpan().SequenceEqual(x)) throw new InvalidDataException("look registry: it is not of the known form");
            return reg;
        }
        catch (Exception ex) when (ex is ArgumentException or IndexOutOfRangeException) { throw new InvalidDataException("look registry: it ends inside its structure"); }
    }

    public byte[] Serialize()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        uint h = 0;
        void Obj(uint cls) { w.Write(0xF8000000u | h++); w.Write(0u); w.Write(cls); }
        w.Write(_head);
        foreach (var g in Groups)
        {
            w.Write((byte)0); w.Write(g.EditorId); w.Write(EntryClass); w.Write(g.B); w.Write(g.Members.Count);
            foreach (var m in g.Members) { Obj(ObjectClass); w.Write(m.Key); w.Write(m.Parent); w.Write(m.X); }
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
            Obj(ParentClass); w.Write(p); w.Write((byte)1);
            Obj(TemplateRecord.KeyListClass); w.Write(kids[p].Count);
            foreach (var k in kids[p]) { Obj(TemplateRecord.KeyMarker); w.Write(k); }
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
}
