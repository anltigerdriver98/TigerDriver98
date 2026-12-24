using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

// u36 (15/12/2026): ĐỒ VẬT trong trận.
//   Ghế (weapon): X+Z nhặt / thả, A (hoặc S+A, chạy+A) = vung ghế. Không móp, không hỏng.
//   Bàn (furniture): luôn mở. X+Z khiêng / đặt. Có máu riêng, hết máu thì SẬP rồi mờ dần và biến mất.
// Mô hình ghế / bàn dựng bằng khối cơ bản trong code (giống võ đài). Số liệu chỉnh trong StreamingAssets/PropSettings.txt.
// u42 (20/12): đồ vật đợt 2 (mô hình Blender, xem PropAssets.cs). Ghế = GHẾ GẬP (bỏ ghế mở). Chỉ THÊM loại mới vào cuối.
//   Weapon: Chair (ghế gập), Kendo, Hammer (búa), Lid (nắp thùng).
//   Furniture: Table (bàn gỗ - khối trong code, giữ như u36), GlassTable, CommentaryTable (cố định), Steps (bậc thép - chưa khiêng, không vỡ),
//              TrashCan (khiêng tạm bằng tư thế khiêng bàn), Ladder (đặt sẵn làm vật cản - chưa leo / khiêng).
public enum PropKind { Chair, Table, Kendo, Hammer, Lid, GlassTable, CommentaryTable, Steps, TrashCan, Ladder }

public class Prop : MonoBehaviour
{
    // ----- kích thước -----
    public const float TableHalfLen = 0.9f, TableHalfWid = 0.375f, TableHeight = 0.8f;
    public static readonly Vector3 ChairHandleL = new Vector3(-0.19f, 0.87f, -0.2f);   // 2 góc trên lưng ghế (chỗ cầm)
    public static readonly Vector3 ChairHandleR = new Vector3(0.19f, 0.87f, -0.2f);
    public static readonly Vector3 ChairHandleMid = new Vector3(0f, 0.87f, -0.2f);
    public static readonly Vector3 TableHandleL = new Vector3(-0.35f, 0.78f, -0.375f); // mép bàn gần người khiêng
    public static readonly Vector3 TableHandleR = new Vector3(0.35f, 0.78f, -0.375f);

    public PropKind kind;
    public float hp, maxHp;
    public bool broken;
    public int zone = 2;                       // 0 trong đài, 1 apron, 2 sàn ngoài
    [System.NonSerialized] public Wrestler holder;

    Transform halfL, halfR;
    readonly List<Transform> legs = new List<Transform>();
    Coroutine settle;

    // ----- u42: phân loại -----
    public bool IsWeapon => kind == PropKind.Chair || kind == PropKind.Kendo || kind == PropKind.Hammer || kind == PropKind.Lid;
    public bool IsTable => kind == PropKind.Table || kind == PropKind.GlassTable || kind == PropKind.CommentaryTable;   // dùng như bàn: trèo, đặt người lên, sập
    public bool Carryable => kind == PropKind.Table || kind == PropKind.GlassTable || kind == PropKind.TrashCan;        // khiêng được (X+Z)
    public bool Throwable => kind == PropKind.Table || kind == PropKind.GlassTable;                                     // khiêng + Z: ném qua dây (u37)
    public WeaponDef Weapon => WeaponDef.For(kind);
    public string DisplayName => Names[(int)kind];
    public static readonly string[] Names = { "ghế", "bàn gỗ", "kiếm kendo", "búa", "nắp thùng", "bàn kính", "bàn bình luận", "bậc thép", "thùng rác", "thang" };
    // kích thước mặt trên / hình hộp chắn đường (nửa dài theo X, nửa rộng theo Z, cao)
    public float HalfLen => kind == PropKind.GlassTable ? 0.8f : kind == PropKind.CommentaryTable ? 1.1f : kind == PropKind.Steps ? 0.46f : kind == PropKind.TrashCan ? 0.35f : kind == PropKind.Ladder ? 0.37f : TableHalfLen;
    public float HalfWid => kind == PropKind.GlassTable ? 0.4f : kind == PropKind.CommentaryTable ? 0.36f : kind == PropKind.Steps ? 0.4f : kind == PropKind.TrashCan ? 0.26f : kind == PropKind.Ladder ? 0.77f : TableHalfWid;
    public float Height => kind == PropKind.GlassTable ? 0.77f : kind == PropKind.CommentaryTable ? 0.8f : kind == PropKind.Steps ? 0.53f : kind == PropKind.TrashCan ? 0.55f : kind == PropKind.Ladder ? 2.45f : TableHeight;
    public float TopY => transform.position.y + Height;
    public Vector3 HandLWorld => transform.TransformPoint(HandLocal(false));
    public Vector3 HandRWorld => transform.TransformPoint(HandLocal(true));
    public bool HasLeftHand => !(kind == PropKind.Lid);
    Vector3 HandLocal(bool right)
    {
        var w = Weapon;
        if (w != null) return right ? w.handR : w.handL;
        if (kind == PropKind.TrashCan) return new Vector3(right ? 0.33f : -0.33f, 0.3f, -0.05f);   // ôm 2 đầu thùng nằm ngang
        return new Vector3(right ? 0.35f : -0.35f, Height - 0.02f, -HalfWid);                       // mép bàn gần người khiêng
    }
    public bool Standing => IsTable && !broken && holder == null;   // bàn đang đặt dưới sàn (chắn đường, trèo được)
    public bool Blocking => !IsWeapon && !broken && holder == null; // u42: furniture đang đặt = chắn đường

