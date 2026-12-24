using System.Collections;
using UnityEngine;

// u55 (24/12/2026): arena_v2 + lồng v3 (export_arena30.py): sàn ngoài rộng hơn (rào 6.4 -> 9.0), 2 lối vào lùi ra 2.6 m, lồng thép ±4.95, Hell in a Cell ±7.0.
//   Hell in a Cell: sàn ngoài chia 2 vùng: trong lồng (5.15 -> 6.6) và ngoài lồng (7.35 -> 8.6). Wrestler.outCell = đang ở ngoài lồng. Qua lại chỉ bằng cửa đã phá.
//   Các số x bên dưới (u47) là số CŨ, xem hằng số trong ArenaLayout.
// u47 (22/12/2026): ARENA MỚI (Blender\arena_v1.blend) + LỒNG (cage_steel_v2 / cage_hiac_v2), xuất bằng Blender\export_arena24.py -> Resources/Props/Arena*.txt, SteelCage*.txt, HellInACell.txt, HiacDoor.txt.
//   Lối vào 1 (+x, phải màn hình): ramp x 6.4 -> 13 (cao 0 -> 1.2) + sân khấu x 13 -> 17.5 (cao 1.2).
//   Lối vào 2 (-x, trái): đường bằng x -6.4 -> -8.6, cầu thang 14 bậc lên ban công cao 3.5 (x -13.5 -> -17).
//   Đi lại được trên các mặt này (độ cao theo vị trí: ArenaLayout.GroundAt). Chưa có rơi khỏi mép ramp / ban công.
// Lồng (tab ARENA, MatchRules.Cage): 0 Không · 1 Lồng thép (trên mép apron ±4.75, cao 4.6) · 2 Hell in a Cell (±6.2, cao 6, có mái).
//   Cả 2 lồng có 2 cửa ở GIỮA 2 cạnh ±x (thẳng 2 lối vào). Cửa khoá: đánh (A) vào cửa nhiều lần để phá.
//   Lồng thép: ra ngoài bằng cửa đã phá, hoặc LEO QUA ĐỈNH (trên apron quay ra ngoài + Z). Không ném / lăn / nhảy ra ngoài được.
//   Hell in a Cell: trong lồng gồm đài + lối đi ngoài đài; muốn ra 2 lối vào phải PHÁ CỬA (không leo được).
//   Thắng bằng cách thoát khỏi lồng: làm sau (chế độ trong Luật trận).
public static class ArenaLayout
{
    public static bool Loaded;   // có mô hình arena mới (đi lại được ở 2 lối vào)
    public const float FrontOut = 10.5f, FrontHalf = 8.6f;         // u54: phía camera không có rào -> đi lại được tới đây
    const float LaneOut = Wrestler.FloorMax;
    public const float CellIn = Cage.HiacE - 0.4f, CellOut = Cage.HiacE + 0.35f;   // u55: Hell in a Cell: đứng được tới đâu ở 2 phía vách
    const float RampX0 = 9.0f, RampX1 = 15.6f, StageX1 = 19.8f, RampH = 1.2f, CorrHalf = 1.3f, StageHalf = 3.7f;
    const float StairX0 = -11.2f, StairX1 = -16.1f, BalcX1 = -19.3f, BalcH = 3.5f, BalcHalf = 6.7f;

    // Độ cao mặt đứng ở sàn ngoài đài (0 = sàn nhà thi đấu)
    public static float GroundAt(Vector3 p)
    {
        if (!Loaded) return 0f;
        if (p.x > RampX0) return p.x >= RampX1 ? RampH : RampH * (p.x - RampX0) / (RampX1 - RampX0);
        if (p.x < StairX0) return p.x <= StairX1 ? BalcH : BalcH * (StairX0 - p.x) / (StairX0 - StairX1);   // cầu thang: dốc đều (bậc cao 0.25)
        return 0f;
    }

