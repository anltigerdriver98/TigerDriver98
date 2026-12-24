using System.Collections.Generic;
using UnityEngine;

// u40 (17/12): QUẦN cho nhân vật NAM (Resources/Characters/Pants, xuất từ Blender - xem quan-nam-review.md).
// 9 mẫu: 5 quần bó + 4 ống rộng. Mỗi file: Armature + 1 lưới skin theo nhiều xương, gắn vào khung xương nhân vật theo TÊN xương
// (CharacterHead.AttachOne). Blendshape Thin/Muscular/Fat/Obese đặt cùng dáng người (CharacterModel.ApplyBuild).
// u41 (18/12): màu = MÀU CHÍNH + CHẤT LIỆU (ảnh xám MAT_xxx, Soft light kiểu Blender) + 2 Ô HOẠ TIẾT (ảnh PAT_xxx, mỗi ô 1 màu).
// Mọi quần dùng chung 1 UV "BodyUV" (u = vòng quanh chân, v = chiều cao / 1.2 m) nên 1 bộ ảnh dùng cho cả 9 quần.
// Ảnh màu quần TÍNH SẴN trên CPU (Tune.PantsTexSize) theo đúng công thức, giữ trong bộ nhớ đệm theo tổ hợp màu / chất liệu / hoạ tiết.
public static class CharacterPants
{
    const string Dir = "Characters/Pants/";
    const string TexDir = "Characters/Pants/Textures/";
    const string ListRes = "Characters/Pants/PantsTex";   // danh sách ảnh MAT_ / PAT_ (Editor/WrestlerAssetImport.cs tự ghi)
    public const string DefHex = "#808080", PatDefHex = "#FFFFFF";
    public const string MatDef = "Plain", PatNone = "None";

    public static readonly string[] Names =
        { "Mặc định (xì xám)", "Bó - Quần xì", "Bó - Ngắn", "Bó - Giữa đùi", "Bó - Qua gối", "Bó - Dài",
          "Rộng - Ngắn", "Rộng - Giữa đùi", "Rộng - Qua gối", "Rộng - Dài" };
    static readonly string[] Res =
        { null, "Pants_Tight_Trunks", "Pants_Tight_Short", "Pants_Tight_MidThigh", "Pants_Tight_Knee", "Pants_Tight_Long",
          "Pants_Baggy_Short", "Pants_Baggy_MidThigh", "Pants_Baggy_Knee", "Pants_Baggy_Long" };

    static bool? available;
    public static bool Available
    {
        get
        {
            if (available == null) available = Resources.Load<GameObject>(Dir + Res[1]) != null;
            return available.Value;
        }
    }

    // Đô vật nam đang mặc quần mới? u46: nam LUÔN mặc quần rời - ô 0 "Mặc định" = quần xì xám (thay quần đùi vẽ trên da)
    public static bool Wearing(WrestlerProfile p) => p != null && p.gender == 0 && Available;

    // ---------- Danh sách chất liệu / hoạ tiết (theo tên file) ----------
    static string[] mats, pats;
    static readonly string[] DefMats = { "Plain", "Jeans", "Military", "Spot", "Stripe", "Suits", "Flame", "Japan" };
    static readonly string[] DefPats = { "None", "Eagle", "Wing", "Kawada", "Square" };
    public static string[] MatNames { get { LoadLists(); return mats; } }
    public static string[] PatNames { get { LoadLists(); return pats; } }

    static void LoadLists()
    {
        if (mats != null) return;
        var m = new List<string>(); var p = new List<string>();
        var ta = Resources.Load<TextAsset>(ListRes);
        if (ta != null)
            foreach (var raw in ta.text.Split('\n'))
            {
                string s = raw.Trim();
                if (s.StartsWith("MAT_") && s.Length > 4) m.Add(s.Substring(4));
                else if (s.StartsWith("PAT_") && s.Length > 4 && s != "PAT_Misawa") p.Add(s.Substring(4));   // u47: Misawa đổi tên thành Square
            }
        if (m.Count == 0) m.AddRange(DefMats);
        if (p.Count == 0) p.AddRange(DefPats);
        // Plain / None luôn đứng đầu
        m.Remove(MatDef); m.Insert(0, MatDef);
        p.Remove(PatNone); p.Insert(0, PatNone);
        mats = m.ToArray(); pats = p.ToArray();
    }