    // ---------- Dựng hình ----------
    public static Prop Create(PropKind k, Transform parent)
    {
        var go = new GameObject(k.ToString());
        go.transform.SetParent(parent, false);
        var p = go.AddComponent<Prop>();
        p.kind = k;
        if (k == PropKind.Table) p.BuildTable();   // bàn gỗ: giữ khối trong code (người dùng chốt 20/12)
        else
        {
            // u42: mô hình Blender (Resources/Props); thiếu file thì ghế dùng khối cũ, món khác dùng hộp xám tạm
            string mesh = k == PropKind.Chair ? "FoldedChair" : k == PropKind.Kendo ? "KendoStick" : k == PropKind.Hammer ? "SledgeHammer" : k == PropKind.Lid ? "TrashLid" : k == PropKind.Steps ? "SteelSteps" : k.ToString();   // u48: sửa tên file bậc thép (trước đây không khớp nên hiện hộp xám)
            if (PropMesh.Build(mesh, go.transform) == null)
            {
                if (k == PropKind.Chair) p.BuildChair();
                else Gfx.Prim(PrimitiveType.Cube, go.transform, new Vector3(0f, p.Height * 0.5f, 0f), new Vector3(p.HalfLen * 2f, p.Height, p.HalfWid * 2f), Color.gray, "Missing");
            }
        }
        return p;
    }

    void BuildChair()
    {
        Color metal = new Color(0.55f, 0.56f, 0.6f), dark = new Color(0.25f, 0.25f, 0.28f);
        var t = transform;
        Gfx.Prim(PrimitiveType.Cube, t, new Vector3(0f, 0.45f, 0f), new Vector3(0.42f, 0.035f, 0.40f), metal, "Seat");
        var back = Gfx.Prim(PrimitiveType.Cube, t, new Vector3(0f, 0.73f, -0.2f), new Vector3(0.40f, 0.26f, 0.03f), metal, "Back");
        back.transform.localRotation = Quaternion.Euler(-6f, 0f, 0f);
        for (int s = -1; s <= 1; s += 2)
        {
            Gfx.Prim(PrimitiveType.Cube, t, new Vector3(s * 0.19f, 0.44f, -0.2f), new Vector3(0.03f, 0.88f, 0.03f), dark, "BackLeg");
            Gfx.Prim(PrimitiveType.Cube, t, new Vector3(s * 0.19f, 0.225f, 0.18f), new Vector3(0.03f, 0.45f, 0.03f), dark, "FrontLeg");
            Gfx.Prim(PrimitiveType.Cube, t, new Vector3(s * 0.19f, 0.1f, -0.01f), new Vector3(0.02f, 0.02f, 0.38f), dark, "Bar");
        }
    }

    void BuildTable()
    {
        Color wood = new Color(0.38f, 0.26f, 0.15f), metal = new Color(0.3f, 0.3f, 0.33f);
        var t = transform;
        // mặt bàn = 2 nửa, mỗi nửa xoay quanh mép ngoài (lúc sập: giữa bàn gãy xuống)
        halfL = new GameObject("HalfL").transform; halfL.SetParent(t, false); halfL.localPosition = new Vector3(-TableHalfLen, TableHeight - 0.025f, 0f);
        halfR = new GameObject("HalfR").transform; halfR.SetParent(t, false); halfR.localPosition = new Vector3(TableHalfLen, TableHeight - 0.025f, 0f);
        Gfx.Prim(PrimitiveType.Cube, halfL, new Vector3(TableHalfLen * 0.5f, 0f, 0f), new Vector3(TableHalfLen, 0.05f, TableHalfWid * 2f), wood, "Top");
        Gfx.Prim(PrimitiveType.Cube, halfR, new Vector3(-TableHalfLen * 0.5f, 0f, 0f), new Vector3(TableHalfLen, 0.05f, TableHalfWid * 2f), wood, "Top");
        Gfx.Prim(PrimitiveType.Cube, halfL, new Vector3(TableHalfLen * 0.5f, -0.04f, 0f), new Vector3(TableHalfLen, 0.03f, TableHalfWid * 2f + 0.02f), metal, "Rim");
        Gfx.Prim(PrimitiveType.Cube, halfR, new Vector3(-TableHalfLen * 0.5f, -0.04f, 0f), new Vector3(TableHalfLen, 0.03f, TableHalfWid * 2f + 0.02f), metal, "Rim");
        for (int sx = -1; sx <= 1; sx += 2)
        {
            // chân gấp kiểu chữ U ở mỗi đầu bàn
            var leg = new GameObject("Leg").transform;
            leg.SetParent(t, false);
            leg.localPosition = new Vector3(sx * (TableHalfLen - 0.15f), TableHeight - 0.06f, 0f);
            for (int sz = -1; sz <= 1; sz += 2)
                Gfx.Prim(PrimitiveType.Cube, leg, new Vector3(0f, -0.37f, sz * (TableHalfWid - 0.06f)), new Vector3(0.035f, 0.74f, 0.035f), metal, "Post");
            Gfx.Prim(PrimitiveType.Cube, leg, new Vector3(0f, -0.62f, 0f), new Vector3(0.03f, 0.03f, TableHalfWid * 2f - 0.12f), metal, "Bar");
            legs.Add(leg);
        }
    }

    // ---------- Hình học bàn ----------
    Vector3 Local(Vector3 p) { return transform.InverseTransformPoint(p); }

