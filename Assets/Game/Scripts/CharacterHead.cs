using System.Collections.Generic;
using UnityEngine;

// u38 (16/12): BỘ PHẬN ĐẦU cho nhân vật NAM (Resources/Characters/Head, xuất từ Blender - xem bo-phan-dau-nam-review.md).
// Tóc / đuôi tóc / râu / 2 lớp mặt nạ / lớp mắt phẳng (EyeLayer) / mặt già.
// Màu được TÔ BẰNG CODE (ghép ảnh trên CPU) thay vì viết shader riêng: mắt, mặt nạ 3 màu, nếp nhăn trên da.
// Blendshape tìm theo TÊN (Unity thang 0-100): Thin/Muscular/Fat/Obese, Eye_Big/Eye_Monolid/Face_Aged, Lift1/Lift2, Layer2.
public static class CharacterHead
{
    const string Dir = "Characters/Head/";
    const string TexDir = "Characters/Head/Textures/";

    public static readonly string[] HairNames = { "Trọc", "Đầu đinh", "Mohawk", "Vuốt ngược", "Dựng ngắn", "Rẽ ngôi", "Dài vuốt", "Dreadlocks",
        // u53: 7 kiểu tóc đợt 2 (Blender\\Hair2), đều có 2 màu tóc + ngọn. Thêm kiểu mới: nối vào CUỐI
        "Square Crop", "Feathered 90s", "Spiked Up", "Curly Volume", "Neat Side Part", "Choppy Spikes", "Textured Crop",
        // u58: 17 kiểu tóc đợt 3 (Blender\\Hair3), số 15-31
        "Undercut", "Mohawk Warrior", "Dread Topknot", "Rocker Mullet", "Spiky Quiff", "Man Bun", "Classic Afro", "Spiky Punk", "Slicked Nape", "Punk Fringe", "Cornrows", "Warrior Flow", "Buzz Fade", "Side Swept", "Executive", "Textured Quiff", "Textured Quiff Wide" };
    static readonly string[] HairRes = { null, "Hair_Buzzed", "Hair_Mohawk", "Hair_SlickedBack", "Hair_ShortSpiky", "Hair_ShortSidePart", "Hair_LongSlicked", "Hair_Dreadlocks",
        "Hair_SquareCrop", "Hair_Feathered90s", "Hair_SpikedUp", "Hair_CurlyVolume", "Hair_NeatSidePart", "Hair_ChoppySpikes", "Hair_TexturedCrop",
        "Hair_Undercut", "Hair_MohawkWarrior", "Hair_DreadTopknot", "Hair_RockerMullet", "Hair_SpikyQuiff", "Hair_ManBun", "Hair_ClassicAfro", "Hair_SpikyPunk", "Hair_SlickedNape", "Hair_PunkFringe", "Hair_Cornrows", "Hair_WarriorFlow", "Hair_BuzzFade", "Hair_SideSwept", "Hair_Executive", "Hair_TexturedQuiff", "Hair_TexturedQuiffWide" };
    public static bool HairHasTip(int i) => i == 4 || (i >= 8 && i != 21);   // 21 = Classic Afro: một màu
      // có màu ngọn riêng (vật liệu Hair_Frost)
    public static readonly string[] TailNames = { "Không", "Đuôi dài", "Đuôi ngựa" };
    static readonly string[] TailRes = { null, "Tail_Long", "Tail_Ponytail" };
    public static readonly string[] BeardNames = { "Không", "Râu quai nón", "Râu cằm (chinstrap)", "Móng ngựa", "Râu vòng", "Râu dài rậm", "Ria mép", "Râu dê" };
    static readonly string[] BeardRes = { null, "Beard_Full", "Beard_Chinstrap", "Beard_Horseshoe", "Beard_Circle", "Beard_LongBushy", "Beard_Mustache", "Beard_Goatee" };
    public static readonly string[] EyeNames = { "Default", "Monolid", "Big", "Blank", "Red", "Demon", "None" };
    public const int EyeNone = 6;
    // u50: 8 mặt nạ mới ở CUỐI (hồ sơ lưu theo số thứ tự nên không được chèn giữa)
    public static readonly string[] MaskNames = { "Không", "LuchaHood", "HalfHood",
        "Luchador Full", "Open Jaw", "Upper Cowl", "Lower Half", "Domino", "Balaclava Slit", "Phantom Half", "Full Blank",
        // u51: face paint gộp vào cùng danh sách (từ số PaintFirst, theo đúng thứ tự PaintNames 1-12). Thêm mặt nạ / paint mới: nối vào CUỐI và sửa IsPaint
        "Paint - Skull", "Paint - Half Skull", "Paint - Kabuki", "Paint - Demon", "Paint - Clown", "Paint - Tribal",
        "Paint - Tiger", "Paint - Phoenix", "Paint - Lightning", "Paint - Flame", "Paint - Eagle", "Paint - Sun Eagle" };
    public const int PaintFirst = 11;
    public static bool IsPaint(int type) => type >= PaintFirst && type < PaintFirst + PaintRes.Length - 1;
    public static int PaintOf(int type) => IsPaint(type) ? type - PaintFirst + 1 : 0;   // số thứ tự trong PaintNames
    // ô màu 0-3 của mẫu này có dùng không (để hiện chấm màu)
    public static bool MaskUses(int type, int color) => IsPaint(type) ? PaintUses(PaintOf(type), color) : color < MaskColors(type);
    static readonly string[] MaskRes = { null, "Mask_LuchaHood", "Mask_HalfHood",
        "Mask_LuchadorFull", "Mask_OpenJaw", "Mask_UpperCowl", "Mask_LowerHalf", "Mask_Domino", "Mask_BalaclavaSlit", "Mask_PhantomHalf", "Mask_FullBlank" };
    const int MkLowerHalf = 6, MkDomino = 7, MkPhantom = 9, MkFullBlank = 10;
    // số màu dùng: mặt nạ mới chỉ có màu chính (ảnh ID toàn đen)
    public static int MaskColors(int type) => type <= 0 || IsPaint(type) ? 0 : type <= 2 ? 3 : 1;
    static bool MaskEyeHoles(int type) => type > 2 && type != MkFullBlank;   // (gồm cả face paint)
                                  // có lỗ mắt: mắt nằm bình thường
    static bool MaskCoversHair(int type) => type > 0 && !IsPaint(type) && type != MkLowerHalf && type != MkDomino && type != MkPhantom;
    static bool MaskCoversBeard(int type) => type > 0 && !IsPaint(type) && type != MkDomino && type != MkPhantom;
    static bool MaskKeepsBrows(int type) => IsPaint(type) || type == MkLowerHalf || type == MkPhantom;
    // trùm kín mặt: không ra cùng face paint khi ngẫu nhiên
    public static bool MaskFullFace(int type) => type == 1 || type == 2 || type == 3 || type == 8 || type == MkFullBlank;

