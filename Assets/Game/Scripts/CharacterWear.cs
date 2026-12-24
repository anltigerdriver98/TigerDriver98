using System.Collections.Generic;
using UnityEngine;

// u49 (22/12/2026): ÁO + GIÀY cho nhân vật NAM (xuất từ Blender\Upper body\Tops_review.blend và Blender\Boots\Boots3_review.blend
// bằng Blender\export_wear.py -> Resources/Characters/Tops, Resources/Characters/Boots). Người dùng duyệt 22/12, chọn "chỉ màu chính".
// Gắn giống quần (CharacterHead.AttachOne, map xương theo tên); blendshape Thin/Muscular/Fat/Obese đặt cùng dáng người (CharacterModel.ApplyBuild).
// Áo: 1 vật liệu M_Top (màu chính). Giày: M_Boot (màu chính) + M_Boot_Sole (đế, màu tối cố định Tune.BootSoleHex).
public static class CharacterWear
{
    public const string DefHex = "#808080";
    public static readonly string[] TopNames =
        { "None", "Tight - Tank", "Tight - Sleeveless", "Tight - Short sleeve", "Tight - Elbow sleeve", "Tight - Long sleeve", "Tight - Crop", "Tight - V-neck", "Tight - Turtleneck",
          "Baggy - Tank", "Baggy - Sleeveless", "Baggy - Short sleeve", "Baggy - Elbow sleeve", "Baggy - Long sleeve", "Baggy - Crop", "Baggy - V-neck", "Baggy - Turtleneck", "Tight - Deep Tank", "Tight - One Strap" };   // u57: thêm ở CUỐI (hồ sơ lưu số thứ tự)
    static readonly string[] TopRes =
        { null, "Top_Tight_Tank", "Top_Tight_Sleeveless", "Top_Tight_ShortSleeve", "Top_Tight_ElbowSleeve", "Top_Tight_LongSleeve", "Top_Tight_Crop", "Top_Tight_VNeck", "Top_Tight_Turtleneck",
          "Top_Baggy_Tank", "Top_Baggy_Sleeveless", "Top_Baggy_ShortSleeve", "Top_Baggy_ElbowSleeve", "Top_Baggy_LongSleeve", "Top_Baggy_Crop", "Top_Baggy_VNeck", "Top_Baggy_Turtleneck", "Top_Tight_DeepTank", "Top_Tight_OneStrap" };
    public static readonly string[] BootNames = { "None", "Amateur (low)", "Mid calf", "Under knee" };
    static readonly string[] BootRes = { null, "Boot_Amateur", "Boot_MidCalf", "Boot_UnderKnee" };

    // u52: PHỤ KIỆN tay / chân (Blender\\Accessories, export_acc28.py -> Resources/Characters/Accessories), đeo cả 2 bên. Thêm món mới ở CUỐI
    public const string PadHex = "#A8A8A8";
    public static readonly string[] ArmNames = { "None", "Wrist tape", "Wristband", "Elbow pad", "Long sleeve", "Bicep band", "Glove" };
    static readonly string[] ArmRes = { null, "Arm_WristTape", "Arm_Wristband", "Arm_ElbowPad", "Arm_LongSleeve", "Arm_BicepBand", "Arm_Glove" };
    public static readonly string[] LegNames = { "None", "Knee pad", "Thigh band", "Shin pad", "Ankle tape" };
    static readonly string[] LegRes = { null, "Leg_KneePad", "Leg_ThighBand", "Leg_ShinPad", "Leg_AnkleTape" };
    public static bool ArmHasPad(int i) => i == 3;               // món có miếng đệm = có chấm màu thứ 2
    public static bool LegHasPad(int i) => i == 1 || i == 3;
    static bool? accOk;
    public static bool AccAvailable { get { if (accOk == null) accOk = Resources.Load<GameObject>("Characters/Accessories/Arm_ElbowPad") != null; return accOk.Value; } }
    static void AttachAcc(Transform root, Dictionary<string, Transform> bones, string[] res, int i, string hex, string padHex, string tag)
    {
        i = WrestlerProfile.Wrap(i, res.Length);
        if (i == 0 || !AccAvailable) return;
        var m = Mat(hex, 0.25f); var pad = Mat(padHex, 0.3f);
        CharacterHead.AttachOne(root, bones, "Characters/Accessories/" + res[i], tag, n => n.Contains("Pad") ? pad : m);
    }

