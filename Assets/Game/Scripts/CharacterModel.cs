using System.Collections.Generic;
using UnityEngine;

// Dựng nhân vật 3D (Quaternius Universal Base Characters) theo hồ sơ đô vật:
// giới tính, màu da, màu quần, kiểu tóc, màu tóc.
public static class CharacterModel
{
    public const float TargetHeight = 1.95f;
    // Xoay mô hình nếu file gốc không quay mặt về +Z.
    public static float ModelYaw = 0f;

    static readonly string[] BodyRes = { "Characters/Superhero_Male_FullBody", "Characters/Superhero_Female_FullBody" };
    // u32: nhân vật nam dùng file có 4 dáng người (blendshape). Không có file thì dùng file cũ.
    const string MaleBuildsRes = "Characters/Superhero_Male_Builds";
    static string maleRes;
    static string BodyPath(int g)
    {
        if (g != 0) return BodyRes[g];
        if (maleRes == null) maleRes = Resources.Load<GameObject>(MaleBuildsRes) != null ? MaleBuildsRes : BodyRes[0];
        return maleRes;
    }
    public static readonly string[] BuildShapeNames = { "Thin", "Muscular", "Fat", "Obese" };
    static readonly string[] TexRes = { "CharTex/male", "CharTex/female" };

    public static readonly string[] GenderNames = { "Nam", "Nữ" };
    public static readonly string[] HairNames =
        { "Trọc", "Đầu đinh", "Rẽ ngôi", "Tóc dài", "Búi tóc", "Đầu đinh + râu", "Rẽ ngôi + râu", "Tóc dài + râu", "Trọc + râu" };
    static readonly string[][] HairParts =
    {
        new string[0], new[] { "Hair_Buzzed" }, new[] { "Hair_SimpleParted" }, new[] { "Hair_Long" }, new[] { "Hair_Buns" },
        new[] { "Hair_Buzzed", "Hair_Beard" }, new[] { "Hair_SimpleParted", "Hair_Beard" }, new[] { "Hair_Long", "Hair_Beard" }, new[] { "Hair_Beard" }
    };
    // Hệ số nhân màu da so với texture gốc (da sáng)
    static readonly Vector3[] SkinMul =
    {
        new Vector3(1.08f, 1.06f, 1.04f), new Vector3(1f, 1f, 1f), new Vector3(0.86f, 0.8f, 0.74f),
        new Vector3(0.7f, 0.6f, 0.52f), new Vector3(0.52f, 0.41f, 0.34f), new Vector3(0.36f, 0.28f, 0.23f)
    };

    static bool? available;
    public static bool Available
    {
        get
        {
            if (available == null)
                available = Resources.Load<GameObject>(BodyPath(0)) != null && LoadPixels(0) && WrestlerAnimator.Available;
            return available.Value;
        }
    }

    // ---------- Texture ----------
    class TexData { public Color32[] basePx, maskPx; public int w, h; public Color skinRef; public float maskLum = 1f; }
    static readonly TexData[] texData = new TexData[2];
    static Texture2D eyeTex, hair1Tex, hair2Tex;
    static readonly Dictionary<string, Material> hairMats = new Dictionary<string, Material>();
    static Material eyeMat;

    static Texture2D LoadPng(string res, bool readable)
    {
        var ta = Resources.Load<TextAsset>(res);
        if (ta == null) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        t.LoadImage(ta.bytes, !readable);
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }

    static bool LoadPixels(int g)
    {
        if (texData[g] != null) return true;
        var b = LoadPng(TexRes[g] + "_base", true);
        var m = LoadPng(TexRes[g] + "_mask", true);
        if (b == null || m == null) return false;
        texData[g] = new TexData { basePx = b.GetPixels32(), maskPx = m.GetPixels32(), w = b.width, h = b.height };
        // u46: màu da tham chiếu (trung bình vùng da ngoài quần vẽ sẵn) + độ sáng trung bình vùng quần: dùng tô vùng quần thành da
        var td = texData[g];
        double sr = 0, sg = 0, sb = 0, ml = 0; int ns = 0, nm = 0;
        for (int i = 0; i < td.basePx.Length; i += 7)
        {
            var c = td.basePx[i];
            if (td.maskPx[i].r > 128) { ml += Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255.0; nm++; }
            else if (td.maskPx[i].r < 8 && c.r > c.g && c.g > c.b && c.r > 60) { sr += c.r; sg += c.g; sb += c.b; ns++; }
        }
        td.skinRef = ns > 0 ? new Color((float)(sr / ns / 255.0), (float)(sg / ns / 255.0), (float)(sb / ns / 255.0)) : new Color(0.8f, 0.6f, 0.45f);
        td.maskLum = nm > 0 ? Mathf.Max(0.05f, (float)(ml / nm)) : 1f;
        Object.Destroy(b);
        Object.Destroy(m);
        return true;
    }

    static Material NewMat(Texture tex, Color color, float smooth)
    {
        var m = new Material(Gfx.Mat(Color.white));
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        return m;
    }

