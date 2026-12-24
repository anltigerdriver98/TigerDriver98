using System.Collections.Generic;
using UnityEngine;

// Khán giả nhún nhảy, phấn khích khi có đòn đẹp.
public class Crowd : MonoBehaviour
{
    static Crowd inst;

    readonly List<Transform> fans = new List<Transform>();
    readonly List<float> phase = new List<float>();
    readonly List<float> baseY = new List<float>();
    float excite;

    public static void Excite()
    {
        if (inst == null) return;
        inst.excite = 2.5f;
        Sfx.Cheer();
    }

    public void Build()
    {
        inst = this;
        Color[] palette =
        {
            new Color(0.8f, 0.2f, 0.2f), new Color(0.2f, 0.4f, 0.85f), new Color(0.95f, 0.85f, 0.3f),
            new Color(0.25f, 0.7f, 0.3f), new Color(0.9f, 0.9f, 0.9f), new Color(0.15f, 0.15f, 0.15f),
            new Color(0.6f, 0.3f, 0.7f), new Color(0.95f, 0.55f, 0.2f)
        };
        Color riser = new Color(0.14f, 0.14f, 0.17f);

        for (int row = 0; row < 3; row++)
        {
            float d = 10f + row * 1.3f;   // u55: rào 9.0
            float y = row * 0.6f;
            if (y > 0f)
            {
                Gfx.Prim(PrimitiveType.Cube, transform, new Vector3(0f, y * 0.5f, d), new Vector3(2f * d + 1.3f, y, 1.3f), riser);
                if (!ArenaLayout.Loaded)
                {
                    Gfx.Prim(PrimitiveType.Cube, transform, new Vector3(d, y * 0.5f, 0f), new Vector3(1.3f, y, 2f * d), riser);
                    Gfx.Prim(PrimitiveType.Cube, transform, new Vector3(-d, y * 0.5f, 0f), new Vector3(1.3f, y, 2f * d), riser);
                }
                else   // u47: chừa hành lang 2 lối vào (|z| < 2.2), phía camera chỉ tới z -9 (như arena_v2)
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        Gfx.Prim(PrimitiveType.Cube, transform, new Vector3(sx * d, y * 0.5f, (2.2f + d) * 0.5f), new Vector3(1.3f, y, d - 2.2f), riser);
                        Gfx.Prim(PrimitiveType.Cube, transform, new Vector3(sx * d, y * 0.5f, -5.6f), new Vector3(1.3f, y, 6.8f), riser);
                    }
            }
            for (float t = -d; t <= d; t += 0.9f)
            {
                AddFan(new Vector3(t, y, d), palette);
                bool sideOk = ArenaLayout.Loaded ? (t > 2.2f || (t < -2.2f && t > -9f)) : t > -d + 1f;   // u47: chừa 2 lối vào
                if (sideOk) // không đặt khán giả ở phía camera
                {
                    AddFan(new Vector3(d, y, t), palette);
                    AddFan(new Vector3(-d, y, t), palette);
                }
            }
        }
    }

    void AddFan(Vector3 pos, Color[] palette)
    {
        Vector3 p = pos + new Vector3(Random.Range(-0.15f, 0.15f), 0.55f, Random.Range(-0.15f, 0.15f));
        var body = Gfx.Prim(PrimitiveType.Capsule, transform, p, new Vector3(0.45f, 0.55f, 0.45f), palette[Random.Range(0, palette.Length)], "Fan");
        fans.Add(body.transform);
        phase.Add(Random.Range(0f, 10f));
        baseY.Add(p.y);
    }

    void Update()
    {
        excite = Mathf.MoveTowards(excite, 0f, Time.deltaTime);
        float amp = 0.04f + excite * 0.12f;
        float speed = 4f + excite * 3f;
        float time = Time.time;
        for (int i = 0; i < fans.Count; i++)
        {
            Vector3 p = fans[i].localPosition;
            p.y = baseY[i] + Mathf.Abs(Mathf.Sin(time * speed + phase[i])) * amp;
            fans[i].localPosition = p;
        }
    }
}
