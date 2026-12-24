using System.Collections;
using UnityEngine;

// u34 (14/12): hiệu ứng di chuyển làm trong Blender (fx_*), đòn pin tức thì, đòn góc đài (Đ dựa góc), Springboard.
// Hằng số chỉnh: GameTuning.cs (mục u34).
public partial class Wrestler
{
    // ---------- Phát hoạt ảnh 1 người (fx) ----------
    BakedMove fxBm;              // fx đang phát (null = không)
    float fxTickT;               // lần cuối coroutine fx còn chạy (để biết bị cắt ngang)
    Transform fxAnchor;
    bool fxAborted;              // FxPlay dừng giữa chừng (stopAt trả về true)
    float fxFrame;               // u37: khung đang phát của FxPlay (người khác đọc để chạy theo, vd bàn bay)

    // Coroutine fx bị dừng (bị đánh, bị vật...) mà hoạt ảnh vẫn treo: tự tắt
    void TickFx()
    {
        if (fxBm == null || Time.time - fxTickT < 0.12f) return;
        if (baked != null && baked.Current == fxBm) baked.Stop(0.2f);
        fxBm = null;
    }

    // R: hướng +Y của Blender trong game. startFloorZ / endFloorZ: độ cao mặt sàn dưới chân ở khung đầu / cuối (đơn vị Blender).
    // useTarget: kéo dần điểm cuối về target (không thì để hoạt ảnh tự đi). f0..f1: đoạn khung phát. speed: tốc độ phát.
    // stopAt(khung): trả về true để dừng giữa chừng (fxAborted = true, hoạt ảnh giữ nguyên để người gọi phát tiếp đòn khác).
    // stopAtEnd: hết đoạn thì tắt hoạt ảnh (false: người gọi tự tắt).
    IEnumerator FxPlay(BakedMove bm, Quaternion R, float startFloorZ, float endFloorZ, bool useTarget, Vector3 target,
                       float f0, float f1, float speed, System.Func<float, bool> stopAt, bool stopAtEnd)
    {
        fxAborted = false;
        if (fxAnchor == null) fxAnchor = new GameObject(name + "_FxAnchor").transform;
        float sc = baked.Scale;
        f1 = Mathf.Min(f1, bm.frames - 1);
        f0 = Mathf.Clamp(f0, 0f, f1);
        Vector3 p0 = bm.SamplePelvis(0, f0), pe = bm.SamplePelvis(0, f1);
        Vector3 cur = transform.position;
        Vector3 anchor = cur - R * new Vector3(p0.x * sc, startFloorZ * sc, p0.z * sc);
        Vector3 endGround = anchor + R * new Vector3(pe.x * sc, endFloorZ * sc, pe.z * sc);
        if (!useTarget) target = endGround;
        fxAnchor.position = anchor;
        fxAnchor.rotation = R;
        baked.Play(bm, 0, fxAnchor, 0.12f);
        baked.frame = f0;
        baked.correction = target - endGround;
        baked.correctionIn = true;
        baked.correctionStart = f0;
        baked.correctionEnd = f1;
        fxBm = bm;
        float f = f0;
        while (f < f1)
        {
            fxTickT = Time.time;
            fxFrame = f;
            baked.frame = f;
            Vector3 pw = baked.BakedPelvisWorld();
            float u = (f - f0) / Mathf.Max(0.001f, f1 - f0);
            transform.position = new Vector3(pw.x, Mathf.Lerp(cur.y, target.y, u), pw.z);   // camera / va chạm đi theo hông
            if (stopAt != null && stopAt(f)) { fxAborted = true; yield break; }   // TickFx dọn nếu không ai phát tiếp
            yield return null;
            f += Time.deltaTime * bm.fps * speed;
        }
        baked.frame = f1;
        transform.position = target;
        fxBm = null;
        if (stopAtEnd && baked.Current == bm) { baked.correction = Vector3.zero; baked.Stop(0.15f); }
    }