    static Material EyeMat()
    {
        if (eyeMat != null) return eyeMat;
        if (eyeTex == null) eyeTex = LoadPng("CharTex/eyes", false);
        eyeMat = NewMat(eyeTex, Color.white, 0.7f);
        return eyeMat;
    }

    static Material HairMat(int variant, Color c)
    {
        string key = variant + "_" + ColorUtility.ToHtmlStringRGB(c);
        if (hairMats.TryGetValue(key, out var m) && m != null) return m;
        if (variant == 2) { if (hair2Tex == null) hair2Tex = LoadPng("CharTex/hair2", false); }
        else if (hair1Tex == null) hair1Tex = LoadPng("CharTex/hair1", false);
        m = NewMat(variant == 2 ? hair2Tex : hair1Tex, c * 1.15f, 0.35f);
        hairMats[key] = m;
        return m;
    }

    // Tô màu da + màu quần vào texture riêng của từng đô vật.
    static void PaintBody(ref Texture2D tex, int gender, int skin, Color trunks, float aged = 0f, bool noTrunks = false, int chest = 0, string chestHex = null)
    {
        var d = texData[gender];
        var mul = SkinMul[WrestlerProfile.Wrap(skin, SkinMul.Length)];
        var px = new Color32[d.basePx.Length];
        float tr = trunks.r, tg = trunks.g, tb = trunks.b;
        for (int i = 0; i < px.Length; i++)
        {
            var b = d.basePx[i];
            float m = d.maskPx[i].r / 255f;
            float r = b.r / 255f * mul.x, g = b.g / 255f * mul.y, bl = b.b / 255f * mul.z;
            if (noTrunks)
            {
                // u46: mặc quần rời: vùng quần đùi vẽ sẵn tô thành DA (giữ sáng tối) - không lộ quần trắng ra ngoài quần xì
                if (m > 0.001f)
                {
                    float k = Mathf.Clamp(Mathf.Max(b.r, Mathf.Max(b.g, b.b)) / 255f / d.maskLum, 0.6f, 1.3f);
                    r += (d.skinRef.r * mul.x * k - r) * m;
                    g += (d.skinRef.g * mul.y * k - g) * m;
                    bl += (d.skinRef.b * mul.z * k - bl) * m;
                }
            }
            else if (m > 0.001f)
            {
                float lum = Mathf.Max(b.r, Mathf.Max(b.g, b.b)) / 255f / 0.65f;
                r += (tr * lum - r) * m;
                g += (tg * lum - g) * m;
                bl += (tb * lum - bl) * m;
            }
            px[i] = new Color32((byte)(Mathf.Clamp01(r) * 255f), (byte)(Mathf.Clamp01(g) * 255f), (byte)(Mathf.Clamp01(bl) * 255f), 255);
        }
        if (gender == 0) CharacterHead.AgeSkin(px, d.w, d.h, aged);   // u38: nếp nhăn mặt già
        int w = d.w, h = d.h;
        if (gender == 0 && chest > 0) px = CharacterHead.InkSkin(px, ref w, ref h, "Chest_" + CharacterHead.ChestTattoos[chest], chestHex);   // u54: hình xăm (dưới áo, phụ kiện)
        if (tex == null || tex.width != w || tex.height != h)
        {
            if (tex != null) Object.Destroy(tex);
            tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
        }
        tex.SetPixels32(px);
        tex.Apply(true, false);
    }

    // ---------- Dựng mô hình ----------
    public static GameObject Build(Transform parent, WrestlerProfile p, ref Texture2D bodyTex, ref Material bodyMat, out Animator animator)
    {
        animator = null;
        int g = Mathf.Clamp(p.gender, 0, 1);
        if (!LoadPixels(g)) return null;
        var prefab = Resources.Load<GameObject>(BodyPath(g));
        if (prefab == null) return null;

        var go = Object.Instantiate(prefab, parent, false);
        go.name = "Model";
        go.transform.localRotation = Quaternion.Euler(0f, ModelYaw, 0f);

        bool newHead = g == 0 && CharacterHead.Available;   // u38: bộ phận đầu mới (nam)
        // u41: mặc quần rời thì KHÔNG vẽ quần trên da (u40 tô màu quần lên vùng đó làm quần xì trông như quần short)
        PaintBody(ref bodyTex, g, p.skin, p.TrunksColor, newHead ? p.faceAged : 0f, CharacterPants.Wearing(p), WrestlerProfile.Wrap(p.tattooChest, CharacterHead.ChestTattoos.Length), p.tattooChestHex);
        if (bodyMat == null) bodyMat = NewMat(bodyTex, Color.white, 0.25f);
        else { bodyMat.mainTexture = bodyTex; if (bodyMat.HasProperty("_BaseMap")) bodyMat.SetTexture("_BaseMap", bodyTex); }

        var bones = new Dictionary<string, Transform>();
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            if (!bones.ContainsKey(t.name)) bones[t.name] = t;

        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = PickMat(mats[i], bodyMat, newHead ? p.HairColorM : p.HairColor);
            r.sharedMaterials = mats;
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }

