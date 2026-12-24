using System.Collections;
using UnityEngine;

// u56 (24/12/2026): MÁI HELL IN A CELL (Blender\\Fx: basic_cellclimb_up / down, fx_cellroof_fall_back / front; xuất bằng export_new30.py -> Moves/FxCell*.txt)
//   Leo: đứng NGOÀI lồng, sát vách + Z. Trên mái đi lại, đánh, vật, khoá, đè như ở sàn (onRoof = true, onFloor + outCell cũng true). Xuống: sát mép + Z (hoặc giữ mũi tên ra ngoài).
//   Rơi: đứng gần mép mà bị Big / Running strike đánh hết Thăng bằng theo hướng ra ngoài, hoặc bị Irish Whip chạy quá mép.
//   Không mang đồ vật lên mái. Đang leo thì không bị đánh trúng. Chưa có: mái thủng, thắng bằng cách thoát lồng.
public partial class Wrestler
{
    [System.NonSerialized] public bool onRoof;
    public const float RoofY = 6.012f;
    public const float RoofLim = Cage.HiacE - 0.3f;      // đứng được tới đâu trên mái

    static Vector3 ClampRoof(Vector3 p) => new Vector3(Mathf.Clamp(p.x, -RoofLim, RoofLim), RoofY, Mathf.Clamp(p.z, -RoofLim, RoofLim));   // (lỗ thủng: Cage.OutOfHole)

    void TickRoof()
    {
        if (onRoof && (Cage.Type != Cage.Hiac || !onFloor)) onRoof = false;
        if (onRoof) outCell = true;
    }

    // ---------- u57: NHẢY TỪ NÓC LỒNG xuống người ở sàn ngoài: sát mép + A (đòn Diving nằm / đứng đã chọn) ----------
    bool roofDive;                     // DiveRoutine / TopStandRoutine sắp chạy là nhảy từ nóc
    bool RoofDiveReady()
    {
        var v = opponent;
        if (!onRoof || v == null || !v.Alive || v.onRoof || !v.onFloor || !v.outCell || v.scripted) return false;
        Vector3 p = Flat(transform.position), q = Flat(v.transform.position);
        return Cage.HiacE - Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < Tune.RoofEdge && (q - p).magnitude < Tune.RoofDiveRange;
    }
    public bool TryRoofDive(MoveDef m)
    {
        if (MatchOver || !IsFree || !RoofDiveReady() || baked == null) return false;
        var v = opponent;
        bool down = v.State == WState.Down;
        if (!down && (!v.CanBeHit || v.State == WState.OnTop || v.onTable != null)) return false;
        if (m == null) m = down ? topDownMove ?? MoveDef.DvFrogSplash : StandDive;
        roofDive = true;
        MatchManager.Big("NHẢY TỪ NÓC LỒNG!");
        Crowd.Excite();
        Debug.Log("[Mái lồng] " + displayName + " nhảy từ nóc xuống " + v.displayName + ": " + m.name);
        StartCoroutine(down ? DiveRoutine(m) : TopStandRoutine(m));
        return true;
    }
    void LeaveRoof() { onRoof = false; onFloor = true; outCell = true; onApron = false; selfOutT = Time.time; }
    // đường rơi: ngang đều, dọc nhanh dần
    void RoofFlight(Vector3 c0, float u)
    {
        u = Mathf.Clamp01(u);
        baked.correction = new Vector3(c0.x * (1f - u), c0.y * (1f - u * u), c0.z * (1f - u));
    }
    void RoofDiveLanded()
    {
        HP = Mathf.Max(1f, HP - Tune.RoofDiveSelf);
        CameraRig.Shake(0.7f);
        Crowd.Excite();
    }