    // ---------- Lăn khi đang nằm (FxRollSupine / FxRollProne) ----------
    // Trong Blender: nằm dọc trục Y (đầu về -Y), lăn 540 độ sang -X khoảng 1.3 m, kết thúc ở tư thế ngược lại (ngửa <-> úp)
    IEnumerator RollFxRoutine(BakedMove bm, Vector3 dir)
    {
        rolling = true;
        readyT = 0f;
        Vector3 head = Flat(LyingHeadDir());
        if (head.sqrMagnitude < 0.001f) head = Flat(-transform.forward);
        head.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, head).normalized;
        // lăn về phía "side": giữ hướng đầu; lăn ngược lại: hoạt ảnh quay 180 (đầu đổi phía)
        bool keep = Vector3.Dot(dir, side) >= 0f;
        Quaternion R = Quaternion.LookRotation(keep ? -head : head);
        float last = bm.frames - 1;
        rollUntil = Time.time + last / (bm.fps * Tune.RollAnimSpeed);
        int zone = onFloor ? 2 : onApron ? 1 : 0;
        Vector3 target = PlaceInZone(transform.position + dir.normalized * Tune.RollDist, zone);
        yield return FxPlay(bm, R, 0f, 0f, true, target, 0f, last, Tune.RollAnimSpeed, f => State != WState.Down, false);
        if (!fxAborted && State == WState.Down)
        {
            prone = !prone;   // lăn 540 độ: ngửa <-> úp
            // đầu cuối hoạt ảnh vẫn theo -Y Blender => hướng nhìn của gốc (đầu ở sau lưng) = +Y Blender
            transform.rotation = R;
            transform.position = target;
            AnchorHips(target, 0.3f);
            ClampToRing();
        }
        if (!fxAborted && baked.Current == bm) { baked.correction = Vector3.zero; baked.Stop(0.15f); }
        rolling = false;
        nextRollT = Time.time + Tune.RollCooldown;
    }

    // ---------- Big / Running strike sát dây: lộn qua dây 3 ra apron (FxStrikeOverRope) ----------
    // Gọi bởi người ra đòn lúc trúng, khi Đ hết Thăng bằng. Trả về true = Đ thoát khỏi hoạt ảnh đòn, tự phát hoạt ảnh bay ra.
    bool TryStrikeOverRopeFx(Wrestler v, Quaternion R)
    {
        if (v.onApron || v.onFloor || v.baked == null) return false;
        Vector3 p = Flat(v.transform.position);
        if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < RingHalf - Tune.RopeEdgeDist) return false;
        float along;
        Vector3 n = EdgeNormal(p, out along);
        if (Vector3.Dot(R * Vector3.forward, n) < Tune.ApronPushDot) return false;
        var nb = BakedMove.Load("FxOverRopeToApron");   // u46: lộn qua dây, ĐỨNG lại trên apron
        if (nb != null) { v.StartCoroutine(v.OverRopeToApronRoutine(nb, n, along)); Say("BAY QUA DÂY RA APRON!"); Crowd.Excite(); Debug.Log("[Fx] " + v.displayName + " lộn qua dây, đứng trên apron"); return true; }
        var bm = BakedMove.Load("FxStrikeOverRope");
        if (bm == null) return false;
        v.StartCoroutine(v.StrikeOverRopeRoutine(bm, n, along));
        Say("BAY QUA DÂY RA APRON!");
        Crowd.Excite();
        Debug.Log("[Fx] " + v.displayName + " lộn qua dây ra apron (hết Thăng bằng vì " + displayName + ")");
        return true;
    }

    // u46: lộn qua dây 3 rồi đứng trên apron (Blender: đứng trong đài y -2.15 nhìn +Y, kết thúc đứng apron y -3.2 nhìn vào đài)
    IEnumerator OverRopeToApronRoutine(BakedMove bm, Vector3 n, float along)
    {
        State = WState.Held;
        scripted = true;
        throwTilt = 0f;
        whipped = false;
        knockVel = Vector3.zero;
        Quaternion R = Quaternion.LookRotation(-n);
        Vector3 tgt = Side(n, ApronD, along);
        tgt.y = GroundY;
        yield return FxPlay(bm, R, 0f, 0f, true, tgt, 3f, bm.frames - 1, 1f, null, false);
        onApron = true;
        onFloor = false;
        edgeSafe = true;
        transform.position = tgt;
        transform.rotation = R;
        balance = Mathf.Max(balance, MaxBalance * Tune.OverRopeBalanceKeep);   // còn chút Thăng bằng, không rơi ngay
        scripted = false;
        State = WState.Stunned;
        stateTimer = 0.4f;
        if (baked.Current == bm) { baked.correction = Vector3.zero; baked.Stop(0.25f); }
    }

    IEnumerator StrikeOverRopeRoutine(BakedMove bm, Vector3 n, float along)
    {
        State = WState.Held;
        scripted = true;
        throwTilt = 0f;
        whipped = false;
        knockVel = Vector3.zero;
        Quaternion R = Quaternion.LookRotation(-n);   // Blender: đứng quay mặt vào đài (+Y), dây phía -Y
        Vector3 tgt = Side(n, ApronD, along);
        tgt.y = GroundY;
        // bắt đầu ở khung 5 (vừa trúng đòn, khung 6 trong Blender)
        yield return FxPlay(bm, R, 0f, 0f, true, tgt, 5f, bm.frames - 1, 1f, null, false);
        onApron = true;
        onFloor = false;
        // nằm sấp, đầu theo -X Blender: gốc quay mặt về phía ngược đầu
        transform.position = tgt;
        transform.rotation = Quaternion.LookRotation(R * Vector3.right);
        prone = true;
        lie = 1f;
        landedFromThrow = true;
        scripted = false;
        AnchorHips(tgt);
        GoDown(1.6f);
        if (balance <= 0.01f) pendingPushOut = true;   // vẫn hết Thăng bằng: lăn tiếp xuống sàn (giống u33)
        if (baked.Current == bm) { baked.correction = Vector3.zero; baked.Stop(0.3f); }
    }

    // ---------- Irish Whip: bật dây (FxRopeBounce) ----------
    float whipFxUntil;

    bool TryWhipBounceFx(Vector3 kv)
    {
        if (baked == null || onApron || onFloor) return false;
        Vector3 p = Flat(transform.position);
        float lim = RingHalf - Tune.WhipFxTrigger;
        Vector3 n = Vector3.zero;
        // u39: cả khi chạy chéo - chọn dây đang lao tới (phía nào gần dây hơn)
        float sp = kv.magnitude;
        bool hx = Mathf.Abs(p.x) > lim && Mathf.Sign(p.x) == Mathf.Sign(kv.x) && Mathf.Abs(kv.x) > sp * 0.25f;
        bool hz = Mathf.Abs(p.z) > lim && Mathf.Sign(p.z) == Mathf.Sign(kv.z) && Mathf.Abs(kv.z) > sp * 0.25f;
        if (hx && (!hz || Mathf.Abs(p.x) >= Mathf.Abs(p.z))) n = new Vector3(Mathf.Sign(p.x), 0f, 0f);
        else if (hz) n = new Vector3(0f, 0f, Mathf.Sign(p.z));
        if (n == Vector3.zero) return false;
        var bm = BakedMove.Load("FxRopeBounce");
        if (bm == null) return false;
        StartCoroutine(WhipBounceRoutine(bm, n, kv));
        return true;
    }

    IEnumerator WhipBounceRoutine(BakedMove bm, Vector3 n, Vector3 kv)
    {
        whipFxUntil = Time.time + 5f;
        knockVel = Vector3.zero;
        Quaternion R = Quaternion.LookRotation(-n);   // Blender: chạy về -Y (dây), bật lại chạy về +Y
        bool rope = false;
        // khung 12..36 (khung 13 trong Blender: còn 1 bước tới dây)
        yield return FxPlay(bm, R, 0f, 0f, false, Vector3.zero, 12f, 36f, Tune.WhipFxSpeed, f =>
        {
            if (!rope && f >= 16f) { rope = true; Sfx.Rope(); CameraRig.Shake(0.08f); }
            return !whipped || State != WState.Stunned;
        }, true);
        whipFxUntil = 0f;
        if (fxAborted) yield break;
        Vector3 back = -n;   // u39: luôn bật lại vuông góc với dây
        knockVel = back * Tune.WhipSpeed;
        transform.rotation = Quaternion.LookRotation(knockVel);
        whipBounces++;
        whipT = 0f;
    }

    // ---------- Springboard: trên apron quay mặt vào đài + A ----------
    [System.NonSerialized] public bool airborneFromApron;   // AimedRoutine: tính là nhảy từ trên cao

    bool TrySpringboard()
    {
        var v = opponent;
        if (v == null || !onApron || onFloor || v.onFloor || v.onApron || baked == null) return false;
        Vector3 p = Flat(transform.position);
        float along;
        Vector3 n = EdgeNormal(p, out along);
        if (Vector3.Dot(Flat(transform.forward).normalized, -n) < 0.3f) return false;   // phải quay mặt vào đài
        var bm = BakedMove.Load("FxSpringboard");
        if (bm == null) return false;
        StartCoroutine(SpringboardRoutine(bm, n));
        return true;
    }

    IEnumerator SpringboardRoutine(BakedMove bm, Vector3 n)
    {
        State = WState.Climbing;
        animSerial++;
        scripted = true;
        running = false;
        Say("SPRINGBOARD!");
        Quaternion R = Quaternion.LookRotation(-n);
        bool checkedLaunch = false, grabDive = divePressS;   // u58: vào đòn bằng S = đòn Diving vật
        MoveDef jm = null;
        bool jDown = false;
        yield return FxPlay(bm, R, 0f, 0f, false, Vector3.zero, 0f, bm.frames - 1, 1f, f =>
        {
            if (checkedLaunch || f < Tune.SpringboardLaunchFrame) return false;
            checkedLaunch = true;
            var v = opponent;
            if (v == null || v.onFloor || v.onApron || MatchOver) return false;
            float d = Flat(v.transform.position - transform.position).magnitude;
            if (d > Tune.SpringboardRange) { Debug.Log("[Springboard] " + displayName + ": đối thủ xa " + d.ToString("0.0") + " m, chỉ đáp xuống"); return false; }
            if (v.State == WState.Down) { jm = topDownMove ?? MoveDef.DvFrogSplash; jDown = true; return true; }
            if (v.CanBeHit && v.State != WState.OnTop) { jm = (grabDive ? topGrabMove : topStandMove) ?? MoveDef.MissileDropkick; return true; }
            return false;
        }, true);
        onApron = false;
        onFloor = false;
        if (fxAborted && jm != null)
        {
            Debug.Log("[Springboard] " + displayName + " -> " + jm.name + (jDown ? " (đối thủ nằm)" : " (đối thủ đứng)"));
            airborneFromApron = true;
            StartCoroutine(AimedRoutine(jm, jDown));
            yield break;
        }
        // đáp xuống trong đài
        transform.position = PlaceInZone(transform.position, 0);
        transform.rotation = R;
        scripted = false;
        State = WState.Idle;
    }

    // ---------- Đòn pin tức thì: giữ tư thế ghim trong lúc đếm ----------
    IEnumerator InstantPinHold(MoveDef m, Wrestler v)
    {
        if (v.roofFalling) { tableDoneAtHit = false; FinishBakedSolo(m); yield break; }   // u58
        SetBakedFrame(v, m.pinFrame);
        attackKind = 0;
        State = WState.Pinning;
        v.State = WState.Pinned; v.opponent = this;
        v.pinMeter = (v.HPPercent * 60f + v.Stam10 * 2f) * (v.finisherStunT > 0f ? 0.4f : 1f) * Tune.InstantPinMeterMult;
        Debug.Log("[Pin] " + displayName + " " + m.name + ": đè ngay sau đòn (điểm giãy đầu " + Mathf.RoundToInt(v.pinMeter) + ")");
        MatchManager.Instance.StartPinCount(this, v);
        float pinT = 0f;
        while (State == WState.Pinning && v.State == WState.Pinned)
        {
            pinT += Time.deltaTime * 30f;
            SetBakedFrame(v, m.pinFrame + (m.pinLoop > 0f ? pinT % m.pinLoop : 0f));   // u57: thế ghim có nhịp thở
            v.baked.frame += Mathf.Abs(v.KickShake) * (m.pinFrame + 3f < m.bakedEnd ? 0.6f : 0f);   // u58
            yield return null;
        }
        if (MatchOver) yield break;   // hết trận: SetVictory / SetDefeated đã dừng hoạt ảnh
        if (m.pinOut && State == WState.Stunned && v.State == WState.Down)   // u57: clip có sẵn đoạn buông ra: diễn nốt, P tự đứng dậy
        {
            knockVel = Vector3.zero;
            State = WState.Attacking; attackKind = 4;
            v.State = WState.Held; v.scripted = true;
            yield return PinRelease(m, v, m.pinFrame + m.pinLoop);
            yield break;
        }
        // Đ thoát đè: cả hai nằm lại đúng chỗ hoạt ảnh rồi đứng dậy như thường
        int zone = onFloor ? 2 : onApron ? 1 : 0;
        Vector3 vr = PlaceInZone(v.baked.BakedPelvisWorld(), zone);
        Vector3 hd = v.baked.HeadDirFlat();
        v.transform.position = vr;
        if (hd.sqrMagnitude > 0.01f) v.transform.rotation = Quaternion.LookRotation(-hd);
        v.scripted = false;
        v.throwTilt = 0f;
        v.prone = false;
        v.lie = 1f;
        v.landedFromThrow = true;
        v.AnchorHips(vr);
        if (v.State != WState.Down) v.GoDown(0.4f);
        v.baked.Stop(0.3f);
        Vector3 ar = PlaceInZone(baked.BakedPelvisWorld(), zone);
        knockVel = Vector3.zero;
        AnchorHips(ar);
        lie = 1f;
        landedFromThrow = true;
        State = WState.Down;
        stateTimer = 0.5f;
        baked.Stop(0.3f);
    }

    // ---------- Đòn góc đài: Đ đang dựa góc ----------
    [System.NonSerialized] public MoveDef cornerStandMove, cornerRunMove;
    bool cornerMoveLock;          // (người bị đánh) đang chịu đòn góc đài: tạm dừng vòng lặp dựa góc
    Wrestler cornerMoveBy;

    // người ra đòn bị cắt ngang thì nhả khoá, phát lại tư thế dựa góc
    bool CornerMoveLocked()
    {
        if (!cornerMoveLock) return false;
        if (cornerMoveBy != null && cornerMoveBy.State == WState.Attacking) return true;
        cornerMoveLock = false;
        cornerMoveBy = null;
        if (cornerBm != null && baked != null) baked.Play(cornerBm, 1, transform, 0.2f);
        return false;
    }

    public bool TryCornerAttack(bool runningStrike)
    {
        var v = opponent;
        if (MatchOver || !IsFree || v == null || !v.inCorner || v.cornerMoveLock || !SameLevel || baked == null || v.baked == null) return false;
        float d = FlatDistance();
        if (d > (runningStrike ? Tune.CornerRunRange : Tune.CornerStandRange)) return false;
        var m = runningStrike ? (cornerRunMove ?? MoveDef.CnStingerSplash) : (cornerStandMove ?? MoveDef.CnMountedPunches);
        var bm = BakedMove.Load(m.baked);
        if (bm == null) return false;
        StartCoroutine(CornerAttackRoutine(m, bm));
        return true;
    }

    IEnumerator CornerAttackRoutine(MoveDef m, BakedMove bm)
    {
        var v = opponent;
        State = WState.Attacking;
        attackKind = 8;
        animSerial++;
        running = false;
        scripted = true;   // không bị đẩy tách người / kẹp vào đài trong lúc ra đòn
        v.cornerMoveLock = true;
        v.cornerMoveBy = this;
        // Blender: cột góc ở +Y, Đ tựa lưng vào đệm. Trong game: +Y = hướng từ tâm đài ra góc
        Vector3 cdir = Flat(v.transform.position);
        cdir = cdir.sqrMagnitude > 0.01f ? cdir.normalized : Flat(v.transform.forward).normalized;
        Quaternion R = Quaternion.LookRotation(cdir);
        float sc = v.baked.Scale;
        Vector3 vp0 = bm.SamplePelvis(1, 0f) * sc, ap0 = bm.SamplePelvis(0, 0f) * sc;
        Vector3 vNow = Flat(v.baked.Current != null ? v.baked.BakedPelvisWorld() : v.transform.position);
        Vector3 anchor = vNow - R * new Vector3(vp0.x, 0f, vp0.z);
        anchor.y = FloorY;
        Vector3 start = anchor + R * new Vector3(ap0.x, 0f, ap0.z);
        start.y = FloorY;
        // u58: đòn chạy mà P đang đứng gần hơn chỗ xuất phát: vào giữa đoạn chạy, không lùi ra
        float f0 = 0f, dNow = (vNow - Flat(transform.position)).magnitude;
        if (m.runMax > 0f && dNow < vp0.z - ap0.z)
        {
            float bestE = 1e9f;
            for (int k = 0; k <= (int)m.runMax; k++)
            {
                Vector3 pk = bm.SamplePelvis(0, k) * sc;
                float e = Mathf.Abs(vp0.z - pk.z - dNow);
                if (e < bestE) { bestE = e; f0 = k; start = anchor + R * new Vector3(pk.x, 0f, pk.z); }
            }
            start.y = FloorY;
        }
        // u58: thanh đỏ counter mở từ lúc lao tới, đóng ở khung cc.at; quá ngắn thì phát chậm đoạn đầu cho đủ Tune.CornerCounterMin
        var cc = CornerCtr.Of(m);
        float ccRate = 1f;
        cornerCtrReq = false;
        if (cc != null)
        {
            float run = Mathf.Max(0f, Flat(start - transform.position).magnitude - 0.15f) / Tune.CornerRunSpeed, clip = (cc.at - f0) / bm.fps;
            if (run + clip < Tune.CornerCounterMin) ccRate = clip / Mathf.Max(0.05f, Tune.CornerCounterMin - run);
            v.OpenCounter(this, CK_CORNER, m, Mathf.Max(Tune.CornerCounterMin, run + clip));
        }
        // chạy / bước tới chỗ bắt đầu đòn
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            Vector3 to = Flat(start - transform.position);
            if (to.magnitude < 0.15f) break;
            if (!v.inCorner) break;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to.normalized), 720f * Time.deltaTime);
            transform.position += to.normalized * Mathf.Min(to.magnitude, Tune.CornerRunSpeed * Time.deltaTime);
            yield return null;
        }
        if (!v.inCorner)
        {
            v.CloseCounter(this);
            v.cornerMoveLock = false;
            scripted = false;
            attackKind = 0;
            State = WState.Idle;
            yield break;
        }
        Debug.Log("[Góc đài] " + displayName + " -> " + m.name + " vào " + v.displayName);
        attackKind = 4;
        Vector3 from = Flat(transform.position);
        transform.position = anchor;
        transform.rotation = R;
        baked.Play(bm, 0, transform, 0.1f);
        v.baked.Play(bm, 1, transform, 0.2f);
        baked.frame = f0;
        Vector3 offs = from - Flat(baked.BakedPelvisWorld());       // chỗ đứng thật còn lệch: nhập dần trong 6 khung
        baked.correction = offs.magnitude < 0.8f ? offs : Vector3.zero;
        baked.correctionHold = f0; baked.correctionEnd = f0 + 6f;
        Sfx.Whoosh();
        float[] hits = m.hitFrames != null && m.hitFrames.Length > 0 ? m.hitFrames : new[] { m.bakedImpact };
        int hi = 0;
        float per = m.damage / hits.Length;
        float fps = bm.fps, frame = f0;
        while (frame < m.bakedEnd)
        {
            frame += Time.deltaTime * fps * (cc != null ? ccRate : 1f);
            if (cc != null && frame >= cc.at)
            {
                v.CloseCounter(this);
                if (cornerCtrReq) { SetBakedFrame(v, cc.at); v.StartCoroutine(v.CornerCounterRoutine(this, m, cc)); yield break; }
                cc = null;
            }
            SetBakedFrame(v, frame);
            while (hi < hits.Length && frame >= hits[hi])
            {
                hi++;
                bool lastHit = hi == hits.Length;
                v.Damage(per * DamageMult);
                v.hitPop = 1f;
                Sfx.Hit();
                CameraRig.Shake(lastHit ? m.shake : 0.12f);
                if (lastHit) { Sfx.Slam(); Crowd.Excite(); Say(m.name.ToUpper() + "!"); }
            }
            yield return null;
        }
        // kết thúc: Đ gục dưới chân góc -> nằm tại chỗ
        v.cornerMoveLock = false;
        v.cornerMoveBy = null;
        v.inCorner = false;
        v.cornerBm = null;
        scripted = false;
        FinishBaked(m, v);
    }
}