        if (newHead) CharacterHead.Attach(go.transform, bones, p, bodyMat);   // u38: tóc / đuôi / râu / mặt nạ / mắt phẳng
        if (g == 0) { CharacterPants.Attach(go.transform, bones, p); CharacterWear.Attach(go.transform, bones, p); }   // u40: quần; u49: áo + giày (map xương theo tên)
        else
            foreach (var part in HairParts[WrestlerProfile.Wrap(p.hairStyle, HairParts.Length)])
                AttachHair(go.transform, bones, part, p.HairColor, bodyMat);
        ApplyBuild(go, p);   // u32: dáng người

        // Chuẩn hoá chiều cao
        var bounds = new Bounds(go.transform.position, Vector3.zero);
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r.gameObject.name.StartsWith(CharacterWear.UpTag)) continue;   // u53: sừng / cánh / lửa cao hơn đầu không được làm nhân vật bị thu nhỏ
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        if (any && bounds.size.y > 0.01f)
        {
            float s = TargetHeight / (bounds.size.y / Mathf.Max(0.0001f, parent.lossyScale.y));
            go.transform.localScale = go.transform.localScale * s;
        }

        animator = go.GetComponent<Animator>();
        if (animator == null) animator = go.AddComponent<Animator>();
        var wa = go.AddComponent<WrestlerAnimator>();
        wa.Setup(animator);
        return go;
    }

    // u32: đặt 4 dáng người (Thin, Muscular, Fat, Obese) cho mọi lưới có blendshape cùng tên. Thiếu thì bỏ qua.
    public static void ApplyBuild(GameObject model, WrestlerProfile p)
    {
        if (model == null || p == null) return;
        float[] v = new float[4];
        WrestlerProfile.ShapeValues(p.weight, p.muscle, v);   // u44: 3 trục -> 4 blendshape
        foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mesh = smr.sharedMesh;
            if (mesh == null || mesh.blendShapeCount == 0) continue;
            for (int k = 0; k < BuildShapeNames.Length; k++)
            {
                int idx = FindShape(mesh, BuildShapeNames[k]);
                if (idx >= 0) smr.SetBlendShapeWeight(idx, Mathf.Clamp01(v[k]) * 100f);   // Unity: thang 0-100
            }
            CharacterHead.ApplyShapes(smr, mesh, p, FindShape);   // u38: mắt / mặt già / Lift / Layer2
        }
    }

    // Tìm blendshape theo tên (Unity có thể thêm tiền tố kiểu "SuperHero_Male.Thin")
    static int FindShape(Mesh mesh, string name)
    {
        int idx = mesh.GetBlendShapeIndex(name);
        if (idx >= 0) return idx;
        for (int i = 0; i < mesh.blendShapeCount; i++)
            if (mesh.GetBlendShapeName(i).EndsWith("." + name)) return i;
        return -1;
    }

    static Material PickMat(Material original, Material body, Color hair)
    {
        string n = original != null ? original.name : "";
        if (n.Contains("Eye") && !n.Contains("brow")) return EyeMat();
        if (n.Contains("Hair_2")) return HairMat(2, hair);
        if (n.Contains("Hair")) return HairMat(1, hair);
        return body;
    }

    static void AttachHair(Transform modelRoot, Dictionary<string, Transform> bones, string res, Color hairColor, Material body)
    {
        var prefab = Resources.Load<GameObject>("Characters/Hair/" + res);
        if (prefab == null) return;
        var inst = Object.Instantiate(prefab);
        foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var src = smr.bones;
            var nb = new Transform[src.Length];
            for (int i = 0; i < src.Length; i++)
                nb[i] = src[i] != null && bones.TryGetValue(src[i].name, out var t) ? t : null;
            smr.bones = nb;
            if (smr.rootBone != null && bones.TryGetValue(smr.rootBone.name, out var rb)) smr.rootBone = rb;
            smr.transform.SetParent(modelRoot, false);
            smr.transform.localPosition = Vector3.zero;
            smr.transform.localRotation = Quaternion.identity;
            smr.transform.localScale = Vector3.one;
            var mats = smr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = PickMat(mats[i], body, hairColor);
            smr.sharedMaterials = mats;
            smr.updateWhenOffscreen = true;
        }
        // Tóc dạng lưới thường (không skin): gắn vào xương đầu
        foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!bones.TryGetValue("Head", out var head)) break;
            var t = mr.transform;
            Vector3 lp = t.position; Quaternion lr = t.rotation;
            t.SetParent(head, false);
            t.localPosition = head.InverseTransformPoint(modelRoot.TransformPoint(lp));
            t.localRotation = Quaternion.Inverse(head.rotation) * modelRoot.rotation * lr;
            var mats = mr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = PickMat(mats[i], body, hairColor);
            mr.sharedMaterials = mats;
        }
        Object.Destroy(inst);
    }
}
