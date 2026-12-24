using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// u52 (23/12/2026): các hoạt ảnh batch46 + batch49 + batch50 (xuất bằng Blender\export_new28.py):
//   1. Đấm phải -> móc trái -> chop (BsPunchRight / BsPunchLeft / BsChop), dẫm (BsStomp / BsStompProne) + Đ giật người theo cú đánh.
//   2. Chạy (BsRun: vòng lặp khung 107-125, tiến 1.44 m) - tốc độ phát theo tốc độ chạy thật.
//   3. Ném Đ: từ sàn vào đài (BsThrowIntoRing), trong đài qua dây ra apron (BsThrowToApron), lên bàn (BsThrowTable). Bấm đúp mũi tên khi đang giữ TRƯỚC MẶT.
//   4. Leo lồng thép (BsCageClimb).
//   5. COUNTER kiểu mới: clip chuyển giao Ctr_<họ bị phản>_<họ phản> rồi vào thẳng 1 đòn ngẫu nhiên của họ phản (bảng khung nối: Resources/Moves/CtrMap.txt).
// Khung = khung Blender - 1. Hằng số: GameTuning.cs mục u52.
public partial class Wrestler
{
    // ---------- Clip ngắn chạy theo Update (tự dừng khi trạng thái đổi, không cần coroutine) ----------
    const int CLIP_HIT = 0, CLIP_FLINCH = 1, CLIP_LYING = 2;   // mình đánh · đứng bị trúng · nằm bị dẫm
    BakedMove tkBm;
    Transform tkAnchor;
    Vector3 tkOff;
    float tkF, tkSpd;
    int tkMode;

    // mốc = vị trí gốc hiện tại + off (off tính theo hướng thế giới)
    void PlayTick(BakedMove bm, int ch, Quaternion R, Vector3 off, float from, float rate, int mode, float fade)
    {
        if (tkAnchor == null) tkAnchor = new GameObject(name + "_ClipAnchor").transform;
        tkOff = off;
        tkAnchor.SetPositionAndRotation(transform.position + off, R);
        if (!baked.Play(bm, ch, tkAnchor, fade)) return;
        baked.frame = from;
        tkBm = bm; tkF = from; tkSpd = bm.fps * rate; tkMode = mode;
    }

    void TickClip(float dt)
    {
        if (tkBm == null) return;
        if (baked == null || baked.Current != tkBm) { tkBm = null; return; }   // động tác khác đã thay chỗ
        bool ok = tkMode == CLIP_HIT ? State == WState.Attacking && (attackKind == 1 || attackKind == 2)
                : tkMode == CLIP_FLINCH ? (State == WState.Stunned && !whipped && !inCorner) || State == WState.Idle
                : State == WState.Down && !scripted && !rolling;
        tkF += dt * tkSpd;
        if (!ok || tkF >= tkBm.frames - 1) { baked.Stop(0.15f); tkBm = null; return; }
        baked.frame = tkF;
        tkAnchor.position = transform.position + tkOff;
    }

    static string PunchClip(int combo) => combo == 0 ? "BsPunchRight" : combo == 1 ? "BsPunchLeft" : "BsChop";
    const float PunchHitF = 5f, ChopHitF = 6f, StompHitF = 9f;

    void PlayPunch(BakedMove bm, float rate)
    {
        Quaternion R = transform.rotation;
        Vector3 p = bm.SamplePelvis(0, 0f) * baked.Scale;
        PlayTick(bm, 0, R, -(R * new Vector3(p.x, 0f, p.z)), 0f, rate, CLIP_HIT, 0.06f);
    }

    // Đ đứng trúng đấm từ phía trước: giật người đúng như clip của cú đánh đó
    void PlayFlinch(BakedMove bm, float from, Quaternion attackR, float rate)
    {
        if (baked == null || State != WState.Stunned || whipped || inCorner || scripted || onTable != null) return;
        if (baked.Current != null && baked.Current != tkBm) return;   // đang diễn fx khác
        Vector3 p = bm.SamplePelvis(1, from) * baked.Scale;
        PlayTick(bm, 1, attackR, -(attackR * new Vector3(p.x, 0f, p.z)), from, rate, CLIP_FLINCH, 0.05f);
    }

