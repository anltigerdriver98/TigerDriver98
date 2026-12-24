using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// Đòn làm sẵn trong Blender cho 2 người (người ra đòn = 0, người chịu đòn = 1).
// File Resources/Moves/<tên>.txt do script Blender export_baked.py xuất ra.
// u59: Unity tự đổi file chữ đó thành bản nhị phân gọn <tên>.bytes (Editor/WrestlerBuild.cs), bản chữ chuyển sang Assets/Game/MovesSrc~ (không đóng gói). Còn file chữ thì vẫn đọc được.
// Mỗi khung: vị trí hông + góc xoay (so với tư thế gốc) của từng xương, tính trong hệ toạ độ của người ra đòn.
public class BakedMove
{
    public int fps = 30, frames;
    public float h0 = 0.95f;
    public readonly string[][] bones = new string[2][];
    public readonly Vector3[][] pelvis = new Vector3[2][];
    public readonly Quaternion[][] rot = new Quaternion[2][]; // [char][frame * nBones + bone]

    static readonly Dictionary<string, BakedMove> cache = new Dictionary<string, BakedMove>();

    public float Duration => (frames - 1) / (float)fps;

    public static BakedMove Load(string name)
    {
        if (cache.TryGetValue(name, out var m)) return m;
        m = null;
        var ta = Resources.Load<TextAsset>("Moves/" + name);
        if (ta != null)
        {
            try { var raw = ta.bytes; m = IsBinary(raw) ? FromBinary(raw) : Parse(ta.text); }
            catch (System.Exception e) { Debug.LogWarning("BakedMove " + name + ": " + e.Message); m = null; }
        }
        cache[name] = m;
        return m;
    }

    // ---------- u59: dạng nhị phân ----------
    // "WMB1" · fps (1 byte) · số khung (2) · h0 (float) · mỗi người: số xương (1), tên xương, rồi dữ liệu.
    // Dữ liệu: từng kênh một (3 kênh hông, 3 kênh cho mỗi xương), mỗi kênh = chênh lệch giữa các khung, byte thấp để riêng, byte cao để riêng (nén rất tốt).
    // Hông: 0.5 mm. Góc xoay: 3 thành phần nhỏ, 15 bit (sai dưới 0.02 độ); thành phần lớn nhất tính lại, vị trí của nó nằm ở bit cuối.
    public const float PosScale = 2000f, RotRange = 0.7072f;
    public static bool IsBinary(byte[] b) => b != null && b.Length > 11 && b[0] == 'W' && b[1] == 'M' && b[2] == 'B' && b[3] == '1';
    public static BakedMove FromBinary(byte[] b)
    {
        int o = 4;
        var m = new BakedMove { fps = b[o] };
        m.frames = b[o + 1] | b[o + 2] << 8;
        m.h0 = System.BitConverter.ToSingle(b, o + 3);
        o += 7;
        int n = m.frames;
        for (int c = 0; c < 2; c++)
        {
            int nb = b[o++];
            m.bones[c] = new string[nb];
            for (int k = 0; k < nb; k++) { int l = b[o++]; m.bones[c][k] = System.Text.Encoding.ASCII.GetString(b, o, l); o += l; }
            int ch = 3 + nb * 3, size = ch * n;
            var v = new ushort[size];
            for (int k = 0; k < ch; k++)
            {
                ushort acc = 0;
                for (int f = 0; f < n; f++) { int i = k * n + f; acc = (ushort)(acc + (b[o + i] | b[o + size + i] << 8)); v[i] = acc; }
            }
            o += size * 2;
            var pel = m.pelvis[c] = new Vector3[n];
            var rt = m.rot[c] = new Quaternion[n * nb];
            for (int f = 0; f < n; f++) pel[f] = new Vector3((short)v[f] / PosScale, (short)v[n + f] / PosScale, (short)v[2 * n + f] / PosScale);
            for (int k = 0; k < nb; k++)
                for (int f = 0; f < n; f++)
                {
                    int i = (3 + k * 3) * n + f;
                    ushort x = v[i], y = v[i + n], z = v[i + 2 * n];
                    float p = Unq(x), q = Unq(y), r = Unq(z), w = Mathf.Sqrt(Mathf.Max(0f, 1f - p * p - q * q - r * r));
                    int big = (x & 1) | (y & 1) << 1;
                    rt[f * nb + k] = big == 0 ? new Quaternion(w, p, q, r) : big == 1 ? new Quaternion(p, w, q, r) : big == 2 ? new Quaternion(p, q, w, r) : new Quaternion(p, q, r, w);
                }
        }
        return m;
    }
    static float Unq(ushort v) => ((v >> 1) / 16383.5f - 1f) * RotRange;

