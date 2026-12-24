using System.Collections;
using UnityEngine;

// Đòn sau lưng, big attack, phản đòn khi đối thủ chạy tới, khoá nằm sàn, kéo dậy.
public partial class Wrestler
{
    [System.NonSerialized] public int[] rearIdx, groundIdx;
    [System.NonSerialized] public MoveDef bigMove, runningMove, counterMoveDef;
    [System.NonSerialized] public bool grappleRear;
    bool bigAttacking, bigCounterReq;
    float bigFrame, bigImpactFrame;
    bool submitting, subRelease;
    int whipBounces;
    float whipT;

    MoveDef RearMove(int dir, int btn) => MoveDef.Pick(MoveDef.AllRear, rearIdx ?? MoveDef.DefaultRear(), dir * 3 + btn);

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // ---------- Phản đòn khi đối thủ chạy tới ----------
    bool RunnerIncoming()
    {
        var r = opponent;
        if (r == null) return false;
        Vector3 d = Flat(transform.position - r.transform.position);
        float dist = d.magnitude;
        if (dist > 2.6f || dist < 0.2f) return false;
        Vector3 vel = r.whipped ? Flat(r.knockVel)
                    : (r.running && r.State == WState.Moving ? r.transform.forward * r.moveSpeed * 1.7f : Vector3.zero);
        if (vel.magnitude < 2f) return false;
        return Vector3.Angle(vel, d) < 45f;
    }

    bool TryCatchCounter()
    {
        if (!IsFree || !RunnerIncoming()) return false;
        StartCoroutine(CounterRoutine());
        return true;
    }

    IEnumerator CounterRoutine()
    {
        var v = opponent;
        v.StopAllCoroutines();
        v.whipped = false; v.running = false; v.bigAttacking = false;
        v.knockVel = Vector3.zero;
        if (v.baked != null) v.baked.Stop(0.1f);
        Vector3 d = Flat(v.transform.position - transform.position);
        if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
        Say("PHẢN ĐÒN!");
        Crowd.Excite();
        var m = counterMoveDef ?? MoveDef.Spinebuster;
        var bm = BakedMove.Load(m.baked);
        if (bm == null || baked == null || v.baked == null) { v.TakeHit(10f, transform.forward, true); yield break; }
        yield return RunBakedMove(m, bm, true);
    }

    // ---------- Chạy + Grab = Hurricanrana (đòn đà): nhanh x1.5, vào đòn luôn không qua thế giữ ----------
    public const float MomentumSpeed = 1.5f;
    // u37: chạy + S = đòn trong ô "Running grapple" (MoveDef.AllRunGrab, 9 đòn Blender có sẵn đoạn chạy f1-f11)
    [System.NonSerialized] public MoveDef runGrabMove, runGrabRearMove;   // u58: ô phải = Đ quay lưng
    bool TryRunGrab()
    {
        if (!running || !IsFree || opponent == null) return false;
        var v = opponent;
        if (!v.CanBeGrappled || v.onFloor != onFloor || v.onTable != null || v.inCorner) return false;
        Vector3 d = Flat(v.transform.position - transform.position);
        if (d.magnitude > Tune.RunGrabRange || Vector3.Angle(transform.forward, d) > Tune.RunGrabAngle) return false;
        StartCoroutine(RunGrabRoutine());
        return true;
    }

    // AI: coi như đang chạy rồi bấm S
    public bool AiRunGrab()
    {
        bool was = running;
        running = true;
        if (TryRunGrab()) return true;
        running = was;
        return false;
    }

