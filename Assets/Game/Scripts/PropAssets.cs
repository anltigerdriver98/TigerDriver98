using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// u42 (20/12/2026): ĐỒ VẬT ĐỢT 2 - mô hình và hoạt ảnh vung làm trong Blender (props_v2.blend, wpn_*.py), xuất bằng Blender\export_props22.py:
//   Resources/Props/<Tên>.txt        : lưới đồ vật (đỉnh + tam giác + màu từng vật liệu), đã đổi sang trục Unity, gốc = giữa đáy, đơn vị mét.
//   Resources/Moves/Wpn<Tên>.txt      : hoạt ảnh vung (như file đòn, chỉ dùng phần người vung).
//   Resources/Props/Wpn<Tên>_Track.txt: vị trí + hướng vũ khí từng khung (cùng hệ toạ độ với hông người vung trong file đòn).

// ---------- Lưới đồ vật ----------
public static class PropMesh
{
    class Sub { public Color col; public float metal, rough, emit; public int start, count; }
    class Data { public Mesh mesh; public List<Sub> subs = new List<Sub>(); }
    static readonly Dictionary<string, Data> cache = new Dictionary<string, Data>();
    static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cache.Clear(); matCache.Clear(); }   // u54

    static Data Load(string name)
    {
        // u54: Play lần 2 trở đi (Enter Play Mode không nạp lại domain) Unity đã xoá lưới cũ nhưng bộ nhớ đệm còn -> phải đọc lại, không thì ramp / rào / đồ vật tàng hình
        if (cache.TryGetValue(name, out var d) && (d == null || d.mesh != null)) return d;
        d = null;
        var ta = Resources.Load<TextAsset>("Props/" + name);
        if (ta == null) { Debug.LogWarning("[Đồ vật] Thiếu mô hình Resources/Props/" + name + ".txt (chạy Blender\\export_props22.py)"); cache[name] = null; return null; }
        try
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var lines = ta.text.Split('\n');
            int li = 0;
            var head = lines[li++].Trim().Split(' ');
            int nSub = int.Parse(head[head.Length - 1], ci);
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tris = new List<int[]>();
            d = new Data();
            for (int s = 0; s < nSub; s++)
            {
                var p = lines[li++].Trim().Split(' ');
                var sub = new Sub
                {
                    col = new Color(float.Parse(p[1], ci), float.Parse(p[2], ci), float.Parse(p[3], ci), float.Parse(p[4], ci)),
                    metal = float.Parse(p[5], ci), rough = float.Parse(p[6], ci),
                    emit = p.Length > 10 ? float.Parse(p[10], ci) : 0f   // u47: đèn LED / màn hình (export_arena24.py ghi thêm cường độ phát sáng)
                };
                int nv = int.Parse(p[7], ci), nt = int.Parse(p[8], ci);
                int baseV = verts.Count;
                for (int i = 0; i < nv; i++)
                {
                    var v = lines[li++].Trim().Split(' ');
                    verts.Add(new Vector3(float.Parse(v[0], ci), float.Parse(v[1], ci), float.Parse(v[2], ci)));
                    norms.Add(new Vector3(float.Parse(v[3], ci), float.Parse(v[4], ci), float.Parse(v[5], ci)));
                }
                var t = new int[nt * 3];
                for (int i = 0; i < nt; i++)
                {
                    var q = lines[li++].Trim().Split(' ');
                    t[i * 3] = baseV + int.Parse(q[0], ci); t[i * 3 + 1] = baseV + int.Parse(q[1], ci); t[i * 3 + 2] = baseV + int.Parse(q[2], ci);
                }
                tris.Add(t);
                d.subs.Add(sub);
            }
            var m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.subMeshCount = tris.Count;
            for (int s = 0; s < tris.Count; s++) m.SetTriangles(tris[s], s);
            m.RecalculateBounds();
            d.mesh = m;
        }
        catch (System.Exception e) { Debug.LogWarning("[Đồ vật] Không đọc được Props/" + name + ": " + e.Message); d = null; }
        cache[name] = d;
        return d;
    }

    static Material Mat(Color c, float metal, float rough, float emit = 0f)
    {
        string key = ColorUtility.ToHtmlStringRGBA(c) + metal.ToString("0.00") + rough.ToString("0.00") + emit.ToString("0.0");
        if (matCache.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(Gfx.Mat(new Color(c.r, c.g, c.b, 1f)));
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        m.color = c;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", Mathf.Clamp01(metal));
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Clamp01(1f - rough) * 0.8f);
        if (c.a < 0.99f) Prop.MakeTransparentMat(m);   // kính / lồng (u47)
        if (emit > 0f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", new Color(c.r, c.g, c.b) * Mathf.Min(emit, 4f) * 0.5f);
        }
        matCache[key] = m;
        return m;
    }

    // u52: vật liệu dùng chung (arena = sáng màu + giảm kim loại, xem u48)
    public static Material MatFor(Color c, float metal, float rough, float emit, bool arena)
    {
        if (arena && emit <= 0f)
        {
            c = new Color(Mathf.Min(1f, c.r * Tune.ArenaColorMul + Tune.ArenaColorAdd), Mathf.Min(1f, c.g * Tune.ArenaColorMul + Tune.ArenaColorAdd), Mathf.Min(1f, c.b * Tune.ArenaColorMul + Tune.ArenaColorAdd), c.a);
            metal = Mathf.Min(metal, Tune.ArenaMetalMax);
        }
        return Mat(c, metal, rough, emit);
    }

    // Dựng mô hình làm con của parent. Trả về null nếu thiếu file.
    // u48: arena = true: sáng màu hơn + giảm kim loại (URP không có phản chiếu môi trường nên kim loại / màu tối gần như đen trong game)
    public static GameObject Build(string name, Transform parent, bool arena = false)
    {
        var d = Load(name);
        if (d == null) return null;
        var go = new GameObject("Mesh_" + name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = d.mesh;
        var r = go.AddComponent<MeshRenderer>();
        var mats = new Material[d.subs.Count];
        for (int i = 0; i < mats.Length; i++)
        {
            var sb = d.subs[i];
            Color c = sb.col; float mt = sb.metal;
            if (arena && sb.emit <= 0f)
            {
                c = new Color(Mathf.Min(1f, c.r * Tune.ArenaColorMul + Tune.ArenaColorAdd), Mathf.Min(1f, c.g * Tune.ArenaColorMul + Tune.ArenaColorAdd), Mathf.Min(1f, c.b * Tune.ArenaColorMul + Tune.ArenaColorAdd), c.a);
                mt = Mathf.Min(mt, Tune.ArenaMetalMax);
            }
            mats[i] = Mat(c, mt, sb.rough, sb.emit);
        }
        r.sharedMaterials = mats;
        return go;
    }
}

