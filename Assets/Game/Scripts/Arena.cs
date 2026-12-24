using UnityEngine;
using UnityEngine.Rendering;

// Dựng võ đài, đèn và khán đài bằng code.
public static class Arena
{
    public static void Build()
    {
        Color bg = new Color(0.04f, 0.04f, 0.07f);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.35f, 0.35f, 0.42f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = bg;
        RenderSettings.fogStartDistance = 20f;
        RenderSettings.fogEndDistance = 45f;

        var root = new GameObject("Arena").transform;

        // Sàn nhà thi đấu
        Gfx.Prim(PrimitiveType.Cube, root, new Vector3(0f, -0.05f, 0f), new Vector3(60f, 0.1f, 60f), new Color(0.09f, 0.09f, 0.11f), "Floor");
        // Thân võ đài + thảm
        Gfx.Prim(PrimitiveType.Cube, root, new Vector3(0f, 0.25f, 0f), new Vector3(9.75f, 0.5f, 9.75f), new Color(0.08f, 0.12f, 0.38f), "Apron");
        Gfx.Prim(PrimitiveType.Cube, root, new Vector3(0f, 0.495f, 0f), new Vector3(8f, 0.05f, 8f), new Color(0.86f, 0.86f, 0.88f), "Mat");
        Gfx.Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 0.522f, 0f), new Vector3(2.6f, 0.003f, 2.6f), new Color(0.75f, 0.2f, 0.2f), "Logo");

        // Trụ góc + đệm
        const float c = 4.28f;   // dây + cột nằm trên apron, ngay ngoài mép thảm (thảm 8 x 8)
        Color[] ropeColors = { new Color(0.85f, 0.1f, 0.1f), Color.white, new Color(0.15f, 0.3f, 0.9f) };
        float[] heights = { 1.05f, 1.45f, 1.85f };
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                // u55: cột to hơn, sát góc đài (arena_v2.blend); dây + đệm giữ nguyên chỗ, nối ra cột bằng tăng đơ
                const float pc = 4.72f;
                Color steel = new Color(0.35f, 0.36f, 0.4f);
                Gfx.Prim(PrimitiveType.Cylinder, root, new Vector3(sx * pc, 1.3f, sz * pc), new Vector3(0.28f, 0.8f, 0.28f), new Color(0.6f, 0.6f, 0.65f), "Post");
                Gfx.Prim(PrimitiveType.Cylinder, root, new Vector3(sx * pc, 2.12f, sz * pc), new Vector3(0.31f, 0.025f, 0.31f), steel, "PostCap");
                Gfx.Prim(PrimitiveType.Cylinder, root, new Vector3(sx * pc, 0.53f, sz * pc), new Vector3(0.31f, 0.03f, 0.31f), steel, "PostBase");
                for (int i = 0; i < 3; i++)
                {
                    var tb = Gfx.Prim(PrimitiveType.Cube, root, new Vector3(sx * (c + pc) * 0.5f, heights[i], sz * (c + pc) * 0.5f), new Vector3((pc - c) * 1.414f, 0.06f, 0.06f), steel, "Turnbuckle");
                    tb.transform.localRotation = Quaternion.Euler(0f, -45f * sx * sz, 0f);
                }
                for (int i = 0; i < 3; i++)
                    Gfx.Prim(PrimitiveType.Cube, root, new Vector3(sx * (c - 0.12f), heights[i], sz * (c - 0.12f)), new Vector3(0.24f, 0.24f, 0.24f), ropeColors[i], "Pad");
            }

        // Dây đài
        for (int i = 0; i < 3; i++)
        {
            float h = heights[i];
            Gfx.Prim(PrimitiveType.Cube, root, new Vector3(0f, h, c), new Vector3(2f * c, 0.05f, 0.05f), ropeColors[i], "Rope");
            Gfx.Prim(PrimitiveType.Cube, root, new Vector3(0f, h, -c), new Vector3(2f * c, 0.05f, 0.05f), ropeColors[i], "Rope");
            Gfx.Prim(PrimitiveType.Cube, root, new Vector3(c, h, 0f), new Vector3(0.05f, 0.05f, 2f * c), ropeColors[i], "Rope");
            Gfx.Prim(PrimitiveType.Cube, root, new Vector3(-c, h, 0f), new Vector3(0.05f, 0.05f, 2f * c), ropeColors[i], "Rope");
        }

        // u47: arena mới làm trong Blender (arena_v1.blend, xuất bằng Blender\export_arena24.py): rào có khoảng hở 2 bên,
        // lối vào 1 = ramp + sân khấu (+x), lối vào 2 = cầu thang + ban công + tường gạch (-x). Thiếu file thì dựng rào cũ.
        ArenaLayout.Loaded = false;
        if (PropMesh.Build("ArenaBarrier", root, true) != null)
        {
            bool all = true;
            foreach (var n in new[] { "ArenaRamp", "ArenaStage", "ArenaStairs", "ArenaBalcony", "ArenaBrickWall" })
                if (PropMesh.Build(n, root, true) == null) all = false;
            ArenaLayout.Loaded = all;
            Debug.Log("[Arena] Arena mới" + (all ? "" : " (thiếu vài phần - không đi lên lối vào được)"));
            if (all)
            {
                var l1 = new GameObject("StageLight").AddComponent<Light>();
                l1.type = LightType.Point; l1.transform.position = new Vector3(17.6f, 4.5f, 0f);
                l1.range = 12f; l1.intensity = 6f; l1.color = new Color(0.7f, 0.45f, 1f);
                var l2 = new GameObject("BalconyLight").AddComponent<Light>();
                l2.type = LightType.Point; l2.transform.position = new Vector3(-17.6f, 6.5f, 0f);
                l2.range = 12f; l2.intensity = 6f; l2.color = new Color(1f, 0.7f, 0.35f);
                // u48: thêm đèn dọc ramp và cầu thang
                var l3 = new GameObject("RampLight").AddComponent<Light>();
                l3.type = LightType.Point; l3.transform.position = new Vector3(12.3f, 3.2f, 0f);
                l3.range = 9f; l3.intensity = 4f; l3.color = new Color(0.85f, 0.8f, 1f);
                var l4 = new GameObject("StairsLight").AddComponent<Light>();
                l4.type = LightType.Point; l4.transform.position = new Vector3(-13.1f, 4.5f, 0f);
                l4.range = 9f; l4.intensity = 4f; l4.color = new Color(1f, 0.9f, 0.75f);
            }
        }
        // Rào chắn và màn hình lớn phía sau (arena cũ)
        Color barrier = new Color(0.25f, 0.25f, 0.3f);
        if (!ArenaLayout.Loaded) {
        Gfx.Prim(PrimitiveType.Cube, root, new Vector3(0f, 0.5f, 9f), new Vector3(18f, 1f, 0.15f), barrier, "Barrier");
        Gfx.Prim(PrimitiveType.Cube, root, new Vector3(9f, 0.5f, 0f), new Vector3(0.15f, 1f, 18f), barrier, "Barrier");
        Gfx.Prim(PrimitiveType.Cube, root, new Vector3(-9f, 0.5f, 0f), new Vector3(0.15f, 1f, 18f), barrier, "Barrier");
        Gfx.Prim(PrimitiveType.Cube, root, new Vector3(0f, 5f, 15.1f), new Vector3(14f, 5f, 0.4f), new Color(0.45f, 0.08f, 0.1f), "Screen");
        }

        // Ánh sáng
        bool hasDirectional = false;
        foreach (var rootGo in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        foreach (var l in rootGo.GetComponentsInChildren<Light>())
        {
            if (l.type != LightType.Directional) continue;
            hasDirectional = true;
            l.intensity = 0.7f;
            l.transform.rotation = Quaternion.Euler(60f, -25f, 0f);
        }
        if (!hasDirectional)
        {
            var dl = new GameObject("Directional Light").AddComponent<Light>();
            dl.type = LightType.Directional;
            dl.intensity = 0.7f;
            dl.shadows = LightShadows.Soft;
            dl.transform.rotation = Quaternion.Euler(60f, -25f, 0f);
        }
        var spot = new GameObject("RingSpotlight").AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.transform.position = new Vector3(0f, 9f, 0f);
        spot.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        spot.range = 20f;
        spot.spotAngle = 75f;
        spot.intensity = 80f;
        spot.color = new Color(1f, 0.95f, 0.85f);

        // Khán giả
        var crowd = new GameObject("Crowd").AddComponent<Crowd>();
        crowd.Build();
    }
}