    IEnumerator RunGrabRoutine()
    {
        running = false;
        var v = opponent;
        Vector3 dv = Flat(v.transform.position - transform.position);
        bool rear = Vector3.Dot(Flat(v.transform.forward), dv) > 0.3f * dv.magnitude && runGrabRearMove != null && BakedMove.Load(runGrabRearMove.baked) != null;   // u58: Đ quay lưng (cùng cách tính với Big strike)
        var m = rear ? runGrabRearMove : runGrabMove ?? MoveDef.RgHurricanrana;
        var bm = BakedMove.Load(m.baked);
        if (bm == null || baked == null || v.baked == null)
        {
            // chưa có file hoạt ảnh: dùng Hurricanrana đứng như cũ
            m = MoveDef.Hurricanrana; bm = BakedMove.Load(m.baked);
            if (bm == null || baked == null || v.baked == null) { BeginGrapple(); yield break; }
            Debug.Log("[Momentum] " + displayName + " chạy + Grab -> " + m.name + " x" + MomentumSpeed + " (thiếu file " + (runGrabMove != null ? runGrabMove.baked : "?") + ")");
            yield return RunBakedMove(m, bm, true, true, MomentumSpeed);
            yield break;
        }
        // Trong clip: P chạy từ y -1.4 tới Đ (y .62, hơi cúi). Chọn khung bắt đầu để khoảng cách trong clip khớp khoảng cách thật,
        // rồi đặt gốc đòn sao cho Đ đứng đúng chỗ hiện tại.
        Vector3 d = Flat(v.transform.position - transform.position);
        float dist = d.magnitude;
        Quaternion R = Quaternion.LookRotation(d / Mathf.Max(dist, 0.001f));
        float sc = v.baked.Scale;
        Vector3 vp0 = bm.SamplePelvis(1, 0f) * sc;
        int f0 = 0; float best = 1e9f;
        for (int f = 0; f <= (rear ? (int)m.runMax : Tune.RunGrabMaxStartFrame); f++)
        {
            float gap = vp0.z - bm.SamplePelvis(0, f).z * sc;
            float e = Mathf.Abs(gap - dist);
            if (e < best) { best = e; f0 = f; }
        }
        Vector3 anchor = v.transform.position - R * new Vector3(vp0.x, 0f, vp0.z);
        anchor.y = FloorY;
        transform.position = anchor;
        transform.rotation = R;
        Debug.Log("[Running grapple] " + displayName + (rear ? " (từ sau lưng)" : "") + " -> " + m.name + " vào " + v.displayName + " (cách " + dist.ToString("0.00") + " m, bắt đầu khung " + f0 + ")");
        yield return RunBakedMove(m, bm, true, true, 1f, f0);
    }

    // ---------- Big attack: chạy + A, hoặc S + A ----------
    // runningStrike = true: chạy + A (ô Running strike) · false: S + A (ô Big strike)
    public bool TryBigAttack(bool runningStrike)
    {
        if (MatchOver || !IsFree) return false;
        if (heldProp != null) { if (!TryChairSwing()) HintProp("Đang khiêng " + heldProp.DisplayName + " · X+Z: đặt xuống"); return true; }   // u36: S+A / chạy+A khi cầm ghế = vung ghế
        if (opponent == null) return false;
        if (opponent.onTable != null) return false;   // u36: người đứng / nằm trên bàn
        if (opponent.inCorner) return TryCornerAttack(runningStrike);   // u34: đối thủ dựa góc = đòn góc đài
        var v = opponent;
        if (!(v.CanBeHit || v.whipped) || v.cageHang || CellSeparates(v)) return false;
        Vector3 d = Flat(v.transform.position - transform.position);
        float dist = d.magnitude;
        // u49: đứng ở sàn sát mép đài đánh người trên apron (từ ngoài vào) cũng được
        bool upToApron = onFloor && v.onApron && Mathf.Max(Mathf.Abs(transform.position.x), Mathf.Abs(transform.position.z)) < FloorMin + 0.8f;
        if (dist > 3.4f || dist < 0.3f || (v.onFloor != onFloor && !upToApron)) return false;
        if (Vector3.Angle(transform.forward, d) > 75f && running) return false;
        var m = runningStrike ? (runningMove ?? MoveDef.Spear) : (bigMove ?? MoveDef.BigBoot);
        StartCoroutine(BigAttackRoutine(m));
        return true;
    }