    // ---------- u50: FACE PAINT (12 mẫu, 1 lưới chung FacePaint_Sheet; đổi mẫu = đổi ảnh Paint_<tên>). Lưu theo số thứ tự: thêm mẫu mới ở CUỐI ----------
    public static readonly string[] PaintNames = { "None", "Skull", "Half Skull", "Kabuki", "Demon", "Clown", "Tribal", "Tiger", "Phoenix", "Lightning", "Flame", "Eagle", "Sun Eagle" };
    static readonly string[] PaintRes = { null, "Skull", "HalfSkull", "Kabuki", "Demon", "Clown", "Tribal", "Tiger", "Phoenix", "Lightning", "Flame", "Eagle", "SunEagle" };
    // màu mặc định 1-4; null = mẫu không dùng màu đó (không hiện chấm)
    static readonly string[][] PaintDefs =
    {
        new string[] { null, null, null, null },
        new[] { "#F0EDE4", "#141414", "#8C877C", null },       // Skull
        new[] { "#F0EDE4", "#141414", "#8C877C", null },       // Half Skull
        new[] { "#F6F2EA", "#C4161C", "#17131A", null },       // Kabuki
        new[] { "#F1EDE6", "#D9541A", "#2C1A3E", null },       // Demon
        new[] { "#F1EDE4", "#6E0B12", "#171214", null },       // Clown
        new[] { "#77757A", null, null, null },                 // Tribal
        new[] { "#17130F", "#1FA37A", "#BFF0DC", null },       // Tiger
        new[] { "#8A8D92", "#C9CCD1", "#3C3F45", null },       // Phoenix
        new[] { "#E8B21C", null, "#121114", null },            // Lightning
        new[] { "#C4201A", "#FFB21E", "#241014", "#FFFFFF" },  // Flame
        new[] { "#4A2E1B", null, null, null },                 // Eagle
        new[] { "#17456B", null, null, null },                 // Sun Eagle
    };
    public static bool PaintUses(int type, int color) => type > 0 && type < PaintDefs.Length && PaintDefs[type][color] != null;
    public static string PaintDef(int type, int color) => PaintUses(type, color) ? PaintDefs[type][color] : "#FFFFFF";
    static bool? paintOk;
    public static bool PaintAvailable { get { if (paintOk == null) paintOk = Resources.Load<GameObject>(Dir + "FacePaint_Sheet") != null; return paintOk.Value; } }
    public const string MaskNewDef = "#808080", MaskMainDef = "#F2F2F2", MaskTrimDef = "#9A9EA4", MaskDetailDef = "#1A1A1A";