    static Vector3 ClampRect(Vector3 p, float x0, float x1, float hz)
    {
        return new Vector3(Mathf.Clamp(p.x, x0, x1), p.y, Mathf.Clamp(p.z, -hz, hz));
    }
    static Vector3 ClampLane(Vector3 p, float r0, float r1)
    {
        p.x = Mathf.Clamp(p.x, -r1, r1); p.z = Mathf.Clamp(p.z, -r1, r1);
        if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < r0)
        {
            if (Mathf.Abs(p.x) >= Mathf.Abs(p.z)) p.x = Mathf.Sign(p.x == 0f ? 1f : p.x) * r0;
            else p.z = Mathf.Sign(p.z == 0f ? 1f : p.z) * r0;
        }
        return p;
    }
    public static bool SideOpen(int sign) => Loaded && !Cage.HiacClosed(sign);

    // Kẹp điểm vào vùng sàn ngoài đài: lối đi quanh đài + (arena mới) 2 lối vào. Hell in a Cell: lối vào chỉ mở khi cửa bên đó đã phá.
    // u55: outCell = người đó đang ở ngoài vách Hell in a Cell (không có lồng đó thì không dùng tới).
    public static bool BeyondCell(Vector3 p) => Cage.Type == Cage.Hiac && Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > Cage.HiacE;
    public static Vector3 ClampFloor(Vector3 p) => ClampFloor(p, BeyondCell(p));
    public static Vector3 ClampFloor(Vector3 p, bool outCell)
    {
        bool hiac = Cage.Type == Cage.Hiac;
        float r0 = hiac && outCell ? CellOut : Wrestler.FloorMin, r1 = hiac && !outCell ? CellIn : LaneOut;
        Vector3 best = ClampLane(p, r0, r1);
        float bd = (Flat(best - p)).sqrMagnitude;
        if (bd < 1e-6f) return best;
        void Try(Vector3 c) { float d = Flat(c - p).sqrMagnitude; if (d < bd) { bd = d; best = c; } }
        if (hiac)   // cửa đã phá: đi qua được khoảng cửa
            for (int s = -1; s <= 1; s += 2)
                if (Cage.DoorBroken(s)) Try(s > 0 ? ClampRect(p, CellIn - 0.2f, CellOut + 0.2f, 0.55f) : ClampRect(p, -CellOut - 0.2f, -CellIn + 0.2f, 0.55f));
        if (hiac && !outCell) return best;
        Try(new Vector3(Mathf.Clamp(p.x, -FrontHalf, FrontHalf), p.y, Mathf.Clamp(p.z, -FrontOut, -r0)));   // u54: sàn phía trước
        if (!Loaded) return best;
        Try(ClampRect(p, LaneOut - 0.5f, RampX1 + 0.05f, CorrHalf)); Try(ClampRect(p, RampX1, StageX1, StageHalf));
        Try(ClampRect(p, StairX1 - 0.05f, -LaneOut + 0.5f, CorrHalf)); Try(ClampRect(p, BalcX1, StairX1, BalcHalf));
        return best;
    }
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // u54: khoảng sàn rộng phía trước (ngoài lối đi hẹp quanh đài)
    public static bool InFront(Vector3 p) => p.z < -LaneOut - 0.05f;

    // Đang ở trong lối vào bên sign (+1 ramp / -1 cầu thang)?
    public static int CorridorSide(Vector3 p)
    {
        if (!Loaded) return 0;
        if (p.x > LaneOut + 0.05f) return 1;
        if (p.x < -LaneOut - 0.05f) return -1;
        return 0;
    }

    // AI: đi vòng qua miệng lối vào thay vì đâm vào rào
    // u55: đường đi (hướng) qua cửa đã phá của Hell in a Cell cho người đang ở khác phía vách. Không có cửa nào phá: Vector3.zero
    public static Vector3 CellPath(Vector3 p, bool outside)
    {
        int s = 0; float bd = 1e9f;
        for (int k = -1; k <= 1; k += 2)
            if (Cage.DoorBroken(k)) { float dd = Mathf.Abs(k * Cage.HiacE - p.x); if (dd < bd) { bd = dd; s = k; } }
        if (s == 0) return Vector3.zero;
        float near = outside ? CellOut + 0.35f : CellIn - 0.25f, sx = s * p.x;
        if (Mathf.Abs(p.z) < 0.45f && sx > CellIn - 0.6f && sx < CellOut + 0.8f) return new Vector3(outside ? -s : s, 0f, -p.z * 0.5f).normalized;   // thẳng cửa: đi qua
        Vector3 to;
        float side = p.z >= 0f ? 1f : -1f;
        if (sx > Wrestler.FloorMin - 0.2f) to = new Vector3(s * near, 0f, 0f) - Flat(p);           // cùng cạnh với cửa
        else if (sx < -Wrestler.FloorMin + 0.2f && Mathf.Abs(p.z) < near - 0.3f) to = new Vector3(0f, 0f, side);   // cạnh đối diện: vòng qua góc
        else to = new Vector3(s * near, 0f, side * near) - Flat(p);
        return to.sqrMagnitude > 0.0001f ? to.normalized : Vector3.zero;
    }

    // u55: hai người cùng ở sàn ngoài mà đài (hoặc cả lồng Hell in a Cell) chắn giữa: đi vòng qua góc. Không bị chắn: Vector3.zero
    public static Vector3 AroundPath(Vector3 p, Vector3 t, bool outCell)
    {
        float r = Cage.Type == Cage.Hiac && outCell ? CellOut : Wrestler.FloorMin, c = r + 0.35f;
        bool Cut(Vector3 a, Vector3 b)
        {
            for (int i = 1; i < 24; i++) { Vector3 q = Vector3.Lerp(a, b, i / 24f); if (Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.z)) < r - 0.05f) return true; }
            return false;
        }
        p.y = t.y = 0f;
        if (!Cut(p, t)) return Vector3.zero;
        Vector3 best = Vector3.zero; float bd = 1e9f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 k = new Vector3(i < 2 ? c : -c, 0f, i % 2 == 0 ? c : -c);
            if (Cut(p, k)) continue;
            float far = Cut(k, t) ? c * 2f : 0f, dp = (k - p).magnitude;
            if (dp < 0.3f && far > 0f) continue;
            float d = dp + (t - k).magnitude + far;
            if (d < bd) { bd = d; best = k; }
        }
        Vector3 to = best - p;
        return bd < 1e8f && to.sqrMagnitude > 0.0001f ? to.normalized : Vector3.zero;
    }

    public static Vector2 SteerAI(Wrestler w, Vector2 v)
    {
        if (w != null && w.onRoof) return v;   // u56
        if (Cage.Type == Cage.Hiac && w != null && w.onFloor && w.IsFree && v.sqrMagnitude > 0.01f && w.opponent != null && w.outCell != w.opponent.outCell)
        {
            Vector3 cp = CellPath(w.transform.position, w.outCell);
            if (cp.sqrMagnitude > 0.01f) return new Vector2(cp.x, cp.z) * v.magnitude;
        }
        if (!Loaded || w == null || !w.onFloor || v.sqrMagnitude < 0.01f || w.opponent == null) return v;
        Vector3 p = w.transform.position, t = w.opponent.transform.position;
        int ms = CorridorSide(p), ts = w.opponent.onFloor ? CorridorSide(t) : 0;
        if (ms == ts)
        {
            Vector3 ap = w.opponent.onFloor && w.outCell == w.opponent.outCell ? AroundPath(p, t, w.outCell) : Vector3.zero;
            return ap.sqrMagnitude > 0.01f ? new Vector2(ap.x, ap.z) * v.magnitude : v;
        }
        int s = ts != 0 ? ts : ms;
        Vector3 mouth = new Vector3(s * (LaneOut - 0.3f), 0f, 0f);
        if (ms != 0 && ts == 0 && ms * p.x < LaneOut + 1.0f) return v;   // gần ra khỏi lối vào: đi thẳng
        Vector3 d = Flat(mouth - p);
        if (ms == 0 && d.magnitude < 0.6f) d = new Vector3(s, 0f, 0f);  // tới miệng: đi vào trong
        if (d.sqrMagnitude < 0.0001f) return v;
        d.Normalize();
        return new Vector2(d.x, d.z) * v.magnitude;
    }
}