    IEnumerator BigAttackRoutine(MoveDef m)
    {
        var v = opponent;
        var bm = BakedMove.Load(m.baked);
        if (bm == null || baked == null || v.baked == null) { yield return Strike(true); yield break; }
        if (v.OnPost) { yield return BigVsPost(m, bm, v); yield break; }   // u58

        State = WState.Attacking;
        attackKind = 4;
        animSerial++;
        running = false;
        bigAttacking = true;
        bigCounterReq = false;
        bigImpactFrame = m.bakedImpact;
        v.StopAllCoroutines();
        v.whipped = false;
        v.knockVel = Vector3.zero;
        v.State = WState.Held; v.opponent = this;
        v.scripted = true;
        v.escapeMeter = 0f;
        v.throwTilt = 0f;
        leanTilt = 0f;

        Vector3 d = Flat(v.transform.position - transform.position);
        float dist = d.magnitude;
        Quaternion R = Quaternion.LookRotation(d / Mathf.Max(dist, 0.001f));
        bool fromBehind = Vector3.Dot(Flat(v.transform.forward), d) > 0.3f * dist;   // u46: Đ đang quay lưng về phía mình
        baked.Play(bm, 0, transform, 0.12f);
        v.baked.Play(bm, 1, transform, 0.15f);
        float sc = v.baked.Scale;
        Vector3 vp0 = bm.SamplePelvis(1, 0f) * sc;
        // khung bắt đầu: khoảng cách chạy trong đòn khớp với khoảng cách thật
        int f0 = 0; float best = 1e9f;
        for (int f = 0; f < (int)m.bakedImpact - 1; f++)
        {
            float gap = vp0.z - bm.SamplePelvis(0, f).z * sc;
            float e = Mathf.Abs(gap - dist);
            if (e < best) { best = e; f0 = f; }
        }
        Vector3 anchor = v.transform.position - R * new Vector3(vp0.x, 0f, vp0.z);
        anchor.y = FloorY;
        transform.position = anchor;
        transform.rotation = R;
        v.transform.position = anchor;
        v.transform.rotation = R * Quaternion.Euler(0f, 180f, 0f);
        if (onFloor && v.onApron)   // u49: Đ trên apron cao hơn sàn: nâng hình Đ lên đúng mặt apron
        {
            v.transform.position = anchor + Vector3.up * GroundY;
            v.baked.correction = Vector3.up * GroundY;
            v.baked.correctionIn = true; v.baked.correctionStart = -1f; v.baked.correctionEnd = 0f;
        }

        float fps = bm.fps, frame = f0;
        bool hit = false, staggered = false, roofDone = !v.onRoof;
        // COUNTER: một lượt chấm chạy từ lúc lao tới đến lúc trúng
        v.OpenCounter(this, CK_RUN, m, Mathf.Max(0.12f, (m.bakedImpact - f0) / fps));
        while (frame < m.bakedEnd)
        {
            bigFrame = frame;
            if (bigCounterReq && !hit)
            {
                // bị bắt bài: đối thủ phản đòn
                bigAttacking = false;
                Vector3 me = Flat(baked.BakedPelvisWorld()); me.y = FloorY;
                Vector3 vv = Flat(v.baked.BakedPelvisWorld()); vv.y = FloorY;
                baked.Stop(0.1f);
                v.baked.Stop(0.1f);
                transform.position = me;
                v.transform.position = vv;
                v.scripted = false;
                v.State = WState.Idle;
                State = WState.Idle;
                attackKind = 0;
                v.CloseCounter(this);
                if (bigCounterType == CounterType.Reversal) v.StartCoroutine(v.CounterRoutine());
                else v.StrikeCounter(this, bigCounterType);
                yield break;
            }
            frame += Time.deltaTime * fps;
            if (staggered) baked.frame = frame; else SetBakedFrame(v, frame);
            if (hit && !staggered && !roofDone && v.baked.BakedPelvisWorld().y < RoofY + 0.4f) { roofDone = true; RoofImpact(v, v.baked.BakedPelvisWorld()); if (v.roofFalling) staggered = true; }   // u58: ngã xuống mái lồng
            if (!hit && frame >= m.bakedImpact)
            {
                hit = true;
                v.CloseCounter(this);
                float dmg = m.damage * DamageMult * SpecMult;   // u57: Special x2
                v.Damage(dmg);
                v.hitPop = 1f;
                Sfx.Hit();
                Sfx.Slam();
                CameraRig.Shake(m.shake);
                Say(m.name.ToUpper() + "!");
                // u33: chỉ ngã khi hết Thăng bằng
                v.balance = Mathf.Max(0f, v.balance - dmg * BalanceLossPerDmg * Tune.BigStrikeBalanceMult);
                v.lastBalanceHitT = Time.time;
                if (finishing) { v.balance = 0f; FinLand(v); }   // u57: Special luôn hạ gục
                if (v.balance > 0.01f && !v.koHold && v.HP > 0f)
                {
                    // còn Thăng bằng: đối thủ dừng hoạt ảnh ngã, bị đẩy lùi, choáng, vẫn đứng
                    staggered = true;
                    int vz = v.onFloor ? 2 : v.onApron ? 1 : 0;
                    Vector3 vv = v.baked.BakedPelvisWorld();
                    Vector3 vpos = PlaceInZone(vv, vz);
                    vpos.y = v.transform.position.y;
                    v.transform.position = vpos;
                    v.scripted = false;
                    if (!v.TryStaggerFx(fromBehind, R))   // u46: hoạt ảnh loạng choạng (trước / sau lưng)
                    {
                        v.baked.Stop(0.12f);
                        v.transform.rotation = Quaternion.LookRotation(-(R * Vector3.forward));
                        v.State = WState.Stunned;
                        v.stateTimer = Tune.BigStrikeStagger;
                        v.knockVel = R * Vector3.forward * Tune.BigStrikeKnockback;
                    }
                    Debug.Log("[Big strike] " + displayName + " " + m.name + " -> " + v.displayName + " còn Thăng bằng " + Mathf.RoundToInt(v.balance) + ", không ngã");
                }
                else
                {
                    Crowd.Excite();
                    if (v.onApron) { if (!v.TryApronIntoRingFx(R) && !v.TryApronFallFx(true)) v.pendingPushOut = true; }   // u49: đánh từ ngoài vào: bay vào đài   // u46: trên apron: lộn ngược xuống sàn (FxApronBackflip); thiếu file thì lăn như cũ
                    else if (TryRoofStrikeFall(v, R)) staggered = true;   // u56: rơi khỏi mái Hell in a Cell
                    else if (TryStrikeOverRopeFx(v, R)) staggered = true;   // u34: hoạt ảnh lộn qua dây 3 ra apron (Đ thoát khỏi hoạt ảnh đòn)
                    else PrepareStrikeOut(m, v, bm, R);        // sát dây, đòn hướng ra ngoài: bay ra apron
                }
            }
            yield return null;
        }
        bigAttacking = false;
        if (staggered) FinishBakedSolo(m);
        else FinishBaked(m, v);
    }

