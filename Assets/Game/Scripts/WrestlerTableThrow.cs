using System.Collections;
using UnityEngine;

// u37 (15/12): NÉM BÀN QUA DÂY (batch 40, hoạt ảnh Blender FxTableIn / FxTableOut).
//   Khiêng bàn đứng ở sàn ngoài sát mép đài, quay mặt vào đài + Z  = ném bàn vào trong đài.
//   Khiêng bàn đứng trong đài sát dây, quay mặt ra ngoài + Z       = ném bàn ra sàn ngoài.
// Bàn bay theo đúng quỹ đạo trong Blender (TB_KEYS: khung 17 buông tay, khung 31 chạm sàn), điểm rơi được kéo về chỗ hợp lệ.
public partial class Wrestler
{
    bool tableThrowHold;                  // HeldPropPose: bàn đang theo quỹ đạo ném (tay vẫn bám)
    Vector3 tableThrowPos; Quaternion tableThrowRot;
    Prop flyingTable;                     // bàn đang bay (đã buông tay)
    float flyingTick;
    Vector3 flyingLandPos; Quaternion flyingLandRot; int flyingLandZone;

    // (khung Blender, y tâm mặt bàn, z mặt bàn, nghiêng) - copy từ fx_tablein_v1.py / fx_tableout_v1.py
    static readonly float[] TableInKeys =
    {
        1, -4.075f, -0.05f, 0,   5, -4.1f, -0.23f, 0,   9, -4.1f, -0.25f, 0,   13, -3.92f, 0.8f, 0,   15, -3.85f, 0.95f, -4,
        17, -3.7f, 1.2f, -8,   23, -2.7f, 2.1f, -14,   31, -1.55f, 0.8f, 0,   34, -1.45f, 0.86f, 2,   37, -1.4f, 0.8f, 0,   40, -1.4f, 0.8f, 0
    };
    static readonly float[] TableOutKeys =
    {
        1, -2.225f, 1.0f, 0,   5, -2.2f, 0.82f, 0,   9, -2.2f, 0.8f, 0,   13, -2.38f, 1.85f, 0,   15, -2.45f, 2.0f, -4,
        17, -2.6f, 2.25f, -8,   23, -2.9f, 2.15f, -14,   31, -4.35f, -0.25f, 0,   34, -4.42f, -0.19f, 2,   37, -4.45f, -0.25f, 0,   40, -4.45f, -0.25f, 0
    };
    const float BlFloorZ = -1.05f;        // sàn ngoài trong Blender (thảm đài z = 0)

    static void SampleTableKeys(float[] k, float f, out float y, out float z, out float pitch)
    {
        int n = k.Length / 4;
        if (f <= k[0]) { y = k[1]; z = k[2]; pitch = k[3]; return; }
        for (int i = 0; i < n - 1; i++)
        {
            float fa = k[i * 4], fb = k[i * 4 + 4];
            if (f < fa || f > fb) continue;
            float t = (f - fa) / Mathf.Max(0.001f, fb - fa);
            if (i != 6) t = t * t * (3f - 2f * t);   // đoạn 23 -> 31 rơi tự do (tuyến tính)
            y = Mathf.Lerp(k[i * 4 + 1], k[i * 4 + 5], t);
            z = Mathf.Lerp(k[i * 4 + 2], k[i * 4 + 6], t);
            pitch = Mathf.Lerp(k[i * 4 + 3], k[i * 4 + 7], t);
            return;
        }
        int l = (n - 1) * 4;
        y = k[l + 1]; z = k[l + 2]; pitch = k[l + 3];
    }

    // Gọi khi bấm Z lúc đang khiêng bàn. n = hướng ra ngoài của cạnh đài gần nhất.
    bool TryThrowTable(Vector3 n, float edgeGap)
    {
        if (!HoldingTable || !IsFree || propAnimT < 1f) return false;
        if (Cage.SteelBlocks(transform.position)) return false;   // u47: lồng thép
        Vector3 fwd = Flat(transform.forward).normalized;
        bool into;
        if (onFloor)
        {
            if (edgeGap > Tune.TableThrowFloorGap || Vector3.Dot(fwd, -n) < 0.5f) return false;
            into = true;
        }
        else if (!onApron)
        {
            if (edgeGap > Tune.TableThrowRopeGap || Vector3.Dot(fwd, n) < 0.5f) return false;
            into = false;
        }
        else return false;
        var bm = baked != null ? BakedMove.Load(into ? "FxTableIn" : "FxTableOut") : null;
        if (bm == null) { HintProp("Thiếu hoạt ảnh " + (into ? "FxTableIn" : "FxTableOut")); return false; }
        StartCoroutine(TableThrowRoutine(bm, into, n));
        return true;
    }