    // khoảng cách (ngang) từ điểm tới hình chữ nhật mặt bàn; 0 nếu ở trên bàn
    public float EdgeDist(Vector3 p)
    {
        Vector3 l = Local(p);
        float dx = Mathf.Max(0f, Mathf.Abs(l.x) - HalfLen), dz = Mathf.Max(0f, Mathf.Abs(l.z) - HalfWid);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    public bool InsideTop(Vector3 p, float inset)
    {
        Vector3 l = Local(p);
        return Mathf.Abs(l.x) <= HalfLen - inset && Mathf.Abs(l.z) <= HalfWid - inset;
    }

    // kéo điểm vào trong mặt bàn (inset > 0 = lùi vào trong, < 0 = cho phép ra ngoài mép)
    public Vector3 ClampTop(Vector3 p, float inset)
    {
        Vector3 l = Local(p);
        float hx = Mathf.Max(0.05f, HalfLen - inset), hz = Mathf.Max(0.05f, HalfWid - inset);
        l.x = Mathf.Clamp(l.x, -hx, hx);
        l.z = Mathf.Clamp(l.z, -hz, hz);
        l.y = Height;
        return transform.TransformPoint(l);
    }

    // đẩy người đứng dưới sàn ra khỏi chân bàn (bàn chắn đường)
    public bool PushOut(ref Vector3 p, float radius)
    {
        Vector3 l = Local(p);
        float hx = HalfLen + radius, hz = HalfWid + radius;
        if (Mathf.Abs(l.x) >= hx || Mathf.Abs(l.z) >= hz) return false;
        float px = hx - Mathf.Abs(l.x), pz = hz - Mathf.Abs(l.z);
        if (px < pz) l.x = (l.x >= 0f ? 1f : -1f) * hx;
        else l.z = (l.z >= 0f ? 1f : -1f) * hz;
        float y = p.y;
        p = transform.TransformPoint(l);
        p.y = y;
        return true;
    }

    // Hướng ra khỏi bàn ngắn nhất (từ một điểm trên bàn)
    public Vector3 OutDir(Vector3 p)
    {
        Vector3 l = Local(p);
        float px = HalfLen - Mathf.Abs(l.x), pz = HalfWid - Mathf.Abs(l.z);
        Vector3 d = px < pz ? new Vector3(l.x >= 0f ? 1f : -1f, 0f, 0f) : new Vector3(0f, 0f, l.z >= 0f ? 1f : -1f);
        return transform.TransformDirection(d);
    }

    // ---------- Cầm / thả ----------
    public void SetHeld(Wrestler w)
    {
        if (settle != null) { StopCoroutine(settle); settle = null; }
        holder = w;
    }

    // Thả xuống: bay tới tư thế nằm / đứng dưới sàn trong time giây
    public void Release(Vector3 pos, Quaternion rot, int z, float time)
    {
        holder = null;
        zone = z;
        if (settle != null) StopCoroutine(settle);
        if (time <= 0.01f) { transform.SetPositionAndRotation(pos, rot); settle = null; return; }
        settle = StartCoroutine(SettleTo(pos, rot, time));
    }

    IEnumerator SettleTo(Vector3 pos, Quaternion rot, float time)
    {
        Vector3 a = transform.position; Quaternion ra = transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / time)
        {
            float k = t * t;
            Vector3 q = Vector3.Lerp(a, pos, t);
            q.y = Mathf.Lerp(a.y, pos.y, k);
            transform.SetPositionAndRotation(q, Quaternion.Slerp(ra, rot, t));
            yield return null;
        }
        transform.SetPositionAndRotation(pos, rot);
        settle = null;
        if (holder == null) Sfx.Hit();
    }

    // ---------- Máu bàn ----------
    public void Damage(float d, string why)
    {
        if (!IsTable || broken || d <= 0f) return;   // bậc thép / thùng / thang: không vỡ
        hp = Mathf.Max(0f, hp - d);
        Debug.Log("[Bàn] " + why + ": -" + d.ToString("0") + " máu bàn, còn " + Mathf.CeilToInt(hp) + "/" + Mathf.CeilToInt(maxHp));
        if (hp <= 0.01f) Break();
        else MatchManager.Popup("BÀN: " + Mathf.CeilToInt(hp) + " / " + Mathf.CeilToInt(maxHp));
    }

    public void Break()
    {
        if (broken) return;
        broken = true;
        var mm = MatchManager.Instance;
        if (mm != null)
            foreach (var f in mm.Fighters)
                if (f != null && f.onTable == this) f.OnTableBroken();
        MatchManager.Big(kind == PropKind.GlassTable ? "KÍNH VỠ!" : "BÀN SẬP!");
        Sfx.Slam();
        CameraRig.Shake(kind == PropKind.GlassTable ? 0.7f : 0.5f);
        Crowd.Excite();
        // u52: cảnh vỡ làm trong Blender (PropBreak.cs); thiếu file thì sập kiểu cũ
        string bn = kind == PropKind.Table ? "BreakTable" : kind == PropKind.GlassTable ? "BreakGlassTable" : kind == PropKind.CommentaryTable ? "BreakCommentaryTable" : null;
        if (PropBreak.Has(bn)) { StartCoroutine(BreakPiecesRoutine(bn)); return; }
        StartCoroutine(halfL != null ? CollapseRoutine() : SinkFadeRoutine());
    }

    IEnumerator BreakPiecesRoutine(string file)
    {
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        var b = PropBreak.Spawn(file, transform, false);
        while (b != null && !b.Done) yield return null;
        yield return new WaitForSeconds(Tune.TableBrokenStay);
        yield return FadeOutAndRemove();
    }