public static class Cage
{
    public const int None = 0, Steel = 1, Hiac = 2;
    public static int Type;                  // lồng đang dựng trong fall này (0 nếu thiếu mô hình)
    static Transform root;
    static readonly GameObject[] doors = new GameObject[2];   // 0 = cạnh +x, 1 = cạnh -x
    static readonly int[] doorHp = new int[2];
    public const float SteelE = 4.95f, HiacE = 7.0f;
    static int Idx(float sign) => sign >= 0f ? 0 : 1;
    public static bool DoorBroken(float sign) => doorHp[Idx(sign)] <= 0;
    public static bool HiacClosed(int sign) => Type == Hiac && !DoorBroken(sign);

    // Đầu mỗi fall (PropManager.Spawn): dựng lại lồng theo tab ARENA, cửa nguyên vẹn
    public static void Setup()
    {
        if (root != null) Object.Destroy(root.gameObject);
        root = null; doors[0] = doors[1] = null;
        Type = None;
        ResetRoof();
        int want = MatchRules.Cage;
        if (want == None) return;
        root = new GameObject("Cage").transform;
        string body = want == Steel ? "SteelCage" : "HellInACell", door = want == Steel ? "SteelCageDoor" : "HiacDoor";
        if (PropMesh.Build(body, root, true) == null)
        {
            Debug.LogWarning("[Lồng] Thiếu mô hình " + body + " (chạy Blender\\export_arena24.py) - trận không có lồng");
            Object.Destroy(root.gameObject); root = null;
            return;
        }
        Type = want;
        if (want == Hiac) BuildRoof();   // u58
        int hp = want == Steel ? Tune.CageDoorHpSteel : Tune.CageDoorHpHiac;
        for (int i = 0; i < 2; i++)
        {
            var g = new GameObject(i == 0 ? "CageDoor+x" : "CageDoor-x");
            g.transform.SetParent(root, false);
            if (i == 1) g.transform.rotation = Quaternion.Euler(0f, 180f, 0f);   // mô hình cửa đặt ở cạnh +x
            PropMesh.Build(door, g.transform, true);
            doors[i] = g;
            doorHp[i] = hp;
        }
        Debug.Log("[Lồng] Dựng " + (want == Steel ? "Lồng thép" : "Hell in a Cell") + ", 2 cửa giữa 2 cạnh ±x (máu cửa " + hp + ")");
    }

