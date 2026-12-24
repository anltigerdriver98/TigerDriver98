using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Tiện ích tạo vật liệu (URP) và khối hình cơ bản.
public static class Gfx
{
    static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();
    static Material baseMat;
    static Sprite circle;

    public static Material Mat(Color c)
    {
        if (cache.TryGetValue(c, out var cached) && cached != null) return cached;
        if (baseMat == null)
        {
            // Vật liệu gốc nằm trong Assets/Game/Resources để shader luôn có trong bản build.
            baseMat = Resources.Load<Material>("WrestleLit");
            if (baseMat == null || baseMat.shader == null || !baseMat.shader.isSupported)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Simple Lit");
                if (sh == null) Debug.LogError("Không tìm thấy shader URP Lit");
                baseMat = new Material(sh);
            }
        }
        var m = new Material(baseMat);
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.3f);
        cache[c] = m;
        return m;
    }

    public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Color color, string name = null)
    {
        var go = GameObject.CreatePrimitive(type);
        if (name != null) go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = Mat(color);
        return go;
    }

    public static Sprite Circle()
    {
        if (circle != null) return circle;
        const int s = 128;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[s * s];
        float r = s / 2f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d);
                px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        circle = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        return circle;
    }
}