    // Z ở sàn ngoài lồng sát vách = leo lên; Z trên mái sát mép = leo xuống
    bool TryRoofTransition(Vector3 p, Vector3 n, float along)
    {
        float r = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z));
        if (onRoof)
        {
            if (r < Cage.HiacE - Tune.RoofEdge) { if (isPlayer) Say("Lại gần mép mái để leo xuống"); return true; }
            StartRoofClimb("FxCellDown", n, along);
            return true;
        }
        if (Cage.Type != Cage.Hiac || !outCell || r > Cage.HiacE + Tune.RoofClimbRange + 0.05f) return false;
        if (heldProp != null) { HintProp("Thả đồ xuống trước (X+Z) rồi mới leo lồng được"); return true; }
        if (BakedMove.Load("FxCellUp") == null) return false;
        if (!StartCageHang(n, along, true)) StartRoofClimb("FxCellUp", n, along);   // u58: bám vách, leo bằng mũi tên
        return true;
    }

    void StartRoofClimb(string clip, Vector3 n, float along)
    {
        var bm = BakedMove.Load(clip);
        if (bm == null || baked == null) { Debug.LogWarning("[Mái lồng] Thiếu Resources/Moves/" + clip + ".txt"); return; }
        along = Mathf.Clamp(along, -6.2f, 6.2f);
        if (Mathf.Abs(n.x) > 0.5f && Mathf.Abs(along) < 1.4f) along = along >= 0f ? 1.4f : -1.4f;   // tránh cửa lồng
        StartCoroutine(RoofClimbRoutine(bm, clip == "FxCellUp", n, along));
    }

    // Clip: vách lồng z = 0, trong lồng / mái = +z, sàn y 0, mái y 6.012
    IEnumerator RoofClimbRoutine(BakedMove bm, bool up, Vector3 n, float along, float f0 = 0f)
    {
        State = WState.Climbing;
        attackKind = 0;
        animSerial++;
        scripted = true;
        running = false;
        knockVel = Vector3.zero;
        if (fxAnchor == null) fxAnchor = new GameObject(name + "_FxAnchor").transform;
        Quaternion R = Quaternion.LookRotation(-n);
        Vector3 wall = Side(n, Cage.HiacE, along); wall.y = 0f;
        Say(up ? displayName + " leo lên nóc lồng!" : displayName + " leo xuống");
        Debug.Log("[Mái lồng] " + displayName + (up ? " leo lên mái" : " leo xuống sàn ngoài"));

        // đi bộ tới đúng chỗ bắt đầu
        float sc = baked.Scale;
        Vector3 s0 = bm.SamplePelvis(0, 0f) * sc;
        Vector3 start = wall + R * new Vector3(s0.x, 0f, s0.z); start.y = transform.position.y;
        Vector3 from = transform.position; Quaternion q0 = transform.rotation;
        float walk = Mathf.Max(0.15f, Flat(start - from).magnitude / 2.5f);
        if (f0 <= 0f) for (float t = 0f; t < 1f; t += Time.deltaTime / walk)   // f0 > 0 (u58): đang bám vách, nối thẳng vào giữa clip
        {
            transform.SetPositionAndRotation(Vector3.Lerp(from, start, t), Quaternion.Slerp(q0, R, t * 2f));
            yield return null;
        }
        if (f0 <= 0f) transform.SetPositionAndRotation(start, R);
        fxAnchor.SetPositionAndRotation(wall, R);
        baked.Play(bm, 0, fxAnchor, f0 > 0f ? 0.2f : 0.15f);
        fxBm = bm;
        float last = bm.frames - 1, rate = bm.fps * Tune.RoofClimbRate / Mathf.Lerp(1f, TimeMult, 0.5f);
        bool hang = !up && BakedMove.Load("BsCageMove") != null;   // u58: leo xuống: qua mép xong thì vào thế bám
        for (float f = f0; f < last; f += Time.deltaTime * rate)
        {
            fxTickT = Time.time;
            baked.frame = f;
            fxAnchor.position = wall + Vector3.up * RoofScaleFix(bm, f, sc);
            Vector3 pw = baked.BakedPelvisWorld();
            transform.position = new Vector3(pw.x, Mathf.Clamp(pw.y - bm.h0 * sc, 0f, RoofY), pw.z);
            if (hang && f > 60f && bm.SamplePelvis(0, f).y <= HiacTop - HangStep - GroundY)
            {
                onFloor = true; outCell = true; onRoof = false; onApron = false;
                hangN = n; hangHiac = true; hangDown = true;
                yield return CageHangRoutine(along, HiacTop - HangStep, false);
                yield break;
            }
            yield return null;
        }
        baked.frame = last;
        Vector3 end = baked.BakedPelvisWorld();
        fxBm = null;
        onFloor = true; outCell = true; onRoof = up; onApron = false;
        transform.position = PlaceInZone(end, 2);
        transform.rotation = R;
        baked.Stop(0.2f);
        scripted = false;
        State = WState.Idle;
        if (up) { Crowd.Excite(); MatchManager.Big("LÊN NÓC LỒNG!"); }
    }

    // người cao / thấp hơn mẫu: bù để chân vẫn đúng mặt mái / mặt sàn
    static float RoofScaleFix(BakedMove bm, float f, float sc) => (1f - sc) * Mathf.Clamp(bm.SamplePelvis(0, f).y - bm.h0, 0f, RoofY);

    // Người ra đòn gọi lúc trúng: Đ (hết Thăng bằng) đứng gần mép mái, đòn hướng ra ngoài -> rơi khỏi mái
    bool TryRoofStrikeFall(Wrestler v, Quaternion R)
    {
        if (!v.onRoof) return false;
        Vector3 f = Flat(R * Vector3.forward).normalized;
        return v.TryRoofFall(f, Vector3.Dot(Flat(v.transform.forward), f) > 0.2f, DamageMult);
    }

    public bool TryRoofFall(Vector3 dir, bool front, float mult)
    {
        if (!onRoof || baked == null || MatchOver) return false;
        Vector3 p = Flat(transform.position), n = Vector3.zero;
        float best = 0.45f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 c = i == 0 ? Vector3.right : i == 1 ? Vector3.left : i == 2 ? Vector3.forward : Vector3.back;
            float d = Vector3.Dot(dir, c);
            if (Cage.HiacE - Vector3.Dot(p, c) < Tune.RoofEdge && d > best) { best = d; n = c; }
        }
        if (n == Vector3.zero) return false;
        var bm = BakedMove.Load(front ? "FxCellFallFront" : "FxCellFallBack");
        if (bm == null) return false;
        StopAllCoroutines();
        StartCoroutine(RoofFallRoutine(bm, n, front, mult));
        return true;
    }

    IEnumerator RoofFallRoutine(BakedMove bm, Vector3 n, bool front, float mult)
    {
        State = WState.Held;
        scripted = true;
        whipped = false; running = false;
        knockVel = Vector3.zero;
        throwTilt = 0f;
        attackKind = 0;
        if (fxAnchor == null) fxAnchor = new GameObject(name + "_FxAnchor").transform;
        float sc = baked.Scale, along = Mathf.Abs(n.x) > 0.5f ? transform.position.z : transform.position.x;
        Quaternion R = Quaternion.LookRotation(-n);
        Vector3 wall = Side(n, Cage.HiacE, along); wall.y = 0f;
        fxAnchor.SetPositionAndRotation(wall, R);
        Say(displayName + " RƠI KHỎI NÓC LỒNG!");
        MatchManager.Big("RƠI KHỎI NÓC LỒNG!");
        Crowd.Excite();
        Debug.Log("[Mái lồng] " + displayName + " rơi khỏi mái (" + (front ? "lao về trước" : "ngã ngửa") + ")");
        const float f0 = 5f;
        float land = front ? 62f : 70f, last = bm.frames - 1;
        baked.Play(bm, 0, fxAnchor, 0.1f);
        baked.frame = f0;
        baked.correction = Flat(transform.position) - Flat(baked.BakedPelvisWorld());
        baked.correctionHold = f0;
        baked.correctionEnd = front ? 22f : 24f;     // loạng choạng tới đúng mép rồi mới rơi
        fxBm = bm;
        bool landed = false;
        for (float f = f0; f < last; f += Time.deltaTime * bm.fps)
        {
            fxTickT = Time.time;
            baked.frame = f;
            fxAnchor.position = wall + Vector3.up * RoofScaleFix(bm, f, sc);
            Vector3 pw = baked.BakedPelvisWorld();
            if (onRoof && pw.y < RoofY) { onRoof = false; selfOutT = -99f; }
            transform.position = new Vector3(pw.x, Mathf.Clamp(pw.y - bm.h0 * sc, 0f, RoofY), pw.z);
            if (!landed && f >= land)
            {
                landed = true;
                Damage(Tune.RoofFallDmg * mult);
                balance = 0f;
                hitPop = 1f;
                Sfx.Hit(); Sfx.Slam();
                CameraRig.Shake(0.7f);
                Crowd.Excite();
            }
            yield return null;
        }
        fxBm = null;
        onRoof = false; onFloor = true; outCell = true; onApron = false;
        Vector3 hd = baked.HeadDirFlat();
        Vector3 e = PlaceInZone(baked.BakedPelvisWorld(), 2);
        transform.position = e;
        if (hd.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(-hd);
        prone = false;
        lie = 1f;
        landedFromThrow = true;
        scripted = false;
        AnchorHips(e);
        GoDown(Tune.RoofFallDown);
        baked.correction = Vector3.zero;
        if (baked.Current == bm) baked.Stop(0.3f);
    }
}
