using UnityEngine;

// Âm thanh được tạo bằng code (chưa cần file âm thanh).
public static class Sfx
{
    static AudioSource src;
    static AudioClip hit, slam, whoosh, bell, rope, cheer, count, cage;

    public static void Init(GameObject host)
    {
        src = host.AddComponent<AudioSource>();
        src.playOnAwake = false;

        hit = Make("hit", 0.18f, t => N() * Mathf.Exp(-t * 30f) * 0.7f + Mathf.Sin(2f * Mathf.PI * 120f * t) * Mathf.Exp(-t * 18f) * 0.8f);
        slam = Make("slam", 0.5f, t => N() * Mathf.Exp(-t * 12f) * 0.6f + Mathf.Sin(2f * Mathf.PI * 55f * t) * Mathf.Exp(-t * 7f));
        whoosh = Make("whoosh", 0.2f, t => N() * Mathf.Sin(Mathf.PI * t / 0.2f) * 0.25f);
        rope = Make("rope", 0.3f, t => Mathf.Sin(2f * Mathf.PI * (90f + 40f * t) * t) * Mathf.Exp(-t * 10f) * 0.6f);
        cage = Make("cage", 0.9f, t => (Mathf.Sin(2f * Mathf.PI * 410f * t) + 0.7f * Mathf.Sin(2f * Mathf.PI * 663f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1190f * t) + N() * 0.5f) * Mathf.Exp(-t * 6f) * (0.7f + 0.3f * Mathf.Sin(t * 95f)) * 0.3f);   // u58: lưới sắt
        count = Make("count", 0.15f, t => (N() * 0.5f + Mathf.Sin(2f * Mathf.PI * 90f * t)) * Mathf.Exp(-t * 25f));
        bell = Make("bell", 1.6f, t => (Mathf.Sin(2f * Mathf.PI * 1250f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 1870f * t)
                                         + 0.3f * Mathf.Sin(2f * Mathf.PI * 2710f * t)) * Mathf.Exp(-t * 3f) * 0.25f);
        cheer = MakeCrowd("cheer", 1.8f, true);

        var amb = host.AddComponent<AudioSource>();
        amb.clip = MakeCrowd("crowd", 4f, false);
        amb.loop = true;
        amb.volume = 0.3f;
        amb.Play();
    }

    static float N() => Random.value * 2f - 1f;

    static AudioClip Make(string name, float len, System.Func<float, float> f)
    {
        const int sr = 44100;
        int n = Mathf.CeilToInt(len * sr);
        var d = new float[n];
        for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)sr), -1f, 1f);
        var c = AudioClip.Create(name, n, 1, sr, false);
        c.SetData(d, 0);
        return c;
    }

    static AudioClip MakeCrowd(string name, float len, bool swell)
    {
        const int sr = 44100;
        int n = Mathf.CeilToInt(len * sr);
        var d = new float[n];
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            lp += (N() - lp) * 0.08f;
            lp2 += (lp - lp2) * 0.3f;
            float env;
            if (swell) env = Mathf.Sin(Mathf.PI * t / len);
            else env = Mathf.Clamp01(Mathf.Min(t, len - t) / 0.3f) * 0.6f + 0.4f;
            d[i] = Mathf.Clamp(lp2 * 3f * env * (1f + 0.3f * Mathf.Sin(t * 7f)), -1f, 1f);
        }
        var c = AudioClip.Create(name, n, 1, sr, false);
        c.SetData(d, 0);
        return c;
    }

    static void P(AudioClip c, float vol, float pitchVar = 0.1f)
    {
        if (src == null || c == null) return;
        src.pitch = 1f + Random.Range(-pitchVar, pitchVar);
        src.PlayOneShot(c, vol);
    }

    public static void Hit() => P(hit, 0.9f);
    public static void Slam() => P(slam, 1f);
    public static void Whoosh() => P(whoosh, 0.5f);
    public static void Rope() => P(rope, 0.7f);
    public static void Cage() => P(cage, 0.9f);
    public static void Count() => P(count, 1f, 0f);
    public static void Bell() => P(bell, 0.8f, 0f);
    public static void Cheer() => P(cheer, 0.8f);
}