    // ---------- u58: 4 ô mái giữa (nằm trọn trên đài) vỡ được ----------
    class Host : MonoBehaviour { }
    static Host host;
    static readonly int[] roofHp = new int[4];
    static readonly Transform[] wingL = new Transform[4], wingR = new Transform[4];
    static bool roofOk;
    const float CellC = 1.75f, CellHalf = 1.75f;
    static void ResetRoof() { roofOk = false; host = null; for (int i = 0; i < 4; i++) { roofHp[i] = 0; wingL[i] = wingR[i] = null; } dentMf = null; dentBase = null; }
    static Vector3 Center(int i) => new Vector3(i % 2 == 0 ? -CellC : CellC, 0f, i < 2 ? -CellC : CellC);
    static void BuildRoof()
    {
        host = root.gameObject.AddComponent<Host>();
        for (int i = 0; i < 4; i++)
        {
            for (int s = 0; s < 2; s++)
            {
                var g = PropMesh.Build(s == 0 ? "HiacRoofL" : "HiacRoofR", root, true);
                if (g == null) return;                       // thiếu mô hình: mái không vỡ
                g.transform.localPosition = Center(i) + new Vector3(s == 0 ? -1.68f : 1.68f, 6f, 0f);
                if (s == 0) wingL[i] = g.transform; else wingR[i] = g.transform;
            }
            roofHp[i] = Tune.RoofPanelHits;
        }
        roofOk = true;
    }
    static int CellAt(Vector3 p, float inset)
    {
        if (!roofOk || Type != Hiac) return -1;
        int i = (p.x < 0f ? 0 : 1) + (p.z < 0f ? 0 : 2);
        Vector3 c = Center(i);
        return Mathf.Abs(p.x - c.x) < CellHalf - inset && Mathf.Abs(p.z - c.z) < CellHalf - inset ? i : -1;
    }
    public static bool InHole(Vector3 p) { int i = CellAt(p, 0.05f); return i >= 0 && roofHp[i] <= 0; }
    public static Vector3 RoofCenter(Vector3 p) => new Vector3(p.x < 0f ? -CellC : CellC, 0f, p.z < 0f ? -CellC : CellC);