    public static string FixMat(string n) => System.Array.IndexOf(MatNames, n) >= 0 ? n : MatDef;
    public static string FixPat(string n) => System.Array.IndexOf(PatNames, n) >= 0 ? n : PatNone;
    public static string Step(string[] list, string cur, int d)
    {
        int i = Mathf.Max(0, System.Array.IndexOf(list, cur));
        return list[WrestlerProfile.Wrap(i + d, list.Length)];
    }

    public static Color Main(WrestlerProfile p) => CharacterHead.Hex(p.pantsMain, Color.gray);

    // ---------- Ảnh xám (đọc pixel: cần Read/Write - Editor/WrestlerAssetImport.cs tự bật) ----------
    class Gray { public byte[] v; public int w, h; }
    static readonly Dictionary<string, Gray> grayCache = new Dictionary<string, Gray>();
    static Gray LoadGray(string name)
    {
        if (grayCache.TryGetValue(name, out var g)) return g;
        g = null;
        var t = Resources.Load<Texture2D>(TexDir + name);
        if (t == null) Debug.LogWarning("[Quần] Thiếu ảnh " + TexDir + name);
        else
        {
            try
            {
                var px = t.GetPixels32();
                g = new Gray { v = new byte[px.Length], w = t.width, h = t.height };
                for (int i = 0; i < px.Length; i++) g.v[i] = px[i].r;
            }
            catch (System.Exception e) { Debug.LogWarning("[Quần] Ảnh " + name + " chưa bật Read/Write (" + e.Message + ") - chuột phải thư mục Pants > Reimport"); }
        }
        grayCache[name] = g;
        return g;
    }