    static bool? available;
    // Có bộ phận đầu mới trong Resources không (chưa có thì nhân vật nam dùng tóc cũ như trước)
    public static bool Available
    {
        get
        {
            if (available == null) available = Resources.Load<GameObject>(Dir + "EyeLayer") != null;
            return available.Value;
        }
    }

    // ---------- Màu ----------
    public static Color Hex(string s, Color fallback)
    {
        if (string.IsNullOrEmpty(s)) return fallback;
        if (!s.StartsWith("#")) s = "#" + s;
        return ColorUtility.TryParseHtmlString(s, out var c) ? c : fallback;
    }
    public static bool ValidHex(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        if (!s.StartsWith("#")) s = "#" + s;
        return (s.Length == 7 || s.Length == 9) && ColorUtility.TryParseHtmlString(s, out _);
    }
    public static string ToHex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    // Các mặt nạ đang đeo, từ trong ra ngoài (lớp 1 trống mà lớp 2 có thì coi như 1 lớp)
    public struct MaskLayer { public int type, layer; public Color main, trim, detail; public string[] hex; }
    public static List<MaskLayer> Masks(WrestlerProfile p)
    {
        var l = new List<MaskLayer>();
        if (p.mask1 > 0) l.Add(new MaskLayer { type = p.mask1, main = Hex(p.mask1Main, Hex(MaskMainDef, Color.white)), trim = Hex(p.mask1Trim, Color.gray), detail = Hex(p.mask1Detail, Color.black), hex = new[] { p.mask1Main, p.mask1Trim, p.mask1Detail, p.mask1Color4 } });
        if (p.mask2 > 0) l.Add(new MaskLayer { type = p.mask2, main = Hex(p.mask2Main, Hex(MaskMainDef, Color.white)), trim = Hex(p.mask2Trim, Color.gray), detail = Hex(p.mask2Detail, Color.black), hex = new[] { p.mask2Main, p.mask2Trim, p.mask2Detail, p.mask2Color4 } });
        for (int i = 0; i < l.Count; i++) { var m = l[i]; m.layer = i + 1; l[i] = m; }
        return l;
    }

    // ---------- Ảnh (đọc pixel: cần Read/Write - Editor/WrestlerAssetImport.cs tự bật cho Head/Textures) ----------
    class Px { public Color32[] px; public int w, h; }
    static readonly Dictionary<string, Px> pxCache = new Dictionary<string, Px>();
    static Px LoadPx(string name) => LoadPxAt(TexDir, name);
    static Px LoadPxAt(string dir, string name)
    {
        string key = dir + name;
        if (pxCache.TryGetValue(key, out var c)) return c;
        Px r = null;
        var t = Resources.Load<Texture2D>(key);
        if (t != null)
        {
            try { r = new Px { px = t.GetPixels32(), w = t.width, h = t.height }; }
            catch (System.Exception e) { Debug.LogWarning("[Bộ phận] Ảnh " + key + " chưa bật Read/Write (" + e.Message + ") - chuột phải thư mục chứa ảnh > Reimport"); }
        }
        else Debug.LogWarning("[Bộ phận] Thiếu ảnh " + key);
        pxCache[key] = r;
        return r;
    }