    // ---------- u53 (23/12/2026): 35 PHỤ KIỆN THÂN TRÊN + ĐẦU (Blender\\AccUpperHead -> Resources/Characters/Accessories/Body_*, Head_*) ----------
    // 7 ô, đeo nhiều ô cùng lúc. Hồ sơ lưu theo TÊN món (tên file bỏ tiền tố) nên chèn / đổi thứ tự thoải mái. Vật liệu <món>_1 / _2 / _3 = chấm màu 1 / 2 / 3.
    public const string UpTag = "AccUp";
    public class AccSlot { public string label; public int zone; public string prefix; public string[] items, names; }
    public const int SArmor = 0, SNeck = 1, SBack = 2, SHead = 3, SEars = 4, SEyes = 5, SMouth = 6;
    static AccSlot Slot(string label, int zone, string prefix, params string[] items)
    {
        var n = new string[items.Length + 1]; var it = new string[items.Length + 1];
        it[0] = n[0] = "None";
        for (int i = 0; i < items.Length; i++)
        {
            it[i + 1] = items[i];
            var sb = new System.Text.StringBuilder();   // "PoliceVest" -> "Police Vest", "Helmet2B" -> "Helmet 2B"
            for (int c = 0; c < items[i].Length; c++)
            {
                char ch = items[i][c];
                if (c > 0 && (char.IsUpper(ch) && char.IsLower(items[i][c - 1]) || char.IsDigit(ch) && !char.IsDigit(items[i][c - 1]))) sb.Append(' ');
                sb.Append(ch);
            }
            n[i + 1] = sb.ToString();
        }
        return new AccSlot { label = label, zone = zone, prefix = prefix, items = it, names = n };
    }
    public static readonly AccSlot[] Slots =
    {
        Slot("Armor", 2, "Body_", "PoliceVest", "MechArmor", "IronArmor"),
        Slot("Neck / Chest", 2, "Body_", "CrossNecklace", "ChainNecklace", "PowerCore"),
        Slot("Back", 2, "Body_", "Cape", "AngelWings", "MechWings"),
        Slot("Headgear", 0, "Head_", "Helmet1", "Helmet2", "Helmet2B", "Helmet2C", "Helmet3", "Hood", "UnicornHorn", "DemonHorns", "BatHorns", "BullHorns", "TripleHorn", "Tiara", "ForeheadGem", "BrowWing", "HornBrow", "Flame"),
        Slot("Ears", 0, "Head_", "BearEars", "AntennaEars", "LightningEars"),
        Slot("Eyewear", 0, "Head_", "RobotVisor", "SportGlasses", "Monocle", "EyeMask", "HornMask"),
        Slot("Mouth", 0, "Head_", "MouthMask", "DemonMouthMask"),
    };
    public static readonly string[] UpHex = { "#808080", "#A8A8A8", "#484848" };   // màu mặc định chấm 1 / 2 / 3
    static readonly HashSet<string> OneColor = new HashSet<string> { "ChainNecklace", "Helmet3", "Hood", "LightningEars" };
    public static int UpColors(string item) => string.IsNullOrEmpty(item) || item == "None" ? 0 : OneColor.Contains(item) ? 1 : item == "DemonMouthMask" ? 3 : 2;
    public static int UpIndex(int slot, string item) { int i = System.Array.IndexOf(Slots[slot].items, item); return i < 0 ? 0 : i; }
    static bool UpGlass(string item, int k) => item == "Flame" || (k == 1 && (item == "SportGlasses" || item == "Monocle"));
    static bool UpTwoSided(string item) => item == "Flame" || item == "Helmet1" || item.StartsWith("Helmet2") || item == "Helmet3";
    static bool? upOk;
    public static bool UpAvailable { get { if (upOk == null) upOk = Resources.Load<GameObject>("Characters/Accessories/Head_Helmet1") != null; return upOk.Value; } }