    // u33: kết thúc hoạt ảnh chỉ cho người ra đòn (đối thủ đã thoát khỏi hoạt ảnh vì còn Thăng bằng)
    void FinishBakedSolo(MoveDef m)
    {
        baked.walk = 0f;
        Vector3 ap = baked.BakedPelvisWorld();
        int z = onFloor ? 2 : onApron ? 1 : 0;
        attackKind = 0;
        if (FallsAfter(m))
        {
            AnchorHips(PlaceInZone(ap, z));
            lie = 1f;
            landedFromThrow = true;
            State = WState.Down;
            stateTimer = 0.45f;
        }
        else if (State == WState.Attacking)
        {
            transform.position = PlaceInZone(ap, z);
            State = WState.Idle;
        }
        baked.Stop(0.3f);
    }

    // ---------- Khoá nằm sàn: S khi đứng gần đối thủ đang nằm ----------
    bool TryGroundMove()
    {
        var v = opponent;
        if (v == null || v.State != WState.Down || FlatDistance() > 1.9f || baked == null || v.baked == null) return false;
        Vector3 head = Flat(-v.transform.forward);
        Vector3 rel = Flat(transform.position - v.transform.position);
        int side = Vector3.Dot(rel, head) >= 0f ? 0 : 1;          // 0 = phía đầu, 1 = phía chân
        int dir = DirIndex();
        int slot = dir <= 1 ? 0 : dir == 2 ? 2 : 1;
        var m = MoveDef.Pick(MoveDef.AllGround, groundIdx ?? MoveDef.DefaultGround(), side * 3 + slot);
        var bm = BakedMove.Load(m.baked);
        if (bm == null) return false;
        StartCoroutine(SubmissionRoutine(m, bm));
        return true;
    }