    // Lấy mẫu song tuyến (bilinear) 0-1. repeatU: lặp theo chiều ngang (chất liệu), không thì kẹp (hoạ tiết)
    static float Sample(Gray g, float u, float v, bool repeatU)
    {
        float x = u * g.w - 0.5f, y = v * g.h - 0.5f;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        int x1 = x0 + 1, y1 = y0 + 1;
        if (repeatU) { x0 = ((x0 % g.w) + g.w) % g.w; x1 = ((x1 % g.w) + g.w) % g.w; }
        else { x0 = Mathf.Clamp(x0, 0, g.w - 1); x1 = Mathf.Clamp(x1, 0, g.w - 1); }
        y0 = Mathf.Clamp(y0, 0, g.h - 1); y1 = Mathf.Clamp(y1, 0, g.h - 1);
        float a = g.v[y0 * g.w + x0], b = g.v[y0 * g.w + x1], c = g.v[y1 * g.w + x0], d = g.v[y1 * g.w + x1];
        return ((a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fy) / 255f;
    }

    // linear -> sRGB byte (bảng tra 4096 mức)
    static byte[] toGamma;
    static byte Gam(float lin)
    {
        if (toGamma == null)
        {
            toGamma = new byte[4096];
            for (int i = 0; i < 4096; i++) toGamma[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(Mathf.LinearToGammaSpace(i / 4095f)) * 255f);
        }
        return toGamma[Mathf.Clamp((int)(lin * 4095f + 0.5f), 0, 4095)];
    }

    // ---------- Vật liệu (bộ nhớ đệm theo tổ hợp) ----------
    static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
    static readonly List<string> lru = new List<string>();

    public static Material PantsMat(WrestlerProfile p)
    {
        if (p.pants == 0) return PantsMat(MatDef, PatNone, PatNone, CharacterHead.Hex(DefHex, Color.gray), Color.white, Color.white);   // u46: quần xì mặc định xám
        return PantsMat(FixMat(p.pantsMat), FixPat(p.pantsPat1), FixPat(p.pantsPat2), Main(p), CharacterHead.Hex(p.pantsPat1Hex, Color.white), CharacterHead.Hex(p.pantsPat2Hex, Color.white));
    }

    static Material PantsMat(string mat, string p1, string p2, Color A, Color c1, Color c2)
    {
        string key = mat + "|" + p1 + "|" + p2 + "|" + ColorUtility.ToHtmlStringRGB(A) + "|" + (p1 != PatNone ? ColorUtility.ToHtmlStringRGB(c1) : "") + "|" + (p2 != PatNone ? ColorUtility.ToHtmlStringRGB(c2) : "");
        if (matCache.TryGetValue(key, out var m) && m != null) { lru.Remove(key); lru.Add(key); return m; }

        var gm = mat == MatDef ? null : LoadGray("MAT_" + mat);
        var g1 = p1 == PatNone ? null : LoadGray("PAT_" + p1);
        var g2 = p2 == PatNone ? null : LoadGray("PAT_" + p2);
        Color Al = A.linear, l1 = c1.linear, l2 = c2.linear;
        Texture2D tex = null;
        if (gm != null || g1 != null || g2 != null)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int N = Tune.PantsTexSize;
            var px = new Color32[N * N];
            float inv = 1f / N;
            for (int y = 0; y < N; y++)
            {
                float v = (y + 0.5f) * inv;
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) * inv;
                    float r = Al.r, g = Al.g, b = Al.b;
                    if (gm != null)
                    {
                        // Soft light kiểu Blender: col = (1-A)*m*A + A*(1-(1-m)*(1-A)); m = 0.5 -> col = A
                        float k = Sample(gm, u, v, true);
                        r = (1f - r) * k * r + r * (1f - (1f - k) * (1f - r));
                        g = (1f - g) * k * g + g * (1f - (1f - k) * (1f - g));
                        b = (1f - b) * k * b + b * (1f - (1f - k) * (1f - b));
                    }
                    if (g1 != null)
                    {
                        float k = Sample(g1, u, v, false);
                        r += (l1.r - r) * k; g += (l1.g - g) * k; b += (l1.b - b) * k;
                    }
                    if (g2 != null)
                    {
                        float k = Sample(g2, u, v, false);
                        r += (l2.r - r) * k; g += (l2.g - g) * k; b += (l2.b - b) * k;
                    }
                    px[y * N + x] = new Color32(Gam(r), Gam(g), Gam(b), 255);
                }
            }
            tex = new Texture2D(N, N, TextureFormat.RGBA32, true, false);
            tex.wrapModeU = TextureWrapMode.Repeat;
            tex.wrapModeV = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            tex.SetPixels32(px);
            tex.Apply(true, true);   // xong thì bỏ bản trên CPU cho nhẹ
            Debug.Log("[Quần] Tô màu " + key + " (" + N + "x" + N + ") mất " + sw.ElapsedMilliseconds + " ms");
        }
        m = CharacterHead.MakeMat(tex, tex != null ? Color.white : A, 0.3f);
        matCache[key] = m;
        lru.Add(key);
        // giữ tối đa Tune.PantsCacheMax bộ: bỏ bộ lâu không dùng nhất
        while (lru.Count > Tune.PantsCacheMax)
        {
            string old = lru[0]; lru.RemoveAt(0);
            if (matCache.TryGetValue(old, out var om) && om != null)
            {
                var ot = om.mainTexture;
                Object.Destroy(om);
                if (ot != null) Object.Destroy(ot);
            }
            matCache.Remove(old);
        }
        return m;
    }

    // Gọi trong CharacterModel.Build (nam), sau bộ phận đầu
    public static void Attach(Transform modelRoot, Dictionary<string, Transform> bones, WrestlerProfile p)
    {
        if (!Wearing(p)) return;
        int i = WrestlerProfile.Wrap(p.pants, Res.Length);
        if (i == 0) i = 1;   // u46: mặc định = quần xì
        string res = Res[i];
        if (res == null) return;
        var mat = PantsMat(p);
        CharacterHead.AttachOne(modelRoot, bones, Dir + res, "Pants", n => mat);
    }
}