    IEnumerator CollapseRoutine()
    {
        // 1. giữa bàn gãy xuống, chân bàn bẹp ra
        Vector3 lA = halfL.localPosition, rA = halfR.localPosition;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            halfL.localRotation = Quaternion.Euler(0f, 0f, -38f * k);
            halfR.localRotation = Quaternion.Euler(0f, 0f, 38f * k);
            halfL.localPosition = new Vector3(lA.x, Mathf.Lerp(lA.y, 0.42f, k), lA.z);
            halfR.localPosition = new Vector3(rA.x, Mathf.Lerp(rA.y, 0.42f, k), rA.z);
            for (int i = 0; i < legs.Count; i++)
            {
                float s = i == 0 ? 1f : -1f;
                legs[i].localRotation = Quaternion.Euler(0f, 0f, s * 75f * k);
                legs[i].localPosition = new Vector3(legs[i].localPosition.x, Mathf.Lerp(TableHeight - 0.06f, 0.12f, k), 0f);
            }
            yield return null;
        }
        // 2. nằm yên một lúc rồi mờ dần, biến mất
        yield return new WaitForSeconds(Tune.TableBrokenStay);
        yield return FadeOutAndRemove();
    }

    // u42: mô hình Blender (bàn kính, bàn bình luận) sập: nghiêng + lún xuống, kính biến mất ngay, rồi mờ dần
    IEnumerator SinkFadeRoutine()
    {
        var rs = GetComponentsInChildren<Renderer>();
        if (kind == PropKind.GlassTable)
            foreach (var r in rs)
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].HasProperty("_BaseColor") && ms[i].GetColor("_BaseColor").a < 0.99f) ms[i] = null;
                r.sharedMaterials = ms;   // mặt kính vỡ: bỏ vật liệu kính (không vẽ nữa)
            }
        Quaternion r0 = transform.rotation; Vector3 p0 = transform.position;
        float tilt = Random.value < 0.5f ? -12f : 12f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            transform.SetPositionAndRotation(p0 + Vector3.down * 0.25f * k, r0 * Quaternion.Euler(0f, 0f, tilt * k));
            yield return null;
        }
        yield return new WaitForSeconds(Tune.TableBrokenStay);
        yield return FadeOutAndRemove();
    }

    IEnumerator FadeOutAndRemove()
    {
        var mats = new List<Material>();
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            var src = r.sharedMaterials;
            var inst = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                if (src[i] == null) continue;
                inst[i] = new Material(src[i]);
                MakeTransparent(inst[i]);
                mats.Add(inst[i]);
            }
            r.sharedMaterials = inst;
        }
        var a0 = new List<float>();
        foreach (var m in mats) a0.Add(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").a : m.color.a);
        Vector3 p0 = transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Tune.TableFadeTime)
        {
            for (int i = 0; i < mats.Count; i++) SetAlpha(mats[i], a0[i] * (1f - t));
            transform.position = p0 + Vector3.down * 0.08f * t;
            yield return null;
        }
        foreach (var m in mats) Destroy(m);
        PropManager.All.Remove(this);
        Destroy(gameObject);
    }

    public static void MakeTransparentMat(Material m) { MakeTransparent(m); }

    static void MakeTransparent(Material m)
    {
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.Transparent;
    }

    static void SetAlpha(Material m, float a)
    {
        Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
        c.a = Mathf.Clamp01(a);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        m.color = c;
    }
}