    // Đ nằm bị dẫm: co người (ngửa) / ưỡn lưng (sấp). Trong clip đầu Đ hướng -X
    void PlayStomped(BakedMove bm, float rate)
    {
        if (baked == null || State != WState.Down || scripted || rolling || onTable != null) return;
        if (baked.Current != null && baked.Current != tkBm) return;
        Vector3 h = Flat(LyingHeadDir());
        if (h.sqrMagnitude < 0.01f) return;
        Quaternion R = Quaternion.LookRotation(Vector3.Cross(-h.normalized, Vector3.up));
        Vector3 p = bm.SamplePelvis(1, StompHitF) * baked.Scale;
        Vector3 a = LyingPelvis() - R * new Vector3(p.x, 0f, p.z);
        a.y = FloorY;
        PlayTick(bm, 1, R, a - transform.position, StompHitF, rate, CLIP_LYING, 0.06f);
    }

    // ---------- Chạy ----------
    const float RunLoopA = 107f, RunLoopB = 125f, RunPerFrame = 0.08f;
    BakedMove runBm;
    Transform runAnchor;
    float runF;

    // Gọi ở CUỐI Update (sau khi đã di chuyển)
    void TickRun(float dt)
    {
        bool go = baked != null && anim != null && heldProp == null && !scripted
            && ((State == WState.Moving && running) || (outRun && State == WState.Attacking) || (State == WState.Stunned && whipped && Time.time >= whipFxUntil && knockVel.sqrMagnitude > 1f));
        var bm = go ? BakedMove.Load("BsRun") : null;
        if (bm == null)
        {
            if (runBm != null && baked != null && baked.Current == runBm) baked.Stop(0.15f);
            runBm = null;
            return;
        }
        Quaternion R = transform.rotation * Quaternion.Euler(0f, 180f, 0f);   // đoạn lặp trong Blender chạy về -Y
        if (baked.Current != bm)
        {
            if (baked.Current != null) return;   // đang diễn động tác khác
            if (runAnchor == null) runAnchor = new GameObject(name + "_RunAnchor").transform;
            runAnchor.SetPositionAndRotation(transform.position, R);
            if (!baked.Play(bm, 0, runAnchor, 0.12f)) return;
            runF = RunLoopA;
        }
        runBm = bm;
        float sc = baked.Scale;
        float v = whipped ? knockVel.magnitude : moveSpeed * 2.2f * CarryMult;
        runF += dt * Mathf.Min(v / (RunPerFrame * sc), bm.fps * Tune.RunAnimMaxRate);
        while (runF >= RunLoopB) runF -= RunLoopB - RunLoopA;
        Vector3 p = bm.SamplePelvis(0, runF) * sc;
        runAnchor.SetPositionAndRotation(transform.position - R * new Vector3(p.x, 0f, p.z), R);   // chạy tại chỗ quanh gốc, code lo di chuyển
        baked.frame = runF;
    }

    // ---------- 3 kiểu ném từ thế giữ trước mặt ----------
    const float RopeR = 4.28f, MatEdgeR = 4.875f;

    bool ThrowClipReady(string file) => !grappleRear && baked != null && opponent != null && opponent.baked != null && BakedMove.Load(file) != null;