    // Đang ở trong lỗ: điểm gần nhất bên ngoài lỗ (dầm / ô chưa vỡ)
    public static Vector3 OutOfHole(Vector3 p)
    {
        int i = CellAt(p, 0f);
        if (i < 0 || roofHp[i] > 0) return p;
        Vector3 c = Center(i), best = p; float bd = 1e9f;
        for (int k = 0; k < 4; k++)
        {
            Vector3 q = p;
            if (k == 0) q.x = c.x + CellHalf + 0.03f; else if (k == 1) q.x = c.x - CellHalf - 0.03f; else if (k == 2) q.z = c.z + CellHalf + 0.03f; else q.z = c.z - CellHalf - 0.03f;
            int j = CellAt(q, 0.04f);
            float d = (q - p).magnitude + (j >= 0 && roofHp[j] <= 0 ? 10f : 0f);     // bên kia cũng là lỗ: chỉ chọn khi hết cách
            if (d < bd) { bd = d; best = q; }
        }
        return best;
    }

    // Có người bị quật xuống mái tại p. 0 = không sao / mới võng, 1 = VỠ, 2 = chỗ đó đã là lỗ
    public static int RoofHit(Vector3 p)
    {
        int i = CellAt(p, 0.1f);
        if (i < 0) return 0;
        if (roofHp[i] <= 0) return 2;
        roofHp[i]--;
        Sfx.Cage();
        Debug.Log("[Mái lồng] Ô mái " + (i + 1) + " bị đập, còn chịu được " + roofHp[i] + " lần");
        if (roofHp[i] > 0)
        {
            host.StartCoroutine(Sag(i));
            CameraRig.Shake(0.35f);
            MatchManager.Popup("MÁI LỒNG VÕNG XUỐNG!");
            return 0;
        }
        wingL[i].gameObject.SetActive(false); wingR[i].gameObject.SetActive(false);
        var h = new GameObject("RoofBreak" + (i + 1)).transform;
        h.SetParent(root, false);
        h.localPosition = Center(i);
        var b = PropBreak.Spawn("BreakHiacRoof", h, true);
        if (b != null) b.FadePieces(2, 6f);                 // 2 mảnh đầu = 2 cánh treo lủng lẳng, giữ tới hết fall
        Sfx.Slam();
        CameraRig.Shake(0.6f);
        return 1;
    }
    static IEnumerator Sag(int i)
    {
        Transform l = wingL[i], r = wingR[i];
        for (float t = 0f; t < 1.4f && l != null && r != null; t += Time.deltaTime)
        {
            float a = t < 0.1f ? Mathf.Lerp(0f, 10f, t / 0.1f) : 4f + 6f * Mathf.Exp(-(t - 0.1f) * 4f) * Mathf.Cos((t - 0.1f) * 24f);
            l.localRotation = Quaternion.Euler(0f, 0f, -a); r.localRotation = Quaternion.Euler(0f, 0f, a);
            yield return null;
        }
        if (l != null) l.localRotation = Quaternion.Euler(0f, 0f, -4f);
        if (r != null) r.localRotation = Quaternion.Euler(0f, 0f, 4f);
    }