// Quản lý đồ vật của trận: đặt sẵn ngoài đài trước mỗi fall, tìm đồ gần nhất, bàn chắn đường.
public static class PropManager
{
    public static readonly List<Prop> All = new List<Prop>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }   // u54
    static Transform root;
    const float LaneR = 5.9f;   // u55: đồ đặt sẵn: gần đài (trong Hell in a Cell cũng với tới). Sàn ngoài giờ rộng 5.15 -> 8.6

    public static void Clear()
    {
        foreach (var p in All) if (p != null) Object.Destroy(p.gameObject);
        All.Clear();
    }

    // Đầu mỗi fall: xoá đồ cũ, đặt lại đồ vật theo tab ARENA (u42: mọi loại). Thứ tự cạnh: 0 trước mặt camera (-z), 1 phải (+x), 2 trái (-x), 3 sau (+z)
    static readonly List<Vector2>[] occ = { new List<Vector2>(), new List<Vector2>(), new List<Vector2>(), new List<Vector2>() };
    const float AlongLim = 4.8f;
    static bool FreeAt(int side, float along, float half)
    {
        if (Mathf.Abs(along) + half > AlongLim) return false;
        foreach (var o in occ[side]) if (along + half > o.x && along - half < o.y) return false;
        return true;
    }
    static void Reserve(int side, float along, float half) { occ[side].Add(new Vector2(along - half - 0.15f, along + half + 0.15f)); }
    static readonly float[] AlongTry = { 2.0f, -2.0f, 0f, 3.4f, -3.4f, 1.0f, -1.0f, 2.8f, -2.8f, 4.0f, -4.0f };
    static bool FindSpot(float half, int start, out int side, out float along)
    {
        for (int pass = 0; pass < 4; pass++)
        {
            int sd = (start + pass) % 4;
            foreach (float a in AlongTry)
                if (FreeAt(sd, a, half)) { side = sd; along = a; Reserve(sd, a, half); return true; }
        }
        side = start; along = 0f;
        return false;
    }

    public static void Spawn()
    {
        Clear();
        PropSettings.Load();
        if (root == null) root = new GameObject("Props").transform;
        foreach (var o in occ) o.Clear();
        Cage.Setup();   // u47: lồng theo tab ARENA
        var log = new StringBuilder();
        // 1. bàn bình luận: cố định. u47 (arena mới): lối đi bên phải (+x) cạnh chỗ ramp vào; arena cũ: lối đi phía sau đài (+z). Tấm che đen quay vào đài
        for (int i = 0; i < MatchRules.CountOf(PropKind.CommentaryTable); i++)
        {
            var t = Prop.Create(PropKind.CommentaryTable, root);
            t.maxHp = t.hp = PropSettings.HpFor(t.kind);
            int cs = ArenaLayout.Loaded ? 1 : 3; float ca = ArenaLayout.Loaded ? Tune.CommentaryAlong : 0f;
            t.transform.SetPositionAndRotation(LanePoint(cs, ca), Quaternion.LookRotation(SideNormal(cs)));
            t.zone = 2;
            Reserve(cs, ca, t.HalfLen);
            All.Add(t);
        }
        // 2. bậc thép: u47: 2 cái đầu ở GIỮA 2 cạnh có lối vào (±x), thêm thì ở gần góc. Bậc cao quay vào đài
        int[] stSide = { 1, 2, 0, 3 }; float[] stAlong = { 0f, 0f, 3.6f, -3.6f };
        for (int i = 0; i < MatchRules.CountOf(PropKind.Steps) && i < 4; i++)
        {
            var t = Prop.Create(PropKind.Steps, root);
            Vector3 n = SideNormal(stSide[i]);
            Vector3 lp = LanePoint(stSide[i], stAlong[i]);
            Vector3 pos = n.x != 0f ? new Vector3(n.x * StepsR, 0f, lp.z) : new Vector3(lp.x, 0f, n.z * StepsR);
            t.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-n));
            t.zone = 2;
            Reserve(stSide[i], stAlong[i], t.HalfLen);
            All.Add(t);
        }
        // 3. bàn gỗ / bàn kính / thùng rác / thang: đặt dọc lối đi
        PropKind[] fk = { PropKind.Table, PropKind.GlassTable, PropKind.TrashCan, PropKind.Ladder };
        int sideStart = 0;
        foreach (var k in fk)
            for (int i = 0; i < MatchRules.CountOf(k); i++)
            {
                if (k == PropKind.GlassTable && i == 0 && ArenaLayout.Loaded)   // u47: bàn kính đầu tiên đặt sát lan can ban công (lối vào cầu thang)
                {
                    var g = Prop.Create(k, root);
                    g.maxHp = g.hp = PropSettings.HpFor(k);
                    Vector3 gp = Tune.BalconyTableSpot; gp.y = ArenaLayout.GroundAt(gp);
                    g.transform.SetPositionAndRotation(gp, Quaternion.LookRotation(Vector3.right));
                    g.zone = 2;
                    All.Add(g);
                    continue;
                }
                var t = Prop.Create(k, root);
                if (t.IsTable) t.maxHp = t.hp = PropSettings.HpFor(k);
                float half = k == PropKind.Ladder ? t.HalfWid : t.HalfLen;   // thang: chiều dài chân (Z) dọc lối đi
                if (!FindSpot(half, sideStart, out int sd, out float al)) { Object.Destroy(t.gameObject); continue; }
                sideStart = (sd + 1) % 4;
                Vector3 p = LanePoint(sd, al);
                Quaternion r = LaneRot(p);
                if (k == PropKind.Ladder) r = r * Quaternion.Euler(0f, 90f, 0f);
                t.transform.SetPositionAndRotation(p, r);
                t.zone = 2;
                All.Add(t);
            }
        // 4. vũ khí: nằm / đứng dọc lối đi, chỗ trống
        foreach (var k in MatchRules.WeaponKinds)
            for (int i = 0; i < MatchRules.CountOf(k); i++)
            {
                var c = Prop.Create(k, root);
                if (!FindSpot(0.3f, sideStart, out int sd, out float al)) { Object.Destroy(c.gameObject); continue; }
                sideStart = (sd + 1) % 4;
                Vector3 p = LanePoint(sd, al);
                Vector3 n = SideNormal(sd);
                Vector3 lane = n.x != 0f ? Vector3.forward : Vector3.right;
                c.transform.SetPositionAndRotation(p + Vector3.up * RestLift(k), RestRot(k, -n, lane));
                c.zone = 2;
                All.Add(c);
            }
        int total = All.Count;
        if (total > 0)
        {
            foreach (var k in System.Enum.GetValues(typeof(PropKind)))
            {
                int n = 0;
                foreach (var o in All) if (o.kind == (PropKind)k) n++;
                if (n > 0) log.Append(n).Append(' ').Append(Prop.Names[(int)k]).Append(", ");
            }
            Debug.Log("[Đồ vật] Đặt ngoài đài: " + log.ToString().TrimEnd(' ', ','));
        }
    }

    const float StepsR = 4.87f + 0.4f;   // tâm bậc thép: mép apron 4.87 + nửa chiều sâu 0.4

    // u42: tư thế vũ khí nằm dưới sàn. Ghế gập đứng dựng (mặt quay vào đài); kendo / búa nằm dọc lối đi; nắp nằm ngửa.
    public static Quaternion RestRot(PropKind k, Vector3 face, Vector3 lane)
    {
        if (k == PropKind.Kendo || k == PropKind.Hammer) return Quaternion.LookRotation(lane) * Quaternion.Euler(90f, 0f, 0f);
        if (k == PropKind.Lid) return Quaternion.LookRotation(lane);
        return Quaternion.LookRotation(face);
    }
    public static float RestLift(PropKind k) => k == PropKind.Kendo ? 0.017f : k == PropKind.Hammer ? 0.045f : 0f;

    static float TableAlong(int side) { return side % 2 == 0 ? 2.0f : -2.0f; }
    static Vector3 SideNormal(int side)
    {
        switch (side)
        {
            case 0: return Vector3.back;
            case 1: return Vector3.right;
            case 2: return Vector3.left;
            default: return Vector3.forward;
        }
    }
    static Vector3 LanePoint(int side, float along)
    {
        Vector3 n = SideNormal(side);
        return n.x != 0f ? new Vector3(n.x * LaneR, 0f, along) : new Vector3(along, 0f, n.z * LaneR);
    }

    // Đặt bàn vào lối đi ngoài đài, chiều dài bàn dọc theo lối đi
    public static void PlaceTable(Prop t, Vector3 want)
    {
        t.transform.SetPositionAndRotation(LaneSnap(want), LaneRot(want));
        t.zone = 2;
    }
    // u37: chỗ đặt bàn trong đài (kẹp vào trong dây, tránh góc). Trục dài của bàn song song với dây gần nhất.
    public static Vector3 RingSpot(Vector3 p)
    {
        float limN = Wrestler.RingHalf - Tune.RingTableEdge, limA = Wrestler.RingHalf - Prop.TableHalfLen - 0.3f;
        bool xs = Mathf.Abs(p.x) >= Mathf.Abs(p.z);
        if (xs) { p.x = Mathf.Clamp(p.x, -limN, limN); p.z = Mathf.Clamp(p.z, -limA, limA); }
        else { p.z = Mathf.Clamp(p.z, -limN, limN); p.x = Mathf.Clamp(p.x, -limA, limA); }
        p.y = Wrestler.GroundY;
        return p;
    }
    public static Vector3 LaneSnap(Vector3 p, bool outCell = false)
    {
        bool xs = Mathf.Abs(p.x) >= Mathf.Abs(p.z);
        // u55: sàn rộng nên bàn nằm đúng chỗ đặt (không hút về giữa lối đi), chỉ kẹp cho khỏi đè mép đài / rào / vách Hell in a Cell
        bool hiac = Cage.Type == Cage.Hiac;
        float r0 = hiac && outCell ? Cage.HiacE + 0.5f : LaneR - 0.15f, r1 = hiac && !outCell ? Cage.HiacE - 0.55f : Wrestler.FloorMax - 0.1f;
        float lim = r1 - Prop.TableHalfLen + 0.3f, r = Mathf.Clamp(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)), r0, r1);
        if (xs) return new Vector3(Mathf.Sign(p.x == 0f ? 1f : p.x) * r, 0f, Mathf.Clamp(p.z, -lim, lim));
        return new Vector3(Mathf.Clamp(p.x, -lim, lim), 0f, Mathf.Sign(p.z == 0f ? 1f : p.z) * r);
    }
    public static Quaternion LaneRot(Vector3 p)
    {
        // trục dài của bàn (local X) dọc theo lối đi
        return Mathf.Abs(p.x) >= Mathf.Abs(p.z) ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
    }

    public static bool Occupied(Prop t)
    {
        var mm = MatchManager.Instance;
        if (mm == null) return false;
        foreach (var f in mm.Fighters) if (f != null && f.onTable == t) return true;
        return false;
    }

    // Đồ nhặt được gần nhất (cùng khu vực). Ghế: tính tới tâm ghế; bàn: tính tới mép bàn.
    public static Prop NearestPickup(Wrestler w, int zone)
    {
        Prop best = null; float bd = 1e9f;
        Vector3 p = w.transform.position;
        foreach (var o in All)
        {
            if (o == null || o.broken || o.holder != null) continue;
            if (!o.IsWeapon && !o.Carryable) continue;   // u42: bàn bình luận, bậc thép, thang: không nhặt được
            float d;
            if (o.Carryable)
            {
                if (o.zone != zone || zone == 1 || Occupied(o)) continue;   // u37: bàn trong đài nhặt được khi đứng trong đài
                d = o.EdgeDist(p);
                if (d > Tune.TablePickRange) continue;
            }
            else
            {
                if (o.zone != zone) continue;
                Vector3 dd = o.transform.position - p; dd.y = 0f;
                d = dd.magnitude;
                if (d > Tune.ChairPickRange) continue;
            }
            if (d < bd) { bd = d; best = o; }
        }
        return best;
    }

    // Bàn đang đặt gần nhất (khoảng cách tới mép bàn <= maxEdge)
    public static Prop NearestTable(Vector3 p, float maxEdge, Prop except = null, int zone = -1)
    {
        Prop best = null; float bd = 1e9f;
        foreach (var o in All)
        {
            if (o == null || o == except || !o.Standing || (zone >= 0 && o.zone != zone)) continue;   // u37: zone = chỉ bàn cùng khu (0 trong đài, 2 sàn ngoài)
            float d = o.EdgeDist(p);
            if (d <= maxEdge && d < bd) { bd = d; best = o; }
        }
        return best;
    }

    // Bàn ngay dưới một điểm (người bị quật rơi trúng bàn)
    public static Prop TableAt(Vector3 p, float margin, int zone = -1)
    {
        foreach (var o in All)
            if (o != null && o.Standing && (zone < 0 || o.zone == zone) && o.InsideTop(p, -margin)) return o;
        return null;
    }

    // u42: bậc thép gần nhất ở sàn ngoài (khoảng cách tới mép hình hộp)
    public static Prop NearestSteps(Vector3 p, float maxEdge)
    {
        Prop best = null; float bd = maxEdge;
        foreach (var o in All)
        {
            if (o == null || o.kind != PropKind.Steps || o.holder != null || o.zone != 2) continue;
            float d = o.EdgeDist(p);
            if (d <= bd) { bd = d; best = o; }
        }
        return best;
    }

    // u42: vũ khí gần nhất (ghế gập, kendo, búa, nắp thùng)
    public static Prop NearestWeapon(Vector3 p, int zone, float maxDist)
    {
        Prop best = null; float bd = maxDist;
        foreach (var o in All)
        {
            if (o == null || !o.IsWeapon || o.holder != null || o.zone != zone) continue;
            Vector3 d = o.transform.position - p; d.y = 0f;
            if (d.magnitude < bd) { bd = d.magnitude; best = o; }
        }
        return best;
    }

    // Người đứng dưới sàn không đi xuyên qua bàn
    public static void PushOut(Wrestler w)
    {
        if (All.Count == 0) return;
        Vector3 p = w.transform.position;
        bool moved = false;
        int z = w.ZoneNow;
        foreach (var o in All)
            if (o != null && o.Blocking && o.zone == z && o.PushOut(ref p, 0.3f)) moved = true;   // u37: chỉ đồ cùng khu; u42: mọi furniture
        if (moved) w.transform.position = p;
    }
}