    // Đang giữ Đ ở sàn ngoài, sát đài: đúp mũi tên về phía đài = ném Đ chui dưới dây cuối vào trong
    bool TryThrowIntoRing(Vector3 d)
    {
        var v = opponent;
        if (v == null || !onFloor || !v.onFloor || onRoof || !ThrowClipReady("BsThrowIntoRing") || Cage.SteelBlocks(v.transform.position)) return false;
        Vector3 p = Flat(v.transform.position);
        float along;
        Vector3 n = EdgeNormal(p, out along);
        if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > MatEdgeR + 1.8f || Mathf.Abs(along) > RingHalf || Vector3.Dot(d, -n) < 0.7f) return false;
        if (Mathf.Abs(transform.position.y) > 0.1f) return false;   // đang trên ramp / bậc thang cao hơn sàn
        Say("NÉM VÀO ĐÀI!");
        StartCoroutine(ThrowClipRoutine(MoveDef.ThrowIntoRing, Side(n, MatEdgeR + 1.45f, Mathf.Clamp(along, -3.2f, 3.2f)), Quaternion.LookRotation(-n), 0, null));
        return true;
    }

    bool TryThrowApronClip(Vector3 n, float along)
    {
        if (!ThrowClipReady("BsThrowToApron")) return false;
        Say("NÉM QUA DÂY RA APRON!");
        StartCoroutine(ThrowClipRoutine(MoveDef.ThrowToApron, Side(n, RopeR - 1.6f, Mathf.Clamp(along, -3.2f, 3.2f)), Quaternion.LookRotation(n), 1, null));
        return true;
    }

    bool TryThrowTableClip(Prop tb)
    {
        if (!ThrowClipReady("BsThrowTable")) return false;
        // đứng ở cạnh dài nào gần mình hơn thì ném từ cạnh đó
        Vector3 f = Flat(tb.transform.forward).normalized, c = Flat(tb.transform.position);
        if (Vector3.Dot(f, Flat(transform.position) - c) > 0f) f = -f;
        Say("NÉM LÊN BÀN!");
        Debug.Log("[Bàn] " + displayName + " ném " + opponent.displayName + " lên bàn");
        StartCoroutine(ThrowClipRoutine(MoveDef.ThrowOnTable, c - f * 1.7f, Quaternion.LookRotation(f), MyZone, tb));
        return true;
    }

    // Cả hai diễn chung một mốc (gốc của P). Trong lúc ghì gáy (14 khung đầu) mốc được kéo dần về đúng chỗ so với dây / mép đài / bàn.
    IEnumerator ThrowClipRoutine(MoveDef m, Vector3 anchor, Quaternion R, int zone, Prop tb)
    {
        var v = opponent;
        var bm = BakedMove.Load(m.baked);
        State = WState.Attacking;
        attackKind = 4;
        animSerial++;
        running = false;
        scripted = true;
        v.StopAllCoroutines();
        v.State = WState.Held; v.opponent = this;
        v.scripted = true;
        v.whipped = false;
        v.knockVel = Vector3.zero;
        v.escapeMeter = 0f;
        v.throwTilt = 0f;
        baked.Play(bm, 0, transform, 0.12f);
        v.baked.Play(bm, 1, transform, 0.12f);
        Vector3 a = transform.position;
        Quaternion r0 = transform.rotation;
        anchor.y = a.y;
        float last = bm.frames - 1, rate = bm.fps / Mathf.Lerp(1f, TimeMult, 0.5f);
        bool hit = false;
        Sfx.Whoosh();
        for (float f = 0f; f < last; f += Time.deltaTime * rate)
        {
            float k = Mathf.SmoothStep(0f, 1f, f / 14f);
            transform.SetPositionAndRotation(Vector3.Lerp(a, anchor, k), Quaternion.Slerp(r0, R, k));
            PlaceBakedVictim(v);
            SetBakedFrame(v, f);
            if (!hit && f >= m.bakedImpact)
            {
                hit = true;
                v.Damage(m.damage * DamageMult);
                v.hitPop = 1f;
                Sfx.Slam();
                CameraRig.Shake(m.shake);
                Crowd.Excite();
            }
            yield return null;
        }
        SetBakedFrame(v, last);
        scripted = false;
        bool onTb = tb != null && !tb.broken;
        if (onTb) v.onTable = tb;
        v.forcedZone = zone;
        tableDoneAtHit = true;               // ném lên bàn không làm mất máu bàn
        float bal = v.balance;
        FinishBaked(m, v);
        v.balance = bal; v.pendingPushOut = false;   // nằm lại trên apron, không tự lăn xuống sàn
        Debug.Log("[Ném] " + displayName + " " + m.name + " " + v.displayName);
    }

    // ---------- Leo lồng thép ----------
    // Mốc Blender: vách lồng ở y = 0, sàn z = 0, mặt apron .52, đỉnh 5.12
    IEnumerator CageClimbClip(BakedMove bm, Vector3 n, float along, float f0 = 0f)   // f0 (u58): nối từ thế bám vách
    {
        if (fxAnchor == null) fxAnchor = new GameObject(name + "_FxAnchor").transform;
        Quaternion R = Quaternion.LookRotation(n);
        Vector3 wall = Side(n, Cage.SteelE, along); wall.y = 0f;
        fxAnchor.SetPositionAndRotation(wall, R);
        float sc = baked.Scale, h0 = bm.h0, last = bm.frames - 1, rate = bm.fps * Tune.CageClimbAnimRate / TimeMult;
        Vector3 off0 = Flat(transform.position - (wall + R * (bm.SamplePelvis(0, 0f) * sc)));
        baked.Play(bm, 0, fxAnchor, f0 > 0f ? 0.2f : 0.15f);
        baked.correctionIn = true; baked.correctionStart = -1f; baked.correctionEnd = 0f;
        fxBm = bm;
        bool outside = false, landed = false;
        for (float f = f0; f < last; f += Time.deltaTime * rate)
        {
            fxTickT = Time.time;
            // người cao / thấp hơn mẫu: bù để tay chân vẫn đúng độ cao thật của lồng
            baked.correction = off0 * (1f - Mathf.Clamp01(f / 12f)) + Vector3.up * ((1f - sc) * Mathf.Max(0f, bm.SamplePelvis(0, f).y - h0));
            baked.frame = f;
            Vector3 pw = baked.BakedPelvisWorld();
            transform.position = new Vector3(pw.x, Mathf.Max(0f, pw.y - h0 * sc), pw.z);
            if (!outside && f >= 157f) { outside = true; onApron = false; onFloor = true; selfOutT = Time.time; Crowd.Excite(); }
            if (!landed && f >= 242f) { landed = true; Sfx.Slam(); CameraRig.Shake(0.15f); }
            yield return null;
        }
        fxBm = null;
        transform.position = PlaceInZone(baked.BakedPelvisWorld(), 2);
        transform.rotation = Quaternion.LookRotation(-n);
        baked.correction = Vector3.zero;
        baked.Stop(0.2f);
        onApron = false;
        onFloor = true;
        selfOutT = Time.time;
        scripted = false;
        State = WState.Idle;
        Say(displayName + " THOÁT KHỎI LỒNG!");
        Crowd.Excite();
    }

    // ---------- Counter: clip chuyển giao ----------
    class CtrLink { public string clip, file; public int frame; public float yaw, dx, dz; }
    static List<CtrLink> ctrLinks;
    static List<CtrLink> CtrLinks()
    {
        if (ctrLinks != null) return ctrLinks;
        ctrLinks = new List<CtrLink>();
        var ta = Resources.Load<TextAsset>("Moves/CtrMap");
        if (ta == null) { Debug.LogWarning("[Counter] Thiếu Resources/Moves/CtrMap.txt - dùng cách phản đòn cũ"); return ctrLinks; }
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var raw in ta.text.Split('\n'))
        {
            var c = raw.Trim().Split(' ');
            if (c.Length != 6 || raw.StartsWith("#")) continue;
            ctrLinks.Add(new CtrLink { clip = c[0], file = c[1], frame = int.Parse(c[2], ci), yaw = float.Parse(c[3], ci), dx = float.Parse(c[4], ci), dz = float.Parse(c[5], ci) });
        }
        return ctrLinks;
    }

    // "Back to belly" -> "BackToBelly" (tên họ trong tên file clip)
    static string FamKey(string fam)
    {
        if (string.IsNullOrEmpty(fam)) return "";
        var s = "";
        foreach (var w in fam.Split(' ')) if (w.Length > 0) s += char.ToUpperInvariant(w[0]) + w.Substring(1);
        return s;
    }

    // Chọn ngẫu nhiên: họ phản (trong số họ có clip) rồi 1 đòn của họ đó. false = không có clip cho đòn này (dùng cách cũ)
    static bool PickCounterClip(MoveDef hitBy, MoveDef[] pool, out CtrLink link, out MoveDef move)
    {
        link = null; move = null;
        if (hitBy == null || pool == null) return false;
        var fams = new Dictionary<string, List<(CtrLink, MoveDef)>>();
        string a = FamKey(hitBy.clipFam ?? hitBy.family);   // u57
        foreach (var m in pool)
        {
            string clip = "Ctr_" + a + "_" + FamKey(m.family);
            foreach (var l in CtrLinks())
                if (l.clip == clip && l.file == m.baked)
                {
                    if (!fams.TryGetValue(clip, out var list)) fams[clip] = list = new List<(CtrLink, MoveDef)>();
                    list.Add((l, m));
                    break;
                }
        }
        if (fams.Count == 0) return false;
        int k = Random.Range(0, fams.Count);
        foreach (var kv in fams)
            if (k-- == 0) { (link, move) = kv.Value[Random.Range(0, kv.Value.Count)]; break; }
        return link != null && BakedMove.Load(link.clip) != null && BakedMove.Load(move.baked) != null;
    }

    bool keepFacing;   // RunBakedMove: giữ nguyên gốc + hướng đã đặt (nối từ clip counter), không quay về phía Đ

    // Chạy trên người PHẢN (this). a = người đang ra đòn. Trong clip: a = Attacker, this = Victim; hết clip thì đổi vai.
    IEnumerator CounterClipRoutine(Wrestler a, CtrLink l, MoveDef m)
    {
        var bm = BakedMove.Load(l.clip);
        Quaternion R = a.transform.rotation;
        Vector3 p0 = bm.SamplePelvis(0, 0f) * a.baked.Scale;
        Vector3 cur = a.baked.Current != null ? a.baked.BakedPelvisWorld() : a.transform.position;
        Vector3 pos = cur - R * new Vector3(p0.x, 0f, p0.z);
        pos.y = a.FloorY;
        a.baked.walk = 0f;
        a.scripted = true;
        scripted = true;
        throwTilt = 0f; a.leanTilt = 0f;
        a.transform.position = pos;
        a.PlaceBakedVictim(this);
        a.baked.Play(bm, 0, a.transform, 0.15f);
        baked.Play(bm, 1, a.transform, 0.15f);
        Debug.Log("[Counter] " + displayName + " phản " + a.displayName + ": " + l.clip + " -> " + m.name + " (khung " + l.frame + ")");
        float last = bm.frames - 1, rate = bm.fps * Tune.CounterClipRate;
        for (float f = 0f; f < last; f += Time.deltaTime * rate)
        {
            if (a.State != WState.Attacking || State != WState.Held)   // bị người khác phá giữa chừng
            {
                if (a.baked.Current == bm) a.baked.Stop(0.2f);
                if (baked.Current == bm) baked.Stop(0.2f);
                scripted = false; a.scripted = false;
                a.attackKind = 0;
                if (a.State == WState.Attacking) a.State = WState.Idle;
                if (State == WState.Held) State = WState.Idle;
                yield break;
            }
            a.SetBakedFrame(this, f);
            yield return null;
        }
        a.SetBakedFrame(this, last);
        // đổi vai: gốc mới của người phản sao cho tư thế ở khung nối của đòn trùng tư thế cuối clip
        Vector3 np = pos + R * new Vector3(l.dx, 0f, l.dz) * baked.Scale;
        np.y = FloorY;
        transform.SetPositionAndRotation(np, R * Quaternion.Euler(0f, l.yaw, 0f));
        scripted = false; a.scripted = false;
        attackKind = 0; a.attackKind = 0;
        a.State = WState.Grappled;
        a.escapeMeter = 0f;
        a.knockVel = Vector3.zero; knockVel = Vector3.zero;
        State = WState.Grappling;
        grappleRear = false;
        Say(displayName + " phản đòn: " + m.name);
        keepFacing = true;
        yield return RunBakedMove(m, BakedMove.Load(m.baked), false, true, 1f, l.frame);
    }
}