    IEnumerator SubmissionRoutine(MoveDef m, BakedMove bm)
    {
        var v = opponent;
        State = WState.Attacking;
        attackKind = 4;
        animSerial++;
        submitting = m.submission;   // u58: đòn quật (Curb Stomp...) dùng chung cách vào thế
        subRelease = false;
        v.StopAllCoroutines();
        v.State = WState.Held; v.opponent = this;
        v.scripted = true;
        v.escapeMeter = 0f;
        v.throwTilt = 0f;
        leanTilt = 0f;

        Vector3 head = Flat(-v.transform.forward);
        if (head.sqrMagnitude < 0.01f) head = Vector3.forward;
        Quaternion R = Quaternion.LookRotation(head.normalized);
        baked.Play(bm, 0, transform, 0.25f);
        v.baked.Play(bm, 1, transform, 0.25f);
        Vector3 vp0 = bm.SamplePelvis(1, 0f) * v.baked.Scale;
        Vector3 anchor = v.transform.position - R * new Vector3(vp0.x, 0f, vp0.z);
        anchor.y = FloorY;
        transform.position = anchor;
        transform.rotation = R;
        v.transform.position = anchor;
        v.transform.rotation = R * Quaternion.Euler(0f, 180f, 0f);
        Say(m.name.ToUpper() + "!");
        Sfx.Whoosh();

        float fps = bm.fps, frame = 0f;
        if (!m.submission)   // u58: đòn quật khi đang cầm đầu / chân: diễn 1 lần
        {
            PlanTravel(m, bm, 0f, v);
            bool hit = false;
            while (frame < m.bakedEnd)
            {
                if (!v.roofFalling && v.State != WState.Held || State != WState.Attacking) { StandLockAbort(v); yield break; }
                frame += Time.deltaTime * fps;
                ApplyTravel(frame, v);
                SetBakedFrame(v, frame);
                if (!hit && frame >= m.bakedImpact)
                {
                    hit = true;
                    v.Damage(m.damage * DamageMult);
                    v.hitPop = 1f;
                    Sfx.Slam();
                    CameraRig.Shake(m.shake);
                    Crowd.Excite();
                    int hz = onFloor ? 2 : onApron ? 1 : 0;
                    TableImpact(m, v, hz, v.baked.BakedPelvisWorld(), baked.BakedPelvisWorld());
                    tableDoneAtHit = true;
                }
                yield return null;
            }
            FinishBaked(m, v);
            yield break;
        }
        while (frame < m.bakedHold)
        {
            frame += Time.deltaTime * fps;
            SetBakedFrame(v, frame);
            yield return null;
        }
        yield return LockCore(m, v);   // u57: vòng siết chung + nối khoá (WrestlerLockChain.cs)
    }

    // ---------- Z: kéo đối thủ đang nằm dậy rồi vật ----------
    bool TryPickUp()
    {
        var v = opponent;
        if (v == null || v.State != WState.Down || FlatDistance() > 1.8f) return false;
        StartCoroutine(PickUpRoutine());
        return true;
    }

    IEnumerator PickUpRoutine()
    {
        var v = opponent;
        State = WState.Attacking;
        attackKind = 3;
        animSerial++;
        AutoFace();
        v.StopAllCoroutines();
        v.StartCoroutine(v.GetUp());
        Say("Kéo dậy!");
        float t = 0f;
        while (t < 1.3f && v.State == WState.GettingUp) { t += Time.deltaTime; yield return null; }
        attackKind = 0;
        State = WState.Idle;
        if (v.State == WState.Idle && FlatDistance() < 1.9f) { AutoFace(); BeginGrapple(); }
    }