// Số liệu đồ vật: file StreamingAssets/PropSettings.txt (dạng "Tên = số"). Thiếu file thì tự tạo.
public static class PropSettings
{
    public const string FileName = "PropSettings.txt";
    public static string FilePath => Path.Combine(Application.streamingAssetsPath, FileName);

    // u42: vũ khí theo thứ tự 0 ghế gập, 1 kendo, 2 búa, 3 nắp thùng
    public static readonly float[] WDamage = { 14f, 6f, 22f, 5f };      // sát thương gốc (x Sức mạnh/50)
    public static readonly float[] WBalance = { 90f, 40f, 200f, 30f };  // Thăng bằng tụt thêm khi trúng
    public static readonly float[] WRange = { 1.7f, 1.9f, 1.6f, 1.3f }; // tầm vung (m)
    public static readonly float[] WSpeed = { 1f, 1.25f, 0.85f, 1.2f }; // tốc độ phát hoạt ảnh vung (x)
    public static float ChairDamage { get => WDamage[0]; set => WDamage[0] = value; }
    public static float ChairBalance { get => WBalance[0]; set => WBalance[0] = value; }
    public static float ChairRange { get => WRange[0]; set => WRange[0] = value; }
    public static float ChairCarrySpeed = 0.9f;   // tốc độ đi khi cầm vũ khí (x)
    public static float TableHp = 12f;   // u49: 60 -> 12 (1 đòn vật là vỡ)
    public static float TableBonus = 0.5f;        // người dính đòn trên bàn mất thêm 50% sát thương
    public static float TableFallDmg = 10f;       // đứng trên bàn bị đánh ngã / bị kéo chân: bàn mất máu
    public static float TableHighMult = 3f;       // nhảy từ trên cao (góc đài / apron / bàn khác) xuống người nằm trên bàn: bàn mất máu x3
    public static float TableCarrySpeed = 0.6f;
    public static float TablePullDmg = 6f;        // bị kéo chân ngã khỏi bàn: người mất máu
    public static float GlassHp = 6f, GlassBonus = 1f;   // u49: 15 -> 6   // u42: bàn kính ít máu, người nằm trên mất thêm 100%
    public static float CommentaryHp = 30f;   // u49: 150 -> 30              // u42: bàn bình luận nhiều máu
    public static float TrashCarrySpeed = 0.75f;          // u42: khiêng thùng rác