    public static BakedMove Parse(string text)
    {
        var ci = CultureInfo.InvariantCulture;
        var lines = text.Split('\n');
        int li = 0;
        var head = lines[li++].Trim().Split(' ');
        var m = new BakedMove { fps = int.Parse(head[2], ci), frames = int.Parse(head[3], ci), h0 = float.Parse(head[4], ci) };
        for (int c = 0; c < 2; c++)
        {
            var bl = lines[li++].Trim().Split(' ');
            int nb = bl.Length - 1;
            m.bones[c] = new string[nb];
            for (int b = 0; b < nb; b++) m.bones[c][b] = bl[b + 1];
            m.pelvis[c] = new Vector3[m.frames];
            m.rot[c] = new Quaternion[m.frames * nb];
            for (int f = 0; f < m.frames; f++)
            {
                var v = lines[li++].Trim().Split(' ');
                m.pelvis[c][f] = new Vector3(float.Parse(v[0], ci), float.Parse(v[1], ci), float.Parse(v[2], ci));
                for (int b = 0; b < nb; b++)
                {
                    int k = 3 + b * 4;
                    m.rot[c][f * nb + b] = new Quaternion(float.Parse(v[k], ci), float.Parse(v[k + 1], ci),
                        float.Parse(v[k + 2], ci), float.Parse(v[k + 3], ci));
                }
            }
        }
        return m;
    }

    // frame tính từ 0 (khung 1 trong Blender = 0)
    public Vector3 SamplePelvis(int c, float frame)
    {
        frame = Mathf.Clamp(frame, 0f, frames - 1);
        int i = Mathf.Min((int)frame, frames - 2);
        return Vector3.Lerp(pelvis[c][i], pelvis[c][i + 1], frame - i);
    }

    public Quaternion SampleRot(int c, int bone, float frame)
    {
        frame = Mathf.Clamp(frame, 0f, frames - 1);
        int nb = bones[c].Length;
        int i = Mathf.Min((int)frame, frames - 2);
        return Quaternion.Slerp(rot[c][i * nb + bone], rot[c][(i + 1) * nb + bone], frame - i);
    }
}

// Gắn vào mô hình 3D: đè tư thế của đòn làm sẵn lên hoạt ảnh thường (chạy sau Animator).
[DefaultExecutionOrder(200)]
public class BakedPosePlayer : MonoBehaviour
{
    public Transform root;          // transform của Wrestler
    public float frame;             // khung hiện tại (0 = khung đầu)

    BakedMove move;
    int ch;
    Transform anchor;               // người ra đòn: gốc toạ độ của đòn
    int headIdx = -1;
    Transform[] bones;
    Quaternion[] restRel;           // tư thế gốc của xương, so với hướng của Wrestler
    float scale = 1f;
    public float Scale => scale;
    public Vector3 SnapPelvis => snapPelvis;
    // Lệch vị trí ban đầu của người ra đòn, giảm dần về 0 tới khung correctionEnd
    [System.NonSerialized] public Vector3 correction;
    [System.NonSerialized] public float correctionEnd = 1f;
    [System.NonSerialized] public float correctionHold;   // u50: giữ nguyên độ lệch tới khung này rồi mới giảm (đứng yên trên cột tới lúc bật)
    // correctionIn: tăng dần từ 0 (khung correctionStart) tới đủ (khung correctionEnd) rồi giữ nguyên — dùng để dời điểm tiếp đất
    [System.NonSerialized] public bool correctionIn;
    [System.NonSerialized] public float correctionStart;
    // Bước chân khi di chuyển trong thế giữ (chỉ người ra đòn): 0..1 và pha bước
    [System.NonSerialized] public float walk, walkPhase;
    int[] legSide, legSeg, armSide, armSeg;
    // Đ đung đưa khi bị giữ (stall): 0 = chân, 1 = tay
    [System.NonSerialized] public float dangle;
    [System.NonSerialized] public int dangleMode;
    int pelvisIdx = -1;

    float weight, targetWeight, fadeSpeed = 6f;
    Quaternion[] snapRot;
    Vector3 snapPelvis;
    bool useSnap;

    static readonly Quaternion Flip = Quaternion.Euler(0f, 180f, 0f);

    public bool Active => weight > 0f || targetWeight > 0f;
    public BakedMove Current => targetWeight > 0f ? move : null;   // file đang phát (null nếu đã dừng)

    public void SetAnchor(Transform t) { anchor = t; }   // u57: đổi mốc giữa chừng (mốc mới phải trùng chỗ mốc cũ)