    // ---------- Irish Whip: chạy, nảy dây, chạy ngược lại ----------
    // u39: đang bị quăng chéo, tới gần góc (cách cả 2 dây < Tune.WhipCornerZone) và vẫn lao về phía góc = đập lưng vào cột, gục ở góc
    bool TryWhipCorner(Vector3 kv)
    {
        Vector3 p = Flat(transform.position);
        float lim = RingHalf - Tune.WhipCornerZone;
        if (Mathf.Abs(p.x) < lim || Mathf.Abs(p.z) < lim) return false;
        if (Mathf.Sign(p.x) != Mathf.Sign(kv.x) || Mathf.Sign(p.z) != Mathf.Sign(kv.z)) return false;
        float sp = kv.magnitude;
        if (Mathf.Abs(kv.x) < sp * 0.3f || Mathf.Abs(kv.z) < sp * 0.3f) return false;   // phải đang chạy chéo
        Vector3 cp = new Vector3(Mathf.Sign(p.x) * CornerD, 0f, Mathf.Sign(p.z) * CornerD);
        whipped = false;
        knockVel = Vector3.zero;
        Vector3 spot = cp * (3.82f / CornerD);
        spot.y = GroundY;
        transform.position = spot;
        float mult = lastAttacker != null ? lastAttacker.DamageMult : 1f;
        Damage(Tune.WhipCornerDamage * mult);
        hitPop = 1f;
        Sfx.Hit();
        Sfx.Rope();
        CameraRig.Shake(0.15f);
        Say("ĐẬP VÀO GÓC!");
        Debug.Log("[Irish Whip] " + displayName + " bị quăng chéo đập vào góc");
        EnterCorner(cp);
        return true;
    }