    public static float BonusFor(Prop t) => t != null && t.kind == PropKind.GlassTable ? GlassBonus : TableBonus;
    public static float HpFor(PropKind k) => k == PropKind.GlassTable ? GlassHp : k == PropKind.CommentaryTable ? CommentaryHp : TableHp;

    static readonly string[][] Keys =
    {
        new[] { "Ghế - sát thương", "sát thương gốc, nhân Sức mạnh/50 (u42: ghế gập)" },
        new[] { "Ghế - Thăng bằng tụt", "trúng: Thăng bằng tụt thêm (ngoài phần tụt theo sát thương); hết Thăng bằng thì ngã" },
        new[] { "Ghế - tầm vung (m)", "" },
        new[] { "Ghế - tốc độ đi khi cầm (x)", "1 = như thường (dùng cho mọi vũ khí)" },
        new[] { "Bàn - máu", "hết máu thì bàn sập rồi mờ dần" },
        new[] { "Bàn - thêm sát thương (%)", "người dính đòn trên bàn mất thêm % sát thương" },
        new[] { "Bàn - ngã khỏi bàn: bàn mất máu", "đứng trên bàn bị đánh ngã / bị kéo chân" },
        new[] { "Bàn - nhảy từ trên cao: bàn mất máu (x)", "nhảy từ góc đài / apron / bàn khác xuống người nằm trên bàn" },
        new[] { "Bàn - tốc độ đi khi khiêng (x)", "" },
        new[] { "Bàn - kéo chân: người mất máu", "" },
        // u42
        new[] { "Ghế - tốc độ vung (x)", "u42: tốc độ hoạt ảnh vung (1 = như trong Blender)" },
        new[] { "Kendo - sát thương", "Kendo: nhanh, sát thương nhỏ" },
        new[] { "Kendo - Thăng bằng tụt", "" },
        new[] { "Kendo - tầm vung (m)", "" },
        new[] { "Kendo - tốc độ vung (x)", "" },
        new[] { "Búa - sát thương", "Búa: chậm, trúng là ngã" },
        new[] { "Búa - Thăng bằng tụt", "" },
        new[] { "Búa - tầm vung (m)", "" },
        new[] { "Búa - tốc độ vung (x)", "" },
        new[] { "Nắp thùng - sát thương", "Nắp thùng: nhẹ" },
        new[] { "Nắp thùng - Thăng bằng tụt", "" },
        new[] { "Nắp thùng - tầm vung (m)", "" },
        new[] { "Nắp thùng - tốc độ vung (x)", "" },
        new[] { "Bàn kính - máu", "Bàn kính: ít máu, thường vỡ ngay" },
        new[] { "Bàn kính - thêm sát thương (%)", "người dính đòn trên bàn kính mất thêm % sát thương" },
        new[] { "Bàn bình luận - máu", "Bàn bình luận: cố định ở lối đi, không khiêng được" },
        new[] { "Thùng rác - tốc độ đi khi khiêng (x)", "" },
    };

    static float Get(int i)
    {
        switch (i)
        {
            case 0: return ChairDamage; case 1: return ChairBalance; case 2: return ChairRange; case 3: return ChairCarrySpeed;
            case 4: return TableHp; case 5: return TableBonus * 100f; case 6: return TableFallDmg; case 7: return TableHighMult;
            case 8: return TableCarrySpeed; case 9: return TablePullDmg;
            case 10: return WSpeed[0];
            case 11: case 15: case 19: return WDamage[1 + (i - 11) / 4];
            case 12: case 16: case 20: return WBalance[1 + (i - 12) / 4];
            case 13: case 17: case 21: return WRange[1 + (i - 13) / 4];
            case 14: case 18: case 22: return WSpeed[1 + (i - 14) / 4];
            case 23: return GlassHp; case 24: return GlassBonus * 100f; case 25: return CommentaryHp;
            default: return TrashCarrySpeed;
        }
    }

    static void Set(int i, float v)
    {
        switch (i)
        {
            case 0: ChairDamage = Mathf.Max(0f, v); break;
            case 1: ChairBalance = Mathf.Max(0f, v); break;
            case 2: ChairRange = Mathf.Clamp(v, 0.5f, 4f); break;
            case 3: ChairCarrySpeed = Mathf.Clamp(v, 0.1f, 2f); break;
            case 4: TableHp = Mathf.Max(1f, v); break;
            case 5: TableBonus = Mathf.Max(0f, v) / 100f; break;
            case 6: TableFallDmg = Mathf.Max(0f, v); break;
            case 7: TableHighMult = Mathf.Max(0f, v); break;
            case 8: TableCarrySpeed = Mathf.Clamp(v, 0.1f, 2f); break;
            case 9: TablePullDmg = Mathf.Max(0f, v); break;
            case 10: WSpeed[0] = Mathf.Clamp(v, 0.2f, 3f); break;
            case 11: case 15: case 19: WDamage[1 + (i - 11) / 4] = Mathf.Max(0f, v); break;
            case 12: case 16: case 20: WBalance[1 + (i - 12) / 4] = Mathf.Max(0f, v); break;
            case 13: case 17: case 21: WRange[1 + (i - 13) / 4] = Mathf.Clamp(v, 0.5f, 4f); break;
            case 14: case 18: case 22: WSpeed[1 + (i - 14) / 4] = Mathf.Clamp(v, 0.2f, 3f); break;
            case 23: GlassHp = Mathf.Max(1f, v); break;
            case 24: GlassBonus = Mathf.Max(0f, v) / 100f; break;
            case 25: CommentaryHp = Mathf.Max(1f, v); break;
            default: TrashCarrySpeed = Mathf.Clamp(v, 0.1f, 2f); break;
        }
    }