    // ---------- u58: vách lõm quanh chỗ va rồi rung tắt dần ----------
    // Lưới lồng là các thanh dài (chỉ có đỉnh ở 2 đầu) nên phải chẻ nhỏ các tam giác quanh chỗ va trước khi đẩy đỉnh. Xong thì trả lưới gốc.
    static MeshFilter dentMf; static Mesh dentBase;
    public static void Dent(Vector3 point, Vector3 dir)
    {
        if (Type != Hiac || host == null || root == null) return;
        var mf = root.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        if (dentMf != null && dentBase != null) dentMf.sharedMesh = dentBase;
        dentMf = mf; dentBase = mf.sharedMesh;
        host.StopCoroutine("DentRun");
        host.StartCoroutine(DentRun(mf, dentBase, mf.transform.InverseTransformPoint(point), dir.normalized));
    }
    static IEnumerator DentRun(MeshFilter mf, Mesh src, Vector3 c, Vector3 dir)
    {
        const float Rad = 1.2f;
        var V = new System.Collections.Generic.List<Vector3>(src.vertices);
        var N = new System.Collections.Generic.List<Vector3>(src.normals);
        var m = new Mesh { name = "CageDent", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        var subs = new System.Collections.Generic.List<int[]>();
        for (int s = 0; s < src.subMeshCount; s++)
        {
            var T = src.GetTriangles(s);
            var O = new System.Collections.Generic.List<int>(T.Length);
            var st = new System.Collections.Generic.Stack<int>();
            for (int i = 0; i < T.Length; i += 3)
            {
                st.Push(T[i]); st.Push(T[i + 1]); st.Push(T[i + 2]);
                while (st.Count > 0)
                {
                    int z = st.Pop(), y = st.Pop(), x = st.Pop();
                    Vector3 a = V[x], b = V[y], d = V[z];
                    Vector3 lo = Vector3.Min(a, Vector3.Min(b, d)), hi = Vector3.Max(a, Vector3.Max(b, d));
                    Vector3 q = new Vector3(Mathf.Clamp(c.x, lo.x, hi.x), Mathf.Clamp(c.y, lo.y, hi.y), Mathf.Clamp(c.z, lo.z, hi.z));
                    float ab = (a - b).sqrMagnitude, bd = (b - d).sqrMagnitude, da = (d - a).sqrMagnitude, mx = Mathf.Max(ab, Mathf.Max(bd, da));
                    if (mx < 0.09f || (q - c).sqrMagnitude > Rad * Rad || V.Count > 150000) { O.Add(x); O.Add(y); O.Add(z); continue; }
                    // chẻ đôi cạnh dài nhất
                    int p0 = mx == ab ? x : mx == bd ? y : z, p1 = mx == ab ? y : mx == bd ? z : x, p2 = mx == ab ? z : mx == bd ? x : y;
                    int k = V.Count;
                    V.Add((V[p0] + V[p1]) * 0.5f); N.Add(N[p0]);
                    st.Push(p0); st.Push(k); st.Push(p2);
                    st.Push(k); st.Push(p1); st.Push(p2);
                }
            }
            subs.Add(O.ToArray());
        }
        m.SetVertices(V); m.SetNormals(N);
        m.subMeshCount = subs.Count;
        for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
        m.bounds = src.bounds;
        var idx = new System.Collections.Generic.List<int>(); var w = new System.Collections.Generic.List<float>();
        var B = V.ToArray(); var W = V.ToArray();
        for (int i = 0; i < B.Length; i++) { float r = (B[i] - c).magnitude; if (r < Rad) { idx.Add(i); float u = 1f - r / Rad; w.Add(u * u * (3f - 2f * u)); } }
        mf.sharedMesh = m;
        for (float t = 0f; t < 0.45f && mf != null; t += Time.deltaTime)
        {
            float a = t < 0.034f ? t / 0.034f : Mathf.Exp(-(t - 0.034f) * 7f) * Mathf.Cos((t - 0.034f) * 34f);
            for (int i = 0; i < idx.Count; i++) W[idx[i]] = B[idx[i]] + dir * (0.1f * a * w[i]);
            m.vertices = W;
            yield return null;
        }
        if (mf != null && mf.sharedMesh == m) mf.sharedMesh = src;
        Object.Destroy(m);
    }

    // Lồng thép chặn đi lại giữa trong lồng (đài + apron) và sàn ngoài, trừ chỗ cửa đã phá
    public static bool SteelBlocks(Vector3 p) => Type == Steel && !DoorOpenAt(p);
    public static bool DoorOpenAt(Vector3 p)
    {
        if (Type == None) return true;
        if (Mathf.Abs(p.z) > Tune.CageDoorHalf + 0.25f || Mathf.Abs(p.x) < Mathf.Abs(p.z)) return false;
        return DoorBroken(Mathf.Sign(p.x));
    }
    public static bool NearDoor(Vector3 p) => Type != None && Mathf.Abs(p.z) < Tune.CageDoorHalf + 0.25f && Mathf.Abs(p.x) > Mathf.Abs(p.z);

    // u51: đang đứng sát cửa lồng hell còn nguyên và không ai ở gần: tạm thôi khoá mục tiêu để quay mặt vào cửa mà đấm
    public static bool AtDoor(Wrestler w)
    {
        if (Type == None || Type == Steel || !w.onFloor || w.onRoof) return false;
        Vector3 p = w.transform.position;
        return NearDoor(p) && Mathf.Abs(HiacE - Mathf.Abs(p.x)) < Tune.CageDoorReach && doorHp[Idx(Mathf.Sign(p.x))] > 0
            && (w.opponent == null || (w.opponent.transform.position - p).magnitude > 1.6f);
    }

    // Đấm / đá trúng cửa (đánh hụt người mà đứng sát cửa, quay mặt vào cửa)
    public static bool TryHitDoor(Wrestler w, bool kick)
    {
        if (Type == None || w == null || w.onRoof) return false;
        Vector3 p = w.transform.position;
        float s = Mathf.Sign(p.x);
        if (Mathf.Abs(p.z) > Tune.CageDoorHalf + 0.2f || Mathf.Abs(p.x) < Mathf.Abs(p.z)) return false;
        float wall = Type == Steel ? SteelE : HiacE;
        if (Type == Steel ? !w.onApron : !w.onFloor) return false;
        if (Mathf.Abs(wall - Mathf.Abs(p.x)) > Tune.CageDoorReach) return false;
        float outS = Mathf.Abs(p.x) > wall ? -s : s;   // u55: đứng ngoài lồng thì đánh vào trong
        Vector3 f = w.transform.forward; f.y = 0f;
        if (Vector3.Dot(f.normalized, new Vector3(outS, 0f, 0f)) < 0.5f) return false;
        int i = Idx(s);
        if (doorHp[i] <= 0) return false;
        doorHp[i] = Mathf.Max(0, doorHp[i] - (kick ? 2 : 1));
        if (doors[i] != null) w.StartCoroutine(Shake(doors[i].transform, s));
        CameraRig.Shake(0.12f);
        Debug.Log("[Lồng] " + w.displayName + (kick ? " đá" : " đấm") + " cửa " + (s > 0 ? "+x (ramp)" : "-x (cầu thang)") + ", cửa còn " + doorHp[i]);
        if (doorHp[i] <= 0)
        {
            if (doors[i] != null) doors[i].SetActive(false);
            BreakDoorFx(s);   // u52
            MatchManager.Big("PHÁ CỬA LỒNG!");
            Crowd.Excite();
            Sfx.Slam();
            Debug.Log("[Lồng] Cửa " + (s > 0 ? "+x" : "-x") + " đã bị phá - đi ra / vào được");
        }
        return true;
    }

    // u52: cánh cửa bật khỏi bản lề, đổ ra ngoài rồi nằm lại tới hết fall (Blender: tường dọc X, đổ về -Y)
    static void BreakDoorFx(float s)
    {
        if (root == null) return;
        bool steel = Type == Steel;
        var holder = new GameObject("DoorBreak").transform;
        holder.SetParent(root, false);
        float baseY = steel ? Wrestler.GroundY : 0f;
        holder.position = new Vector3(s * (steel ? SteelE : HiacE), baseY, 0f);
        holder.rotation = Quaternion.LookRotation(new Vector3(-s, 0f, 0f));
        var b = PropBreak.Spawn(steel ? "BreakSteelDoor" : "BreakHiacDoor", holder, true);
        if (b != null) b.drop = baseY - ArenaLayout.GroundAt(holder.position + new Vector3(s * 1.5f, 0f, 0f));
    }

    static IEnumerator Shake(Transform t, float s)
    {
        Vector3 b = t.localPosition;
        for (float k = 0f; k < 0.25f; k += Time.deltaTime)
        {
            if (t == null) yield break;
            t.localPosition = b + new Vector3(s * 0.06f * Mathf.Sin(k * 60f) * (1f - k / 0.25f), 0f, 0f);
            yield return null;
        }
        if (t != null) t.localPosition = b;
    }
}

public partial class Wrestler
{
    // Lồng thép: hai người ở hai phía vách lồng (một trong, một ngoài)
    bool CageSeparates(Wrestler v) => v != null && (Cage.Type == Cage.Steel && v.onFloor != onFloor || CellSeparates(v));