    public static Material MakeMat(Texture tex, Color color, float smooth)
    {
        var m = new Material(Gfx.Mat(Color.white));
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        return m;
    }

    static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();

    // Tóc / râu: 1 màu
    public static Material SolidMat(Color c, float smooth = 0.3f)
    {
        string key = "solid_" + ColorUtility.ToHtmlStringRGBA(c) + "_" + smooth;
        if (matCache.TryGetValue(key, out var m) && m != null) return m;
        m = MakeMat(null, c, smooth);
        matCache[key] = m;
        return m;
    }

    // Mắt: màu = T_Eye_<loại> x lerp(1, màu tròng, mask). Red / Demon phát sáng nhẹ theo mask.
    public static Material EyeMat(int type, Color iris)
    {
        string nm = EyeNames[Mathf.Clamp(type, 0, EyeNames.Length - 2)];
        string key = "eye_" + nm + "_" + ColorUtility.ToHtmlStringRGB(iris);
        if (matCache.TryGetValue(key, out var m) && m != null) return m;
        var b = LoadPx("T_Eye_" + nm);
        var k = LoadPx("T_Eye_" + nm + "_Mask");
        if (b == null) { m = SolidMat(Color.white, 0.7f); matCache[key] = m; return m; }
        var outPx = new Color32[b.px.Length];
        bool glow = nm == "Red" || nm == "Demon";
        Color32[] emPx = glow ? new Color32[b.px.Length] : null;
        for (int i = 0; i < outPx.Length; i++)
        {
            float mk = k != null && k.px.Length == b.px.Length ? k.px[i].r / 255f : 0f;
            var c = b.px[i];
            float r = c.r / 255f * Mathf.Lerp(1f, iris.r, mk), g = c.g / 255f * Mathf.Lerp(1f, iris.g, mk), bl = c.b / 255f * Mathf.Lerp(1f, iris.b, mk);
            outPx[i] = new Color32((byte)(r * 255f), (byte)(g * 255f), (byte)(bl * 255f), 255);
            if (glow) emPx[i] = new Color32((byte)(r * mk * 255f), (byte)(g * mk * 255f), (byte)(bl * mk * 255f), 255);
        }
        var tex = new Texture2D(b.w, b.h, TextureFormat.RGBA32, true);
        tex.SetPixels32(outPx); tex.Apply(true, false);
        m = MakeMat(tex, Color.white, 0.75f);
        if (glow)
        {
            var et = new Texture2D(b.w, b.h, TextureFormat.RGBA32, true);
            et.SetPixels32(emPx); et.Apply(true, false);
            if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", et);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.white * Tune.EyeGlow);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        matCache[key] = m;
        return m;
    }

    // Mặt nạ: ảnh ID (R = viền, G = chi tiết) -> Main, lerp sang Trim theo R, sang Detail theo G
    public static Material MaskMat(int type, Color main, Color trim, Color detail)
    {
        string res = MaskRes[Mathf.Clamp(type, 0, MaskRes.Length - 1)];
        return IdMat(TexDir, "T_" + res + "_ID", main, trim, detail, 0.4f);
    }

    // Ảnh ID 3 màu (dùng chung cho mặt nạ u38 và quần u40): Main, lerp sang Trim theo R, sang Detail theo G
    public static Material IdMat(string dir, string idName, Color main, Color trim, Color detail, float smooth)
    {
        string key = "id_" + dir + idName + ColorUtility.ToHtmlStringRGB(main) + ColorUtility.ToHtmlStringRGB(trim) + ColorUtility.ToHtmlStringRGB(detail);
        if (matCache.TryGetValue(key, out var m) && m != null) return m;
        var id = LoadPxAt(dir, idName);
        if (id == null) { m = SolidMat(main, smooth); matCache[key] = m; return m; }
        var outPx = new Color32[id.px.Length];
        for (int i = 0; i < outPx.Length; i++)
        {
            float rr = id.px[i].r / 255f, gg = id.px[i].g / 255f;
            Color c = Color.Lerp(Color.Lerp(main, trim, rr), detail, gg);
            outPx[i] = c;
        }
        var tex = new Texture2D(id.w, id.h, TextureFormat.RGBA32, true);
        tex.SetPixels32(outPx); tex.Apply(true, false);
        m = MakeMat(tex, Color.white, smooth);
        matCache[key] = m;
        return m;
    }

    // ---------- u54: HÌNH XĂM (Blender\\Tattoos -> Resources/Characters/Tattoos/T_Tattoo_<vùng>_<mẫu>.bytes = PNG xám 2048, sáng = có mực; cùng UV thân nam) ----------
    // Vùng khác (Back, Arm...) sau này: thêm mảng tên + trường hồ sơ + 1 dòng gọi InkSkin.
    public static readonly string[] ChestTattoos = { "None", "Wings", "Dragon", "Tribal", "Wolf", "Samoan", "Claymore", "Demons" };   // thêm mẫu mới ở CUỐI
    public const string TattooDef = "#0C0E12";
    class Ink { public byte[] a; public int w, h, x0, y0, x1, y1; }
    static readonly Dictionary<string, Ink> inks = new Dictionary<string, Ink>();
    static Ink LoadInk(string name)
    {
        if (inks.TryGetValue(name, out var k)) return k;
        k = null;
        var ta = Resources.Load<TextAsset>("Characters/Tattoos/T_Tattoo_" + name);
        if (ta == null) { Debug.LogWarning("[Hình xăm] Thiếu Resources/Characters/Tattoos/T_Tattoo_" + name + ".bytes"); return null; }
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (t.LoadImage(ta.bytes))
        {
            var px = t.GetPixels32();
            k = new Ink { a = new byte[px.Length], w = t.width, h = t.height, x0 = t.width, y0 = t.height, x1 = -1, y1 = -1 };
            for (int i = 0; i < px.Length; i++)
            {
                byte v = px[i].r;
                if (v == 0) continue;
                k.a[i] = v;
                int x = i % k.w, y = i / k.w;
                if (x < k.x0) k.x0 = x; if (x > k.x1) k.x1 = x; if (y < k.y0) k.y0 = y; if (y > k.y1) k.y1 = y;
            }
        }
        Object.Destroy(t);
        inks[name] = k;
        return k;
    }
    // Xăm lên ảnh da: phóng ảnh da lên cỡ hình xăm (nét rõ) rồi trộn màu mực. Trả về ảnh da mới + cỡ mới.
    public static Color32[] InkSkin(Color32[] px, ref int w, ref int h, string name, string hex)
    {
        var k = LoadInk(name);
        if (k == null || k.x1 < 0) return px;
        if (k.w > w)
        {
            int s = k.w / w;
            var big = new Color32[k.w * k.h];
            for (int y = 0; y < k.h; y++)
            {
                int row = y * k.w;
                if (y % s != 0) { System.Array.Copy(big, row - k.w, big, row, k.w); continue; }
                int src = (y / s) * w;
                for (int x = 0; x < k.w; x++) big[row + x] = px[src + x / s];
            }
            px = big; w = k.w; h = k.h;
        }
        Color c = Hex(hex, new Color(0.047f, 0.055f, 0.07f));
        float r = c.r * 255f, g = c.g * 255f, b = c.b * 255f;
        for (int y = k.y0; y <= k.y1; y++)
            for (int x = k.x0; x <= k.x1; x++)
            {
                int i = y * w + x;
                byte v = k.a[i];
                if (v == 0) continue;
                float f = v / 255f * 0.88f;
                var o = px[i];
                px[i] = new Color32((byte)(o.r + (r - o.r) * f), (byte)(o.g + (g - o.g) * f), (byte)(o.b + (b - o.b) * f), 255);
            }
        return px;
    }

    // Mặt già trên da: albedo x (1 - 0.55 x mask x FaceAged). Gọi trong PaintBody (cùng UV thân).
    public static void AgeSkin(Color32[] px, int w, int h, float aged)
    {
        if (aged <= 0.001f) return;
        var k = LoadPx("T_Face_Aged_Mask");
        if (k == null) return;
        for (int y = 0; y < h; y++)
        {
            int ky = Mathf.Min(k.h - 1, y * k.h / h);
            for (int x = 0; x < w; x++)
            {
                int kx = Mathf.Min(k.w - 1, x * k.w / w);
                float mk = k.px[ky * k.w + kx].r / 255f;
                if (mk <= 0.001f) continue;
                float f = 1f - Tune.FaceAgedDarken * mk * aged;
                int i = y * w + x;
                var c = px[i];
                px[i] = new Color32((byte)(c.r * f), (byte)(c.g * f), (byte)(c.b * f), c.a);
            }
        }
    }

    // u50: face paint = ảnh màu + độ trong suốt, phủ lên da (trộn mềm; đen trong ảnh = thấy da).
    //   màu = màu1 -> lerp màu2 theo G -> lerp màu3 theo B; màu4 (chỉ Flame) ở chỗ cả 3 kênh đều sáng; độ đậm = max(R, G, B)
    const int PaintCacheMax = 16;   // kéo thanh màu sinh nhiều ảnh 1024: giữ tối đa bấy nhiêu, bỏ cái lâu không dùng nhất
    static readonly List<KeyValuePair<string, Material>> paintCache = new List<KeyValuePair<string, Material>>();
    static Material PaintMat(int type, string[] hex, bool outer)
    {
        string key = type + (outer ? "o" : "i") + string.Join("", hex);
        int ci = paintCache.FindIndex(e => e.Key == key);
        if (ci >= 0)
        {
            var e = paintCache[ci];
            paintCache.RemoveAt(ci);
            if (e.Value != null) { paintCache.Add(e); return e.Value; }
        }
        var id = LoadPx("Paint_" + PaintRes[type]);
        if (id == null) return null;
        Color a = Hex(hex[0], Color.white), b = Hex(hex[1], Color.white), c = Hex(hex[2], Color.black), d = Hex(hex[3], Color.white);
        bool four = PaintUses(type, 3);
        var o = new Color32[id.px.Length];
        for (int i = 0; i < o.Length; i++)
        {
            var q = id.px[i];
            float r = q.r / 255f, g = q.g / 255f, bl = q.b / 255f;
            float al = r > g ? (r > bl ? r : bl) : (g > bl ? g : bl);
            float x = a.r + (b.r - a.r) * g, y = a.g + (b.g - a.g) * g, z = a.b + (b.b - a.b) * g;
            x += (c.r - x) * bl; y += (c.g - y) * bl; z += (c.b - z) * bl;
            if (four)
            {
                float w = Mathf.Clamp01((Mathf.Min(r, Mathf.Min(g, bl)) - 0.75f) * 4f);
                x += (d.r - x) * w; y += (d.g - y) * w; z += (d.b - z) * w;
            }
            o[i] = new Color32((byte)(x * 255f + 0.5f), (byte)(y * 255f + 0.5f), (byte)(z * 255f + 0.5f), (byte)(al * 255f + 0.5f));
        }
        var tex = new Texture2D(id.w, id.h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(o); tex.Apply(true, true);
        var m = MakeMat(tex, Color.white, 0.25f);
        Prop.MakeTransparentMat(m);
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - (outer ? 19 : 20);   // trước kính / lồng trong suốt
        paintCache.Add(new KeyValuePair<string, Material>(key, m));
        while (paintCache.Count > PaintCacheMax)
        {
            var old = paintCache[0].Value;
            paintCache.RemoveAt(0);
            if (old != null) { Object.Destroy(old.mainTexture); Object.Destroy(old); }
        }
        return m;
    }

    // ---------- Gắn bộ phận ----------
    // Gọi trong CharacterModel.Build (nhân vật nam). Trả về false nếu chưa có bộ phận mới.
    public static bool Attach(Transform modelRoot, Dictionary<string, Transform> bones, WrestlerProfile p, Material body)
    {
        if (!Available) return false;
        Color hairC = p.HairColorM, tipC = Hex(p.hairTipHex, Color.white), beardC = Hex(p.beardHex, hairC);
        var masks = Masks(p);
        var hide = CharacterWear.Hides(p);   // u53: mũ / mặt nạ phụ kiện che tóc, râu, lông mày (chỉ ẩn hình, không đổi lựa chọn đã lưu)

        int h = WrestlerProfile.Wrap(p.hair2, HairRes.Length);
        if (HairRes[h] != null && !hide.hair) AttachOne(modelRoot, bones, HairRes[h], "Head_Hair", n => n.Contains("Frost") ? SolidMat(tipC, 0.35f) : SolidMat(hairC, 0.35f));
        int tl = WrestlerProfile.Wrap(p.tail, TailRes.Length);
        if (TailRes[tl] != null && !hide.hair) AttachOne(modelRoot, bones, TailRes[tl], "Head_Tail", n => SolidMat(hairC, 0.35f));
        int bd = WrestlerProfile.Wrap(p.beard, BeardRes.Length);
        if (BeardRes[bd] != null && !hide.beard) AttachOne(modelRoot, bones, BeardRes[bd], "Head_Beard", n => SolidMat(beardC, 0.25f));
        // u51: xếp lớp da -> ô trong -> ô ngoài -> mắt. Ô nào cũng có thể là mặt nạ hoặc face paint.
        //   paint ở trong: sát da, mặt nạ ngoài dùng Layer2 (xa hơn). paint ở ngoài: lưới nới to quanh đầu để nằm trên mặt nạ trong.
        foreach (var mk in masks)
        {
            var mm = mk;
            if (!IsPaint(mm.type)) { AttachOne(modelRoot, bones, MaskRes[mm.type], "Head_Mask" + mm.layer, n => MaskMat(mm.type, mm.main, mm.trim, mm.detail)); continue; }
            if (!PaintAvailable) { Debug.LogWarning("[Bộ phận] Thiếu FacePaint_Sheet, không vẽ được " + MaskNames[mm.type]); continue; }
            bool outer = mm.layer > 1;
            var pm = PaintMat(PaintOf(mm.type), mm.hex, outer);
            if (pm != null) AttachOne(modelRoot, outer ? PaintBones(modelRoot, bones, IsPaint(masks[0].type) ? 1.005f : Tune.PaintOuterScale) : bones, "FacePaint_Sheet", "Head_FacePaint" + mm.layer, n => pm);
        }
        // Lớp mắt phẳng (luôn dùng, thay nhãn cầu gốc)
        int et = Mathf.Clamp(p.eyeType, 0, EyeNames.Length - 1);
        Material eyeM;
        int solid = masks.FindLastIndex(k => !MaskEyeHoles(k.type));   // u50: mặt nạ có lỗ mắt thì chỗ mắt là màu da
        if (et == EyeNone) eyeM = SolidMat(solid >= 0 ? masks[solid].main : p.SkinColor, 0.3f);
        else eyeM = EyeMat(et, Hex(p.irisHex, new Color(0.3f, 0.2f, 0.12f)));
        if (!masks.Exists(k => k.type == MkFullBlank)) AttachOne(modelRoot, bones, "EyeLayer", "Head_EyeLayer", n => eyeM);   // u50: Full Blank che kín mắt
        bool brows = !hide.brows && !masks.Exists(k => !MaskKeepsBrows(k.type));   // u50: Lower Half / Phantom Half vẫn thấy lông mày

        // Ẩn nhãn cầu gốc; đeo mặt nạ thì ẩn lông mày (giữ tóc / râu / đuôi - đã có Lift nằm ngoài mặt nạ)
        foreach (var r in modelRoot.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.gameObject.name;
            if (n == "Eyes") r.enabled = false;
            else if (n == "Eyebrows") r.enabled = brows;
        }
        return true;
    }

    // Lưới face paint gắn 100% vào xương Head: thêm 1 xương con của Head phóng to s lần quanh tâm đầu (ngang mắt) -> lưới nới ra ngoài.
    const float FaceCenterUp = 0.097f;   // tâm mặt cao hơn gốc xương Head (m, đo trong Blender)
    static Dictionary<string, Transform> PaintBones(Transform modelRoot, Dictionary<string, Transform> bones, float s)
    {
        if (!bones.TryGetValue("Head", out var head) || head == null) return bones;
        var g = new GameObject("PaintOuterBone").transform;
        g.SetParent(head, false);
        Vector3 c = head.position + modelRoot.up * (FaceCenterUp * modelRoot.lossyScale.y);   // lúc dựng nhân vật còn đứng thẳng
        g.position = c + (head.position - c) * s;
        g.localRotation = Quaternion.identity;
        g.localScale = Vector3.one * s;
        return new Dictionary<string, Transform>(bones) { ["Head"] = g };
    }

    public static SkinnedMeshRenderer AttachOne(Transform modelRoot, Dictionary<string, Transform> bones, string res, string tag, System.Func<string, Material> pick)
    {
        string path = res.Contains("/") ? res : Dir + res;   // u40: quần truyền đường dẫn đầy đủ
        var prefab = Resources.Load<GameObject>(path);
        if (prefab == null) { Debug.LogWarning("[Bộ phận] Thiếu " + path); return null; }
        var inst = Object.Instantiate(prefab);
        int idx = 0;
        SkinnedMeshRenderer first = null;
        foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var src = smr.bones;
            var nb = new Transform[src.Length];
            int miss = 0;
            for (int i = 0; i < src.Length; i++)
            {
                nb[i] = src[i] != null && bones.TryGetValue(src[i].name, out var t) ? t : null;
                if (nb[i] == null) miss++;
            }
            if (miss > 0) Debug.LogWarning("[Bộ phận] " + res + ": " + miss + " xương không tìm thấy trên nhân vật (map theo tên)");
            smr.bones = nb;
            if (smr.rootBone != null && bones.TryGetValue(smr.rootBone.name, out var rb)) smr.rootBone = rb;
            smr.transform.SetParent(modelRoot, false);
            smr.transform.localPosition = Vector3.zero;
            smr.transform.localRotation = Quaternion.identity;
            smr.transform.localScale = Vector3.one;
            smr.gameObject.name = tag + (idx++ > 0 ? "_" + idx : "");   // tên để biết mặt nạ lớp mấy khi đặt blendshape
            var mats = smr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = pick(mats[i] != null ? mats[i].name : "");
            smr.sharedMaterials = mats;
            smr.updateWhenOffscreen = true;
            if (first == null) first = smr;
        }
        Object.Destroy(inst);
        return first;
    }

    // ---------- Blendshape (gọi trong CharacterModel.ApplyBuild: lúc dựng + mỗi lần kéo dáng người) ----------
    public static void ApplyShapes(SkinnedMeshRenderer smr, Mesh mesh, WrestlerProfile p, System.Func<Mesh, string, int> find)
    {
        if (p.gender != 0) return;
        int et = Mathf.Clamp(p.eyeType, 0, EyeNames.Length - 1);
        string n = smr.gameObject.name;
        // u50: chỉ nâng bộ phận lên trên lớp mặt nạ thật sự che nó (mắt: mặt nạ không có lỗ mắt; tóc / đuôi, râu: mặt nạ trùm tới)
        int maskN = 0;
        var ms = Masks(p);
        foreach (var k in ms)
            if (n.StartsWith("Head_EyeLayer") ? !MaskEyeHoles(k.type) : n.StartsWith("Head_Beard") ? MaskCoversBeard(k.type) : MaskCoversHair(k.type)) maskN = k.layer;
        // u51: paint ở ngoài mặt nạ: tóc / râu nâng thêm 1 nấc để không chìm dưới paint
        if (maskN == 1 && ms.Count > 1 && IsPaint(ms[1].type) && !n.StartsWith("Head_EyeLayer")) maskN = 2;
        void Set(string shape, float v01)
        {
            int i = find(mesh, shape);
            if (i >= 0) smr.SetBlendShapeWeight(i, Mathf.Clamp01(v01) * 100f);
        }
        Set("Eye_Big", et == 2 ? 1f : 0f);
        Set("Eye_Monolid", et == 1 ? 1f : 0f);
        Set("Face_Aged", p.faceAged);
        Set("Lift1", maskN == 1 ? 1f : 0f);
        Set("Lift2", maskN >= 2 ? 1f : 0f);
        Set("Layer2", n.StartsWith("Head_Mask2") ? 1f : 0f);
    }
}