    public static void Load()
    {
        string path = FilePath;
        try
        {
            if (!File.Exists(path)) { Write(path); return; }
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var found = new bool[Keys.Length];
            foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq).Trim();
                string vs = line.Substring(eq + 1).Trim();
                int hash = vs.IndexOf('#');
                if (hash >= 0) vs = vs.Substring(0, hash).Trim();
                vs = vs.Replace(',', '.');
                if (!float.TryParse(vs, System.Globalization.NumberStyles.Float, ci, out float v)) { Debug.LogWarning("[Đồ vật] PropSettings: không đọc được số ở dòng: " + raw); continue; }
                int idx = -1;
                for (int i = 0; i < Keys.Length; i++) if (string.Equals(Keys[i][0], k, System.StringComparison.OrdinalIgnoreCase)) { idx = i; break; }
                if (idx < 0) { Debug.LogWarning("[Đồ vật] PropSettings: không biết mục \"" + k + "\""); continue; }
                Set(idx, v);
                found[idx] = true;
            }
            // u42: file cũ thiếu mục mới -> ghi lại cả file (giữ số đã đọc)
            if (System.Array.IndexOf(found, false) >= 0) { Write(path); Debug.Log("[Đồ vật] PropSettings.txt: đã thêm các mục mới (u42)"); }
        }
        catch (System.Exception e) { Debug.LogWarning("[Đồ vật] PropSettings: " + e.Message); }
    }

    static void Write(string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# SỐ LIỆU ĐỒ VẬT (u36, u42). Mỗi dòng: Tên = số. Sửa số rồi lưu, bấm R hoặc VÀO TRẬN để áp dụng.");
        sb.AppendLine("# Dòng bắt đầu bằng # là ghi chú. Xoá file này thì game tạo lại số mặc định.");
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        for (int i = 0; i < Keys.Length; i++)
        {
            if (Keys[i][1].Length > 0) sb.AppendLine("# " + Keys[i][1]);
            sb.AppendLine(Keys[i][0] + " = " + Get(i).ToString("0.##", ci));
        }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
        catch (System.Exception e) { Debug.LogWarning("[Đồ vật] Không ghi được " + path + ": " + e.Message); }
    }
}

// Tay bám vào đồ đang cầm (IK 2 khớp: vai - khuỷu - cổ tay). Chạy sau Animator và sau BakedPosePlayer.
[DefaultExecutionOrder(300)]
public class PropHoldIK : MonoBehaviour
{
    public Wrestler w;
    Animator an;
    Transform ul, ll, hl, ur, lr, hr;

    void LateUpdate()
    {
        if (w == null) return;
        var p = w.heldProp;
        if (p == null) return;
        w.HeldPropPose(out Vector3 pos, out Quaternion rot);
        p.transform.SetPositionAndRotation(pos, rot);
        var a = w.BodyAnimator;
        if (a == null || !a.isHuman) return;
        if (a != an)
        {
            an = a;
            ul = a.GetBoneTransform(HumanBodyBones.LeftUpperArm); ll = a.GetBoneTransform(HumanBodyBones.LeftLowerArm); hl = a.GetBoneTransform(HumanBodyBones.LeftHand);
            ur = a.GetBoneTransform(HumanBodyBones.RightUpperArm); lr = a.GetBoneTransform(HumanBodyBones.RightLowerArm); hr = a.GetBoneTransform(HumanBodyBones.RightHand);
        }
        if (ul == null || ll == null || hl == null || ur == null || lr == null || hr == null) return;
        Transform root = w.transform;
        Vector3 down = -root.up, back = -root.forward;
        if (p.HasLeftHand) Solve(ul, ll, hl, p.HandLWorld, ul.position - root.right * 0.5f + down * 0.4f + back * 0.2f);   // u42: nắp thùng cầm 1 tay phải
        Solve(ur, lr, hr, p.HandRWorld, ur.position + root.right * 0.5f + down * 0.4f + back * 0.2f);
    }

    static void Solve(Transform up, Transform lo, Transform hand, Vector3 t, Vector3 pole)
    {
        Vector3 a = up.position, b = lo.position, c = hand.position;
        float lab = (b - a).magnitude, lcb = (c - b).magnitude;
        if (lab < 1e-4f || lcb < 1e-4f) return;
        float lat = Mathf.Clamp((t - a).magnitude, Mathf.Abs(lab - lcb) + 0.01f, lab + lcb - 0.01f);
        // 1. gập / duỗi khuỷu tay cho đúng khoảng cách vai - đích
        float elbow0 = Vector3.Angle(a - b, c - b);
        float elbow1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f)) * Mathf.Rad2Deg;
        Vector3 axis = Vector3.Cross(c - a, b - a);
        if (axis.sqrMagnitude < 1e-8f) axis = Vector3.Cross(t - a, pole - a);
        if (axis.sqrMagnitude < 1e-8f) return;
        axis.Normalize();
        lo.rotation = Quaternion.AngleAxis(elbow1 - elbow0, axis) * lo.rotation;
        // 2. xoay vai cho cổ tay chạm đích
        Vector3 c2 = hand.position;
        up.rotation = Quaternion.FromToRotation(c2 - a, t - a) * up.rotation;
        // 3. xoay quanh trục vai - đích cho khuỷu tay hướng về phía pole (ra ngoài, xuống dưới)
        Vector3 n = (t - a).normalized;
        Vector3 bp = Vector3.ProjectOnPlane(lo.position - a, n), pp = Vector3.ProjectOnPlane(pole - a, n);
        if (bp.sqrMagnitude > 1e-6f && pp.sqrMagnitude > 1e-6f)
            up.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(bp, pp, n), n) * up.rotation;
    }
}
