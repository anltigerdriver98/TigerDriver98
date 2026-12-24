using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// u52 (23/12/2026): CẢNH VỠ ĐỒ VẬT làm trong Blender (breaks_v2.blend, xuất bằng Blender\export_breaks28.py -> Resources/Props/Break<Tên>.txt).
// Mỗi mảnh có lưới riêng + vị trí / hướng từng khung (khung 0 = lúc va chạm). Bàn gỗ, bàn kính, bàn bình luận (Props.Break), cửa lồng thép, cửa Hell in a Cell (Cage).
public class PropBreak : MonoBehaviour
{
    class Sub { public Color col; public float metal, rough; }
    class Piece { public Mesh mesh; public List<Sub> subs = new List<Sub>(); public Vector3[] p; public Quaternion[] q; }
    class Data { public float fps; public int frames; public List<Piece> pieces = new List<Piece>(); }
    static readonly Dictionary<string, Data> cache = new Dictionary<string, Data>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cache.Clear(); }   // u54: lưới bị Unity xoá khi thoát Play

    static Data Load(string name)
    {
        if (cache.TryGetValue(name, out var d)) return d;
        d = null;
        var ta = Resources.Load<TextAsset>("Props/" + name);
        if (ta == null) Debug.LogWarning("[Vỡ] Thiếu Resources/Props/" + name + ".txt - dùng kiểu sập cũ");
        else
        {
            try { d = Parse(ta.text, name); }
            catch (System.Exception e) { Debug.LogWarning("[Vỡ] Không đọc được Props/" + name + ": " + e.Message); d = null; }
        }
        cache[name] = d;
        return d;
    }

    static Data Parse(string text, string name)
    {
        var ci = CultureInfo.InvariantCulture;
        var L = text.Split('\n');
        int li = 0;
        float F(string s) => float.Parse(s, ci);
        var h = L[li++].Trim().Split(' ');
        var d = new Data { fps = F(h[1]), frames = int.Parse(h[2], ci) };
        int n = int.Parse(h[3], ci);
        for (int k = 0; k < n; k++)
        {
            var pc = new Piece { p = new Vector3[d.frames], q = new Quaternion[d.frames] };
            int ns = int.Parse(L[li++].Trim().Split(' ')[1], ci);
            var V = new List<Vector3>(); var N = new List<Vector3>(); var T = new List<int[]>();
            for (int s = 0; s < ns; s++)
            {
                var a = L[li++].Trim().Split(' ');
                pc.subs.Add(new Sub { col = new Color(F(a[1]), F(a[2]), F(a[3]), F(a[4])), metal = F(a[5]), rough = F(a[6]) });
                int nv = int.Parse(a[7], ci), nt = int.Parse(a[8], ci), b = V.Count;
                for (int i = 0; i < nv; i++)
                {
                    var v = L[li++].Trim().Split(' ');
                    V.Add(new Vector3(F(v[0]), F(v[1]), F(v[2]))); N.Add(new Vector3(F(v[3]), F(v[4]), F(v[5])));
                }
                var t = new int[nt * 3];
                for (int i = 0; i < nt; i++)
                {
                    var v = L[li++].Trim().Split(' ');
                    for (int j = 0; j < 3; j++) t[i * 3 + j] = b + int.Parse(v[j], ci);
                }
                T.Add(t);
            }
            for (int f = 0; f < d.frames; f++)
            {
                var v = L[li++].Trim().Split(' ');
                pc.p[f] = new Vector3(F(v[0]), F(v[1]), F(v[2]));
                pc.q[f] = new Quaternion(F(v[3]), F(v[4]), F(v[5]), F(v[6])).normalized;
            }
            var m = new Mesh { name = name + k };
            m.SetVertices(V); m.SetNormals(N);
            m.subMeshCount = T.Count;
            for (int s = 0; s < T.Count; s++) m.SetTriangles(T[s], s);
            m.RecalculateBounds();
            pc.mesh = m;
            d.pieces.Add(pc);
        }
        return d;
    }

    public static bool Has(string name) => name != null && Load(name) != null;

    Data data;
    Transform[] ts;
    float frame;
    // hạ dần cả cảnh xuống (m) trong khung dropA..dropB: cửa lồng thép đứng trên apron nhưng đổ xuống sàn
    [System.NonSerialized] public float drop, dropA = 3f, dropB = 12f;
    public bool Done => data == null || frame >= data.frames - 1;

    public static PropBreak Spawn(string name, Transform parent, bool arena)
    {
        var d = Load(name);
        if (d == null) return null;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var b = go.AddComponent<PropBreak>();
        b.data = d;
        b.ts = new Transform[d.pieces.Count];
        for (int i = 0; i < b.ts.Length; i++)
        {
            var pc = d.pieces[i];
            var g = new GameObject("Manh" + i);
            g.transform.SetParent(go.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = pc.mesh;
            var mats = new Material[pc.subs.Count];
            for (int s = 0; s < mats.Length; s++) mats[s] = PropMesh.MatFor(pc.subs[s].col, pc.subs[s].metal, pc.subs[s].rough, 0f, arena);
            g.AddComponent<MeshRenderer>().sharedMaterials = mats;
            b.ts[i] = g.transform;
        }
        b.Apply();
        return b;
    }

    // u58: các mảnh từ số "from" trở đi mờ (thu nhỏ) dần sau delay giây
    int fadeFrom = -1; float fadeAt;
    public void FadePieces(int from, float delay) { fadeFrom = from; fadeAt = Time.time + delay; }

    void Update()
    {
        if (fadeFrom >= 0 && Time.time > fadeAt)
        {
            float k = 1f - (Time.time - fadeAt) / 0.8f;
            for (int i = fadeFrom; i < ts.Length; i++) { if (k <= 0f) ts[i].gameObject.SetActive(false); else ts[i].localScale = Vector3.one * k; }
            if (k <= 0f) fadeFrom = -1;
        }
        if (Done) return;
        frame = Mathf.Min(frame + Time.deltaTime * data.fps, data.frames - 1);
        Apply();
    }

    void Apply()
    {
        int i = Mathf.Min((int)frame, data.frames - 2);
        float k = frame - i;
        for (int j = 0; j < ts.Length; j++)
        {
            var pc = data.pieces[j];
            ts[j].localPosition = Vector3.Lerp(pc.p[i], pc.p[i + 1], k);
            ts[j].localRotation = Quaternion.Slerp(pc.q[i], pc.q[i + 1], k);
        }
        if (drop != 0f)
        {
            var q = transform.localPosition;
            q.y = -drop * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(dropA, dropB, frame));
            transform.localPosition = q;
        }
    }
}