    // u54: quăng ở SÀN NGOÀI đài: chạy theo hướng quăng (lối đi, ramp, cầu thang, sàn phía trước). Đâm vào rào / thành đài / đồ vật = mất máu + choáng.
    void UpdateWhipFloor(float dt)
    {
        Vector3 p = Flat(transform.position), dir = Flat(knockVel);
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Flat(transform.forward).normalized;
        if (onRoof)   // u56: trên mái lồng: chạy theo đà, quá mép là rơi
        {
            whipT += dt;
            Vector3 q = p + dir * (Tune.WhipSpeed * dt + 0.05f);
            if (Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.z)) > RoofLim && TryRoofFall(dir, true, lastAttacker != null ? lastAttacker.DamageMult : 1f)) return;
            if (Cage.InHole(q)) { StartCoroutine(RoofThroughRoutine(9f, lastAttacker != null ? lastAttacker.DamageMult : 1f)); return; }   // u58: chạy vào lỗ thủng
            knockVel = dir * Tune.WhipSpeed;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 16f);
            stateTimer = Mathf.Max(stateTimer, 0.15f);
            if (whipT > Tune.WhipFloorTime) { whipped = false; knockVel *= 0.25f; stateTimer = 0.5f; }
            return;
        }
        Vector3 go = dir;
        // quăng về phía ramp / cầu thang mà hơi lệch miệng lối vào: tự lái vào giữa
        int s = dir.x > 0.7f ? 1 : dir.x < -0.7f ? -1 : 0;
        bool steer = false;
        float gate = Cage.Type == Cage.Hiac && !outCell ? 0.4f : 1.0f;   // u55: cửa lồng hẹp hơn miệng lối vào
        if (s != 0 && (outCell || ArenaLayout.SideOpen(s)) && s * p.x > FloorMin - 0.3f && Mathf.Abs(p.z) < Tune.WhipRampAssist && Mathf.Abs(p.z) > gate)
        {
            steer = true;
            go = new Vector3(Mathf.Abs(p.z) > gate + 0.25f ? s * 0.25f : s, 0f, -Mathf.Sign(p.z) * 0.8f).normalized;
        }
        if (!steer && TryWhipCage(p, go)) return;   // u58: vách Hell in a Cell
        Vector3 next = p + go * (Tune.WhipSpeed * dt + 0.02f);
        Vector3 over = next - Flat(ArenaLayout.ClampFloor(next, outCell));
        bool crash = !steer && over.magnitude > 0.005f && Vector3.Dot(over.normalized, go) > 0.6f;
        string what = "rào / thành đài";
        if (!crash)
            foreach (var o in PropManager.All)
                if (o != null && o.Blocking && o.zone == 2 && o.InsideTop(next, -0.36f) && Vector3.Dot(Flat(o.transform.position) - p, go) > 0f) { crash = true; what = "đồ vật"; break; }
        whipT += dt;
        if (crash)
        {
            whipped = false;
            knockVel = -go * 1.2f;
            Damage(Tune.WhipWallDamage * (lastAttacker != null ? lastAttacker.DamageMult : 1f));
            balance = Mathf.Max(0f, balance - Tune.WhipWallBalance);
            hitPop = 1f;
            Sfx.Hit(); Sfx.Slam();
            CameraRig.Shake(0.25f);
            Crowd.Excite();
            Say("ĐẬP VÀO " + (what == "đồ vật" ? "ĐỒ VẬT!" : "RÀO!"));
            Debug.Log("[Irish Whip] " + displayName + " ngoài đài: đập vào " + what);
            stateTimer = Tune.WhipWallStun;
            if (balance <= 0f) { knockVel = Vector3.zero; GoDown(1.2f); }
            return;
        }
        knockVel = (steer ? go : dir) * Tune.WhipSpeed;
        if (steer && Mathf.Abs(p.z) < 1.3f) knockVel = new Vector3(s, 0f, 0f) * Tune.WhipSpeed;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(go), dt * 16f);
        stateTimer = Mathf.Max(stateTimer, 0.15f);
        if (whipT > Tune.WhipFloorTime)
        {
            whipped = false;
            knockVel *= 0.25f;
            stateTimer = 0.5f;
        }
    }

    void UpdateWhip(float dt)
    {
        if (onFloor) { UpdateWhipFloor(dt); return; }   // u54
        if (Time.time < whipFxUntil) { stateTimer = Mathf.Max(stateTimer, 0.15f); return; }   // u34: đang phát hoạt ảnh bật dây
        Vector3 kv = Flat(knockVel);
        if (kv.sqrMagnitude < 0.01f) kv = transform.forward;
        kv = kv.normalized * Tune.WhipSpeed;
        if (TryWhipCorner(kv)) return;     // u39: quăng chéo lao vào góc
        if (TryWhipBounceFx(kv)) return;
        Vector3 p = transform.position;
        bool b = false;
        // u39: chạm dây (kể cả chạy chéo) thì luôn bật lại VUÔNG GÓC với dây
        if (Mathf.Abs(p.x) > RingHalf - 0.25f && Mathf.Sign(p.x) == Mathf.Sign(kv.x) && Mathf.Abs(p.x) >= Mathf.Abs(p.z)) { kv = new Vector3(-Mathf.Sign(p.x), 0f, 0f) * Tune.WhipSpeed; b = true; }
        else if (Mathf.Abs(p.z) > RingHalf - 0.25f && Mathf.Sign(p.z) == Mathf.Sign(kv.z)) { kv = new Vector3(0f, 0f, -Mathf.Sign(p.z)) * Tune.WhipSpeed; b = true; }
        else if (Mathf.Abs(p.x) > RingHalf - 0.25f && Mathf.Sign(p.x) == Mathf.Sign(kv.x)) { kv = new Vector3(-Mathf.Sign(p.x), 0f, 0f) * Tune.WhipSpeed; b = true; }
        if (b) { whipBounces++; whipT = 0f; Sfx.Rope(); CameraRig.Shake(0.08f); }
        knockVel = kv;
        whipT += dt;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(kv), dt * 16f);
        stateTimer = Mathf.Max(stateTimer, 0.15f);
        if (whipBounces >= 2 || (whipBounces >= 1 && whipT > 1.3f) || whipT > 3f)
        {
            whipped = false;
            knockVel *= 0.25f;
        }
    }
}