    IEnumerator TableThrowRoutine(BakedMove bm, bool into, Vector3 n)
    {
        var p = heldProp;
        State = WState.Attacking;
        attackKind = 0;              // giữ đồ trong tay (TickProps)
        animSerial++;
        running = false;
        scripted = true;
        Quaternion R = Quaternion.LookRotation(-n);   // Blender: +Y = hướng vào đài (cả 2 file)
        float sc = baked.Scale;
        float zStand = into ? BlFloorZ : 0f;           // mặt P đứng trong Blender
        float[] K = into ? TableInKeys : TableOutKeys;
        Vector3 cur = transform.position;
        Vector3 p0 = bm.SamplePelvis(0, 0f);
        Vector3 anchorH = Flat(cur - R * new Vector3(p0.x * sc, 0f, p0.z * sc));
        // điểm rơi trong hoạt ảnh -> chỗ hợp lệ trong game
        SampleTableKeys(K, 31f, out float yl, out float zl, out float pl);
        Vector3 landAnim = anchorH + R * new Vector3(0f, 0f, yl * sc);
        Vector3 landWant = into ? PropManager.RingSpot(landAnim) : PropManager.LaneSnap(landAnim);
        Vector3 corr = Flat(landWant - landAnim);
        float landY = into ? GroundY : 0f;             // mặt sàn chỗ bàn rơi (game)
        float zLandBl = into ? 0f : BlFloorZ;          // mặt sàn chỗ bàn rơi (Blender)
        Quaternion landRot = into ? R : PropManager.LaneRot(landWant);
        Say(into ? "NÉM BÀN VÀO ĐÀI!" : "NÉM BÀN RA NGOÀI!");
        Debug.Log("[Bàn] " + displayName + (into ? " ném bàn qua dây vào đài" : " ném bàn qua dây ra sàn ngoài") + " -> rơi ở " + landWant.ToString("F1"));

        tableThrowHold = true;
        flyingLandPos = new Vector3(landWant.x, landY, landWant.z); flyingLandRot = landRot; flyingLandZone = into ? 0 : 2;
        StartCoroutine(FxPlay(bm, R, zStand, zStand, false, Vector3.zero, 0f, bm.frames - 1, 1f, null, true));
        var fx = bm;
        bool released = false, landed = false;
        while (fxBm == fx)
        {
            float bf = fxFrame + 1f;                    // khung Blender
            SampleTableKeys(K, bf, out float ty, out float tz, out float tp);
            float u = Mathf.InverseLerp(17f, 31f, bf);
            float yPre = cur.y + (tz - zStand) * sc, yPost = landY + (tz - zLandBl) * sc;
            Vector3 top = anchorH + R * new Vector3(0f, 0f, ty * sc) + corr * Mathf.SmoothStep(0f, 1f, u);
            top.y = Mathf.Lerp(yPre, yPost, u);
            Vector3 pos = top - Vector3.up * (p != null ? p.Height : Prop.TableHeight);   // u42: bàn kính thấp hơn
            Quaternion rot = R * Quaternion.Euler(-tp, 0f, 0f);
            if (!released)
            {
                tableThrowPos = pos; tableThrowRot = rot;
                if (bf >= 17f)
                {
                    released = true;
                    tableThrowHold = false;
                    heldProp = null;                    // buông tay: bàn bay tiếp do code
                    propAnimT = 1f;
                    flyingTable = p;
                    Sfx.Whoosh();
                }
            }
            if (released && p != null)
            {
                flyingTick = Time.time;
                if (!landed) p.transform.SetPositionAndRotation(pos, rot);
                if (!landed && bf >= 31f) { landed = true; Sfx.Slam(); CameraRig.Shake(0.15f); }
                if (landed) p.transform.SetPositionAndRotation(new Vector3(landWant.x, pos.y, landWant.z), Quaternion.Slerp(rot, landRot, 0.5f));
            }
            yield return null;
        }
        tableThrowHold = false;
        FinishFlyingTable();
        scripted = false;
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // Đặt bàn đang bay xuống chỗ rơi (cuối hoạt ảnh, hoặc khi người ném bị cắt ngang)
    void FinishFlyingTable()
    {
        var p = flyingTable;
        flyingTable = null;
        if (p == null || p.broken) return;
        p.Release(flyingLandPos, flyingLandRot, flyingLandZone, 0.15f);
        Debug.Log("[Bàn] bàn nằm ở " + (flyingLandZone == 0 ? "trong đài" : "sàn ngoài"));
    }

    // Gọi mỗi khung (TickProps): người ném bị đánh giữa chừng thì bàn vẫn rơi xuống chỗ đã định
    void TickFlyingTable()
    {
        if (flyingTable != null && Time.time - flyingTick > 0.15f) FinishFlyingTable();
        if (tableThrowHold && heldProp == null) tableThrowHold = false;
    }
}