    public bool Play(BakedMove m, int character, Transform anchorRoot, float fadeIn = 0.2f)
    {
        if (m == null || root == null) return false;
        var smr = BodyRenderer();
        if (smr == null) return false;

        move = m; ch = character; anchor = anchorRoot; frame = 0f;
        walk = 0f;
        correction = Vector3.zero;
        correctionIn = false;
        correctionHold = 0f;
        var names = m.bones[ch];
        bones = new Transform[names.Length];
        restRel = new Quaternion[names.Length];
        var bp = smr.sharedMesh.bindposes;
        var sb = smr.bones;
        // so với Visual (cha của mô hình) để không bị ảnh hưởng bởi độ nghiêng tạm thời của Visual
        Quaternion inv = Quaternion.Inverse(transform.parent != null ? transform.parent.rotation : root.rotation);
        pelvisIdx = -1; headIdx = -1;
        legSide = new int[names.Length]; legSeg = new int[names.Length];
        armSide = new int[names.Length]; armSeg = new int[names.Length];
        dangle = 0f;
        for (int i = 0; i < names.Length; i++)
        {
            int k = System.Array.FindIndex(sb, t => t != null && t.name == names[i]);
            if (k < 0 || k >= bp.Length) continue;
            bones[i] = sb[k];
            Matrix4x4 w = smr.transform.localToWorldMatrix * bp[k].inverse;
            Quaternion r = Quaternion.LookRotation(w.GetColumn(2), w.GetColumn(1));
            restRel[i] = inv * r;
            if (names[i] == "Head") headIdx = i;
            string nm = names[i];
            if (nm.EndsWith("_l") || nm.EndsWith("_r"))
            {
                int sd = nm.EndsWith("_l") ? -1 : 1;
                if (nm.StartsWith("thigh")) { legSide[i] = sd; legSeg[i] = 1; }
                else if (nm.StartsWith("calf") || nm.StartsWith("foot") || nm.StartsWith("ball")) { legSide[i] = sd; legSeg[i] = 2; }
                else if (nm.StartsWith("upperarm")) { armSide[i] = sd; armSeg[i] = 1; }
                else if (nm.StartsWith("lowerarm") || nm.StartsWith("hand")) { armSide[i] = sd; armSeg[i] = 2; }
            }
            if (names[i] == "pelvis")
            {
                pelvisIdx = i;
                float h = Vector3.Dot((Vector3)w.GetColumn(3) - root.position, root.up);
                scale = h > 0.1f ? h / m.h0 : 1f;
            }
        }
        // Chụp lại tư thế hiện tại để chuyển mượt sang đòn
        snapRot = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++) if (bones[i] != null) snapRot[i] = bones[i].rotation;
        if (pelvisIdx >= 0) snapPelvis = bones[pelvisIdx].position;
        useSnap = true;
        weight = 0f;
        targetWeight = 1f;
        fadeSpeed = 1f / Mathf.Max(0.01f, fadeIn);
        return true;
    }

    public void Stop(float fadeOut = 0.25f)
    {
        targetWeight = 0f;
        useSnap = false;
        fadeSpeed = 1f / Mathf.Max(0.01f, fadeOut);
        if (fadeOut <= 0.01f) weight = 0f;
    }

    // Gỡ lỗi: hướng xương ở tư thế gốc (bindpose) trong hệ toạ độ của Wrestler
    public string DebugRest(string a, string b)
    {
        var smr = BodyRenderer();
        if (smr == null) return "no smr";
        var bp = smr.sharedMesh.bindposes; var sb = smr.bones;
        int ia = System.Array.FindIndex(sb, t => t != null && t.name == a);
        int ib = System.Array.FindIndex(sb, t => t != null && t.name == b);
        if (ia < 0 || ib < 0) return "missing";
        Vector3 pa = (smr.transform.localToWorldMatrix * bp[ia].inverse).GetColumn(3);
        Vector3 pb = (smr.transform.localToWorldMatrix * bp[ib].inverse).GetColumn(3);
        Vector3 d = root.InverseTransformDirection((pb - pa).normalized);
        Vector3 c = root.InverseTransformDirection((sb[ib].position - sb[ia].position).normalized);
        return a + " rest " + d.ToString("F2") + " now " + c.ToString("F2");
    }

    // Hướng từ hông tới đầu (nằm ngang) theo tư thế hiện tại
    public Vector3 HeadDirFlat()
    {
        if (bones == null || pelvisIdx < 0 || headIdx < 0 || bones[headIdx] == null) return Vector3.zero;
        Vector3 d = bones[headIdx].position - bones[pelvisIdx].position;
        d.y = 0f;
        return d.normalized;
    }

    // u56: hướng mặt (phẳng) của nhân vật ở khung hiện tại
    public Vector3 FacingFlat()
    {
        if (move == null || anchor == null || pelvisIdx < 0) return Vector3.zero;
        Vector3 d = anchor.rotation * (move.SampleRot(ch, pelvisIdx, frame) * (ch == 1 ? Vector3.back : Vector3.forward));
        d.y = 0f;
        return d.sqrMagnitude > 0.01f ? d.normalized : Vector3.zero;
    }

    // u53: ở khung hiện tại, nhân vật đang đứng thẳng (hông cao như lúc đứng + thân dựng)?
    public bool Upright => move != null && pelvisIdx >= 0 && move.SamplePelvis(ch, frame).y > move.h0 * 0.84f && (move.SampleRot(ch, pelvisIdx, frame) * Vector3.up).y > 0.85f;

    // Vị trí hông của đòn ở khung hiện tại (thế giới)
    public Vector3 BakedPelvisWorld()
    {
        if (move == null || anchor == null) return root.position;
        Vector3 p = anchor.position + anchor.rotation * (move.SamplePelvis(ch, frame) * scale);
        if (correction != Vector3.zero)
        {
            float w = correctionIn
                ? Mathf.Clamp01((frame - correctionStart) / Mathf.Max(0.01f, correctionEnd - correctionStart))
                : Mathf.Clamp01(1f - (frame - correctionHold) / Mathf.Max(0.01f, correctionEnd - correctionHold));
            p += correction * w;
        }
        return p;
    }

    SkinnedMeshRenderer BodyRenderer()
    {
        SkinnedMeshRenderer best = null;
        foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (s.sharedMesh != null && (best == null || s.bones.Length > best.bones.Length)) best = s;
        return best;
    }

    void LateUpdate()
    {
        if (move == null || bones == null) return;
        weight = Mathf.MoveTowards(weight, targetWeight, Time.deltaTime * fadeSpeed);
        if (weight >= 1f) useSnap = false;
        if (weight <= 0f) { if (targetWeight <= 0f) move = null; return; }

        Quaternion a = anchor != null ? anchor.rotation : root.rotation;
        Quaternion ai = Quaternion.Inverse(a);
        // hướng gốc của nhân vật trong đòn (không phụ thuộc root, để có thể xoay root lúc kết thúc)
        Quaternion rr = ch == 1 ? a * Quaternion.Euler(0f, 180f, 0f) : a;

        if (pelvisIdx >= 0 && bones[pelvisIdx] != null)
        {
            Vector3 src = useSnap ? snapPelvis : bones[pelvisIdx].position;
            bones[pelvisIdx].position = Vector3.Lerp(src, BakedPelvisWorld(), weight);
        }
        for (int i = 0; i < bones.Length; i++)
        {
            var t = bones[i];
            if (t == null) continue;
            Quaternion d = move.SampleRot(ch, i, frame);
            // Mô hình trong Unity ở tư thế gốc quay mặt về -Z, còn trong Blender quay về phía trước -> bù 180°
            Quaternion baked = a * d * Flip * ai * (rr * restRel[i]);
            if (walk > 0.001f && ch == 0 && legSeg[i] != 0)
            {
                // vung chân qua lại quanh trục ngang của người ra đòn, gập gối khi đưa chân lên
                float ph = walkPhase + (legSide[i] > 0 ? Mathf.PI : 0f);
                float swing = -Mathf.Sin(ph) * 26f * walk;
                float knee = Mathf.Max(0f, Mathf.Cos(ph)) * 38f * walk;
                float ang = legSeg[i] == 1 ? swing : swing + knee;
                baked = Quaternion.AngleAxis(ang, a * Vector3.right) * baked;
            }
            if (dangle > 0.001f && ch == 1)
            {
                float tt = Time.time * 2.4f;
                if (dangleMode == 0 && legSeg[i] != 0)
                {
                    float ang = Mathf.Sin(tt + (legSide[i] > 0 ? 1.4f : 0f)) * (legSeg[i] == 1 ? 9f : 15f) * dangle;
                    baked = Quaternion.AngleAxis(ang, a * Vector3.right) * baked;
                }
                else if (dangleMode == 1 && armSeg[i] != 0)
                {
                    float ang = Mathf.Sin(tt + (armSide[i] > 0 ? 1.4f : 0f)) * (armSeg[i] == 1 ? 10f : 16f) * dangle;
                    baked = Quaternion.AngleAxis(ang, a * Vector3.right) * baked;
                }
            }
            Quaternion src = useSnap ? snapRot[i] : t.rotation;
            t.rotation = weight >= 1f ? baked : Quaternion.Slerp(src, baked, weight);
        }
    }
}