// ---------- Đường đi vũ khí trong hoạt ảnh vung ----------
public class WeaponTrack
{
    public Vector3[] pos;
    public Quaternion[] rot;
    public int hitFrame;   // khung trúng (tính từ 0)
    public int Frames => pos.Length;
    static readonly Dictionary<string, WeaponTrack> cache = new Dictionary<string, WeaponTrack>();

    public static WeaponTrack Load(string name)
    {
        if (cache.TryGetValue(name, out var t)) return t;
        t = null;
        var ta = Resources.Load<TextAsset>("Props/" + name + "_Track");
        if (ta != null)
        {
            try
            {
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                var lines = ta.text.Split('\n');
                var head = lines[0].Trim().Split(' ');   // TRACK 1 <vũ khí> f0 f1 hit
                int f0 = int.Parse(head[3], ci), f1 = int.Parse(head[4], ci), hit = int.Parse(head[5], ci);
                int n = f1 - f0 + 1;
                t = new WeaponTrack { pos = new Vector3[n], rot = new Quaternion[n], hitFrame = hit - f0 };
                for (int i = 0; i < n; i++)
                {
                    var v = lines[i + 1].Trim().Split(' ');
                    t.pos[i] = new Vector3(float.Parse(v[0], ci), float.Parse(v[1], ci), float.Parse(v[2], ci));
                    t.rot[i] = new Quaternion(float.Parse(v[3], ci), float.Parse(v[4], ci), float.Parse(v[5], ci), float.Parse(v[6], ci));
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[Đồ vật] Không đọc được Props/" + name + "_Track: " + e.Message); t = null; }
        }
        else Debug.LogWarning("[Đồ vật] Thiếu Resources/Props/" + name + "_Track.txt");
        cache[name] = t;
        return t;
    }

    public void Sample(float f, out Vector3 p, out Quaternion q)
    {
        f = Mathf.Clamp(f, 0f, pos.Length - 1);
        int a = Mathf.FloorToInt(f), b = Mathf.Min(a + 1, pos.Length - 1);
        float u = f - a;
        p = Vector3.Lerp(pos[a], pos[b], u);
        q = Quaternion.Slerp(rot[a], rot[b], u);
    }
}

// ---------- Thông số từng loại vũ khí (số chỉnh được: PropSettings.txt) ----------
public class WeaponDef
{
    public PropKind kind;
    public string name;          // tên hiển thị
    public string anim;          // Resources/Moves/<anim>.txt + Resources/Props/<anim>_Track.txt
    public Vector3 handL, handR; // chỗ cầm (toạ độ của mô hình)
    public bool twoHands = true;

    public float Damage => PropSettings.WDamage[(int)Slot];
    public float Balance => PropSettings.WBalance[(int)Slot];
    public float Range => PropSettings.WRange[(int)Slot];
    public float Speed => PropSettings.WSpeed[(int)Slot];
    public bool Knockdown => kind == PropKind.Hammer;   // búa: trúng là ngã
    int Slot => kind == PropKind.Chair ? 0 : kind == PropKind.Kendo ? 1 : kind == PropKind.Hammer ? 2 : 3;

    // chỗ cầm lấy từ Blender (wpn_*.py: WPN_HANDS), đổi trục (x, z, y)
    public static readonly WeaponDef Chair = new WeaponDef { kind = PropKind.Chair, name = "ghế", anim = "WpnChair", handL = new Vector3(-0.205f, 0.08f, 0f), handR = new Vector3(0.205f, 0.08f, 0f) };
    public static readonly WeaponDef Kendo = new WeaponDef { kind = PropKind.Kendo, name = "kiếm kendo", anim = "WpnKendo", handL = new Vector3(0f, 0.05f, 0f), handR = new Vector3(0f, 0.19f, 0f) };
    public static readonly WeaponDef Hammer = new WeaponDef { kind = PropKind.Hammer, name = "búa", anim = "WpnHammer", handL = new Vector3(0f, 0.08f, 0f), handR = new Vector3(0f, 0.38f, 0f) };
    public static readonly WeaponDef Lid = new WeaponDef { kind = PropKind.Lid, name = "nắp thùng", anim = "WpnLid", handL = new Vector3(0.27f, 0.015f, 0f), handR = new Vector3(0.27f, 0.015f, 0f), twoHands = false };

    public static WeaponDef For(PropKind k)
    {
        switch (k)
        {
            case PropKind.Chair: return Chair;
            case PropKind.Kendo: return Kendo;
            case PropKind.Hammer: return Hammer;
            case PropKind.Lid: return Lid;
            default: return null;
        }
    }
}
