using GrbBelts.Formats;
using static GrbBelts.Formats.Bin;

namespace GrbBelts;

/// <summary>A skeleton part's bones, by the hashes of their names.</summary>
internal static class Skeleton
{
    const uint BoneClass = 0x95741049;
    /// <summary>Holster_RightUpLeg, which holds the pistol. A character's skeleton should have one.</summary>
    public const uint PistolBone = 0xA33F821D;
    /// <summary>Every bone of the game's own holster at the thigh.</summary>
    public static readonly uint[] ThighBones = [0x2C52CBB0, 0xDED10611, 0x7ECBAF84, 0x176183F0, 0x8152E750, 0x757F1291, PistolBone, 0x530EC1CB, 0x8F39FA4E, 0x1630ABF4, 0x6DE6C79C, 0xBA40E1D1];

    /// <summary>The bones: objects <c>[handle][0][class][u32 name hash]</c>.</summary>
    public static HashSet<uint> Bones(byte[] x)
    {
        var res = new HashSet<uint>();
        for (int i = 0; i + 16 <= x.Length; i++) if (x[i + 3] == 0xF8 && U64(x, i + 4) == (ulong)BoneClass << 32) res.Add(U32(x, i + 12));
        return res;
    }

    const uint MeshBone = 0x9EF0E7A1;
    /// <summary>The bones a model hangs on: objects <c>[handle][0][class][u32 name hash][4x4 matrix]</c>, the last number of the matrix 1; in some mods' files zeros stand for the
    /// handle. (A hash of 0 is a name some tools leave out.)</summary>
    public static HashSet<uint> HungOn(byte[] x)
    {
        var res = new HashSet<uint>();
        for (int i = 8; i + 72 <= x.Length; i++)
            if (x[i] == (byte)(MeshBone & 0xFF) && U32(x, i) == MeshBone && U32(x, i - 4) == 0 && (x[i - 5] == 0xF8 || U32(x, i - 8) == 0) && BitConverter.ToSingle(x, i + 68) == 1 && U32(x, i + 4) is not 0 and var bone) res.Add(bone);
        return res;
    }

    /// <summary>The part holds the pistol's bone; null when it stands in none of the forges, or can't be read there.</summary>
    public static bool? HoldsPistol(ulong id, IEnumerable<ForgeFile> forges, OodleDecompressor od)
    {
        foreach (var f in forges)
            if (f.Find(id) is { } e)
                try { return Datafile.Read(f, e, od).Find(id) is { } r ? Bones(r.Bytes).Contains(PistolBone) : null; } catch (RefusalException) { return null; }
        return null;
    }

    /// <summary>The skeleton part with the pistol's bone in another place on the bone it hangs from. A bone is <c>[handle][0][class][u32 name hash]</c>, two references (02 and a handle, or
    /// 03 for none), then its place in the model and its place on the bone above, each a position (x, y, z, 0) and a rotation (x, y, z, w).</summary>
    /// <param name="on">the name's hash of the bone it has to hang from</param>
    /// <param name="place">the position on that bone in metres, and the rotation</param>
    /// <returns>null when the part has another form, or the bone hangs from another one</returns>
    public static byte[]? Moved(byte[] x, uint on, float[] place)
    {
        var at = new Dictionary<uint, (uint Bone, int Place)>(); (uint Above, int Place)? pistol = null;
        for (int i = 0; i + 16 <= x.Length; i++)
        {
            if (x[i + 3] != 0xF8 || U64(x, i + 4) != (ulong)BoneClass << 32) continue;
            int o = i + 16; uint above = 0;
            for (int k = 0; k < 2; k++)
            {
                if (o + 9 > x.Length) return null;
                if (x[o] == 2) { if (k == 0) above = U32(x, o + 1); o += 9; } else if (x[o] == 3) o++; else return null;
            }
            if (o + 64 > x.Length || !at.TryAdd(U32(x, i), (U32(x, i + 12), o))) return null;
            if (U32(x, i + 12) == PistolBone) { if (pistol is not null) return null; pistol = (above, o); }
        }
        if (pistol is not { } p || !at.TryGetValue(p.Above, out var parent) || parent.Bone != on || place.Length != 7 || !place.All(float.IsFinite)) return null;
        float[] Read(int o, int n) => [.. Enumerable.Range(0, n).Select(k => BitConverter.ToSingle(x, o + 4 * k))];
        static float Size(float[] q) => MathF.Sqrt(q.Sum(v => v * v));
        float[] to = place[..3], turn = place[3..], q = Read(parent.Place + 16, 4), from = Read(parent.Place, 3); float s = Size(turn);
        // (farther than an arm's length from the hips it is no holster)
        if (Size(to) > 1 || MathF.Abs(s - 1) > 0.01f || MathF.Abs(Size(q) - 1) > 0.01f) return null;
        turn = [.. turn.Select(v => v / s)]; var v = Turned(q, to); var y = (byte[])x.Clone();
        void Put(int o, params float[] l) { foreach (var f in l) { BitConverter.TryWriteBytes(y.AsSpan(o), f); o += 4; } }
        Put(p.Place, from[0] + v[0], from[1] + v[1], from[2] + v[2], 0); Put(p.Place + 16, Times(q, turn)); Put(p.Place + 32, to[0], to[1], to[2], 0); Put(p.Place + 48, turn);
        return y;
    }

    const uint BehindNumbers = 0x8E3FB47A;
    /// <summary>Where a part's number stands, twice in a row: behind its bones, in front of the object <c>00 [handle][0][class]</c>. -1 when it isn't found.</summary>
    static int NumberAt(byte[] x)
    {
        int bones = -1; for (int i = 0; i + 16 <= x.Length; i++) if (x[i + 3] == 0xF8 && U64(x, i + 4) == (ulong)BoneClass << 32) bones = i;
        if (bones >= 0) for (int i = bones + 24; i + 13 <= x.Length; i++) if (x[i] == 0 && x[i + 4] == 0xF8 && U32(x, i + 5) == 0 && U32(x, i + 9) == BehindNumbers) return i - 8;
        return -1;
    }
    public static bool HasNumber(byte[] x) => NumberAt(x) >= 0;
    /// <summary>The skeleton part with this number. By the numbers of a character's parts the game finds a merged skeleton it has made before, and takes it for these parts too: a part with
    /// other bones than another of the same number crashes it. The game's own parts have the same number only with the same bones; a copy that somebody has changed keeps the old one.</summary>
    public static byte[] Numbered(byte[] x, uint number)
    {
        int at = NumberAt(x); if (at < 0) return x;
        var y = (byte[])x.Clone(); W32(y, at, number); W32(y, at + 4, number); return y;
    }

    static float[] Times(float[] a, float[] b) =>
        [a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1], a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0], a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3], a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2]];
    static float[] Turned(float[] q, float[] v) => Times(Times(q, [.. v, 0]), [-q[0], -q[1], -q[2], q[3]])[..3];
}