    // Món nào đang bị món khác che (chỉ để hiện hình, lựa chọn vẫn lưu nguyên)
    public struct Hide { public bool hair, beard, brows, ears, eyes, mouth; }
    public static Hide Hides(WrestlerProfile p)
    {
        var h = new Hide();
        if (p == null || p.gender != 0 || !UpAvailable) return h;
        string hd = p.GetAcc(SHead), ey = p.GetAcc(SEyes), mo = p.GetAcc(SMouth);
        bool bigEye = ey == "EyeMask" || ey == "HornMask" || ey == "RobotVisor";
        if (hd == "Helmet1" || hd.StartsWith("Helmet2") || hd == "Helmet3" || hd == "Hood") h.hair = h.ears = true;   // tóc + đuôi tóc + tai
        if (hd == "Helmet1" && bigEye) h.eyes = true;
        if (hd == "Helmet3") h.beard = h.brows = h.eyes = h.mouth = true;
        if (!h.mouth && mo != "None") h.beard = true;
        if (!h.eyes && bigEye) h.brows = true;
        return h;
    }

    static Material upBase;
    static Material UpMat(string hex, bool glass, bool two)
    {
        string key = "up|" + hex + (glass ? "|T" : "") + (two ? "|2" : "");
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        var c = CharacterHead.Hex(hex, Color.gray);
        if (glass)
        {
            // Resources/WrestleLitTransparent: giữ biến thể shader trong suốt khi build (không bị Unity cắt bỏ)
            if (upBase == null) upBase = Resources.Load<Material>("WrestleLitTransparent");
            c.a = Tune.AccGlassAlpha;
            m = upBase != null ? new Material(upBase) : CharacterHead.MakeMat(null, c, 0.6f);
            Prop.MakeTransparentMat(m);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.6f);
        }
        else m = CharacterHead.MakeMat(null, c, 0.35f);
        if (two)
        {
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.doubleSidedGI = true;
        }
        cache[key] = m;
        return m;
    }

    static void AttachUpper(Transform root, Dictionary<string, Transform> bones, WrestlerProfile p)
    {
        if (!UpAvailable) return;
        var h = Hides(p);
        for (int s = 0; s < Slots.Length; s++)
        {
            string item = p.GetAcc(s);
            if (UpIndex(s, item) == 0 || (s == SEars && h.ears) || (s == SEyes && h.eyes) || (s == SMouth && h.mouth)) continue;
            int slot = s;
            var smr = CharacterHead.AttachOne(root, bones, "Characters/Accessories/" + Slots[s].prefix + item, UpTag + s, n =>
            {
                int k = n.EndsWith("_3") || n.Contains("_3 ") ? 2 : n.EndsWith("_2") || n.Contains("_2 ") ? 1 : 0;
                return UpMat(p.accHex[slot * 3 + k], UpGlass(item, k), UpTwoSided(item));
            });
            if (smr != null && item == "Flame") smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    static bool? topsOk, bootsOk;
    public static bool TopsAvailable { get { if (topsOk == null) topsOk = Resources.Load<GameObject>("Characters/Tops/" + TopRes[1]) != null; return topsOk.Value; } }
    public static bool BootsAvailable { get { if (bootsOk == null) bootsOk = Resources.Load<GameObject>("Characters/Boots/" + BootRes[1]) != null; return bootsOk.Value; } }

    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
    static Material Mat(string hex, float smooth)
    {
        string key = hex + "|" + smooth.ToString("0.00");
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        m = CharacterHead.MakeMat(null, CharacterHead.Hex(hex, Color.gray), smooth);
        cache[key] = m;
        return m;
    }

    // ---------- u56: HOẠ TIẾT ÁO (Blender\\Upper body\\tex -> Resources/Characters/Tops/Patterns/TPAT_<tên>.bytes = PNG xám 1024, trắng = hoạ tiết) ----------
    // 1 ảnh dùng cho cả 16 áo (UV "TopUV": nửa trên ảnh = mặt trước + sườn, nửa dưới = lưng). Hồ sơ lưu theo tên.
    public static readonly string[] TopPats = { "None", "Eagle", "Cross", "Spider", "Bat", "Dragon", "Wing", "WingSide", "Skull", "Skeleton", "CenterPanel", "WingChest", "Collar", "AbShield" };
    public static string TopPatName(string p) => p == "WingSide" ? "Wing Side" : p == "CenterPanel" ? "Center Panel" : p == "WingChest" ? "Wing Chest" : p == "AbShield" ? "Ab Shield" : p;
    static readonly List<string> patLru = new List<string>();
    // u57: 3 ô hoạ tiết tô chồng: màu áo -> ô 1 -> ô 2 -> ô 3. pats = { tên, màu, tên, màu, tên, màu }
    static Material TopMat(string hex, params string[] pats)
    {
        string key = "top|" + hex;
        bool any = false;
        for (int k = 0; k < pats.Length; k += 2) if (!string.IsNullOrEmpty(pats[k]) && pats[k] != "None") { any = true; key += "|" + pats[k] + "|" + pats[k + 1]; }
        if (!any) return Mat(hex, 0.25f);
        if (cache.TryGetValue(key, out var m) && m != null) { patLru.Remove(key); patLru.Add(key); return m; }
        Color32 a = CharacterHead.Hex(hex, Color.gray);
        Color32[] px = null; int tw = 0, th = 0;
        for (int k = 0; k < pats.Length; k += 2)
        {
            if (string.IsNullOrEmpty(pats[k]) || pats[k] == "None") continue;
            var ta = Resources.Load<TextAsset>("Characters/Tops/Patterns/TPAT_" + pats[k]);
            if (ta == null) { Debug.LogWarning("[Áo] Thiếu hoạ tiết TPAT_" + pats[k]); continue; }
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(ta.bytes);
            var s = src.GetPixels32();
            if (px == null) { tw = src.width; th = src.height; px = new Color32[s.Length]; for (int i = 0; i < px.Length; i++) px[i] = a; }
            Color32 b = CharacterHead.Hex(pats[k + 1], Color.white);
            if (s.Length == px.Length) for (int i = 0; i < px.Length; i++) if (s[i].r > 0) px[i] = Color32.Lerp(px[i], b, s[i].r / 255f);
            Object.Destroy(src);
        }
        if (px == null) return Mat(hex, 0.25f);
        var tex = new Texture2D(tw, th, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
        tex.SetPixels32(px);
        tex.Apply(true, true);
        m = CharacterHead.MakeMat(tex, Color.white, 0.25f);
        cache[key] = m;
        patLru.Add(key);
        while (patLru.Count > 24)   // kéo thanh màu sinh nhiều ảnh: giữ 24 bộ gần nhất
        {
            string old = patLru[0]; patLru.RemoveAt(0);
            if (cache.TryGetValue(old, out var om) && om != null) { Object.Destroy(om.mainTexture); Object.Destroy(om); }
            cache.Remove(old);
        }
        return m;
    }

    // Gọi trong CharacterModel.Build (nam), sau quần
    public static void Attach(Transform modelRoot, Dictionary<string, Transform> bones, WrestlerProfile p)
    {
        if (p == null || p.gender != 0) return;
        AttachAcc(modelRoot, bones, ArmRes, p.arm1, p.arm1Hex, p.arm1Pad, "AccArm1");   // u52
        if (p.arm2 != p.arm1) AttachAcc(modelRoot, bones, ArmRes, p.arm2, p.arm2Hex, p.arm2Pad, "AccArm2");
        AttachAcc(modelRoot, bones, LegRes, p.leg1, p.leg1Hex, p.leg1Pad, "AccLeg1");
        if (p.leg2 != p.leg1) AttachAcc(modelRoot, bones, LegRes, p.leg2, p.leg2Hex, p.leg2Pad, "AccLeg2");
        AttachUpper(modelRoot, bones, p);   // u53
        int t = WrestlerProfile.Wrap(p.top, TopRes.Length);
        if (t > 0 && TopsAvailable)
        {
            var m = TopMat(p.topHex, p.topPat, p.topPatHex, p.topPat2, p.topPat2Hex, p.topPat3, p.topPat3Hex);
            CharacterHead.AttachOne(modelRoot, bones, "Characters/Tops/" + TopRes[t], "Top", n => m);
        }
        int b = WrestlerProfile.Wrap(p.bootType, BootRes.Length);
        if (b > 0 && BootsAvailable)
        {
            var m = Mat(p.bootsHex, 0.35f);
            var sole = Mat(Tune.BootSoleHex, 0.2f);
            CharacterHead.AttachOne(modelRoot, bones, "Characters/Boots/" + BootRes[b], "Boots", n => n.Contains("Sole") ? sole : m);
        }
    }
}