    // u55: Hell in a Cell: đang ở ngoài vách lồng (ở sàn ngoài / 2 lối vào). Trong đài, apron = trong lồng.
    [System.NonSerialized] public bool outCell;
    public bool CellSeparates(Wrestler v) => v != null && Cage.Type == Cage.Hiac && (v.outCell != outCell || v.onRoof != onRoof);   // u56: + người trên mái
    float LaneMin => Cage.Type == Cage.Hiac && outCell ? ArenaLayout.CellOut : FloorMin;
    float LaneMax => Cage.Type == Cage.Hiac && !outCell ? ArenaLayout.CellIn : FloorMax;

    // Lồng thép: trên apron, Z + mũi tên ra ngoài = leo qua đỉnh lồng ra sàn ngoài. Bị đánh trúng lúc leo thì ngã xuống apron.
    IEnumerator CageClimbRoutine(Vector3 n, float along)
    {
        State = WState.Climbing;
        attackKind = 0;
        animSerial++;
        scripted = true;
        running = false;
        transform.rotation = Quaternion.LookRotation(n);
        if (isPlayer) Say(displayName + " leo lồng thép!");
        Debug.Log("[Lồng] " + displayName + " leo qua đỉnh lồng thép");
        var cb = baked != null ? BakedMove.Load("BsCageClimb") : null;   // u52
        if (cb != null) { yield return CageClimbClip(cb, n, along); yield break; }
        Vector3 a = transform.position;
        Vector3 w0 = Side(n, Cage.SteelE - 0.32f, along); w0.y = GroundY;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f) { transform.position = Vector3.Lerp(a, w0, t); yield return null; }
        float topY = GroundY + Tune.CageSteelHeight - 1.1f;
        float dur = Tune.CageClimbTime * TimeMult;
        for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
        {
            Vector3 q = w0;
            q.y = Mathf.Lerp(GroundY, topY, t) + Mathf.Abs(Mathf.Sin(t * 18f)) * 0.05f;
            transform.position = q;
            yield return null;
        }
        // qua đỉnh: trèo sang mặt ngoài
        Vector3 o0 = Side(n, Cage.SteelE + 0.32f, along); o0.y = topY;
        Vector3 c0 = transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
        {
            Vector3 q = Vector3.Lerp(c0, o0, t);
            q.y = topY + Mathf.Sin(t * Mathf.PI) * 1.0f;
            transform.position = q;
            yield return null;
        }
        // nhảy xuống sàn ngoài
        Vector3 land = PlaceInZone(Side(n, FloorMin + 0.45f, along), 2);
        Vector3 d0 = transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            Vector3 q = Vector3.Lerp(d0, land, t);
            q.y = Mathf.Lerp(d0.y, land.y, t * t);
            transform.position = q;
            yield return null;
        }
        transform.position = land;
        onApron = false;
        onFloor = true;
        selfOutT = Time.time;
        scripted = false;
        State = WState.Stunned;
        stateTimer = 0.3f;
        Sfx.Slam();
        CameraRig.Shake(0.15f);
        Say(displayName + " THOÁT KHỎI LỒNG!");
        Crowd.Excite();
    }
}
