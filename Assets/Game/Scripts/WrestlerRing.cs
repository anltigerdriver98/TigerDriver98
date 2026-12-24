using System.Collections;
using UnityEngine;

// Khoá mục tiêu, bước qua dây ra apron, leo góc đài, đòn từ góc đài và đập đối thủ nằm sàn.
public partial class Wrestler
{
    public const float ApronD = 4.6f;       // khoảng cách từ tâm tới chỗ đứng trên apron (giữa dây 4.28 và mép 4.87)
    const float CornerD = 4.2f;             // tâm cột góc (gần đúng)
    [System.NonSerialized] public bool onApron, onTop;
    [System.NonSerialized] public MoveDef groundStrikeMove, topDownMove, topStandMove;
    float strafeYaw;
    Vector3 moveLocal = Vector3.forward;
    Vector3 topCorner;

    // u51: nhắm ai là tự khoá người đó (bỏ ô tick). Không khoá khi: mục tiêu trống (Shift), đang chạy, trên apron, đang bê bàn (cần quay mặt ra dây để ném)
    bool LockedOn => isPlayer && !noTarget && !running && !HoldingTable && opponent != null && opponent.Alive && !onApron && !Cage.AtDoor(this);

    IEnumerator ClimbRoutine(Vector3 cp)
    {
        State = WState.Climbing;
        animSerial++;
        scripted = true;
        running = false;
        topCorner = cp;
        Vector3 a = transform.position;
        Vector3 top = cp * (4.02f / CornerD);
        top.y = FloorY + 1.23f;
        Vector3 face = Flat(-cp);
        transform.rotation = Quaternion.LookRotation(Flat(cp - a).sqrMagnitude > 0.01f ? Flat(cp - a) : -face);
        // Đợt 2: hoạt ảnh leo cột (BsClimbUp: áp vào cột, tay chân leo luân phiên, lên 1 m), xong quay mặt vào đài
        var cb = baked != null ? BakedMove.Load("BsClimbUp") : null;
        if (cb != null)
        {
            yield return SoloBaked(cb, transform.rotation, 0f, 1.25f, top, transform.rotation);   // u52: leo xong đứng quay lưng vào đài, HandleTop tự xoay về phía đối thủ
            onApron = false;
            onTop = true;
            State = WState.OnTop;
            Crowd.Excite();
            yield break;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
        {
            Vector3 p = Vector3.Lerp(a, top, t);
            p.y = Mathf.Lerp(a.y, top.y, Mathf.SmoothStep(0f, 1f, t * 1.15f));
            transform.position = p;
            if (t > 0.6f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), Time.deltaTime * 10f);
            yield return null;
        }
        transform.position = top;
        transform.rotation = Quaternion.LookRotation(face);
        onApron = false;
        onTop = true;
        State = WState.OnTop;
        if (isPlayer) Say("Trên góc đài!");
        Crowd.Excite();
    }

    void HandleTop(float dt)
    {
        // quay mặt theo đối thủ (trong khoảng nhìn vào đài)
        if (opponent != null)
        {
            Vector3 to = Flat(opponent.transform.position - transform.position);
            if (to.sqrMagnitude > 0.05f && Vector3.Dot(to.normalized, Flat(-topCorner).normalized) > 0.2f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), dt * 6f);
                return;
            }
        }
        // u52: leo xong đứng quay lưng vào đài: tự quay mặt vào giữa đài
        if (Vector3.Dot(Flat(transform.forward), Flat(-topCorner).normalized) < 0.2f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Flat(-topCorner)), dt * 6f);
    }

    // Z trên cột: leo xuống vào trong đài, hoặc (Z + mũi tên ra ngoài) xuống apron
    IEnumerator ClimbDownRoutine(bool toApron)
    {
        State = WState.Climbing;
        animSerial++;
        Vector3 a = transform.position;
        Vector3 b = toApron ? new Vector3(Mathf.Sign(topCorner.x) * ApronD, 0f, Mathf.Sign(topCorner.z) * (ApronD - 0.4f))
                            : topCorner * ((RingHalf - 0.35f) / CornerD);
        b.y = GroundY;
        // Đợt 2: hoạt ảnh xuống cột (BsClimbDown: quay mặt vào cột, leo xuống 1 m)
        var cb = baked != null ? BakedMove.Load("BsClimbDown") : null;
        if (cb != null)
        {
            Vector3 toPost = Flat(topCorner - a);
            Quaternion R = Quaternion.LookRotation(toPost.sqrMagnitude > 0.001f ? toPost.normalized : transform.forward);
            Vector3 away = Flat(b - topCorner);
            // u52: quay lưng vào đài rồi mới leo xuống
            Quaternion q0 = transform.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f) { transform.rotation = Quaternion.Slerp(q0, R, t); yield return null; }
            transform.rotation = R;
            yield return SoloBaked(cb, R, 1.25f, 0f, b, Quaternion.LookRotation(away.sqrMagnitude > 0.001f ? away.normalized : -(R * Vector3.forward)));
        }
        else
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                Vector3 p = Vector3.Lerp(a, b, t);
                p.y = Mathf.Lerp(a.y, b.y, t * t);
                transform.position = p;
                yield return null;
            }
        }
        onTop = false;
        onApron = toApron;
        scripted = false;
        State = WState.Idle;
    }

    // A / S khi đứng trên góc đài
    bool TryTopAttack()
    {
        if (State != WState.OnTop || MatchOver) return false;
        if (DiveTurning) return true;   // u50
        if (onTable != null) return TableTopAttack();   // u36: đứng trên bàn
        if (opponent == null) return false;
        var v = opponent;
        float dist = Flat(v.transform.position - transform.position).magnitude;
        if (CageSeparates(v)) dist = 99f;   // u47: lồng thép ngăn giữa
        if (v.State == WState.Down && dist < 5f) { StartCoroutine(AimedRoutine(topDownMove ?? MoveDef.DvFrogSplash, true)); return true; }
        if (v.CanBeHit && v.State != WState.OnTop && dist < 5f) { StartCoroutine(AimedRoutine(StandDive, false)); return true; }
        StartCoroutine(JumpDownRoutine());
        return true;
    }

    IEnumerator JumpDownRoutine()
    {
        State = WState.Climbing;
        animSerial++;
        Vector3 a = transform.position;
        Vector3 jf = Flat(transform.forward), inn = Flat(-topCorner).normalized;
        if (onTop && onTable == null && Vector3.Dot(jf, inn) < 0.2f) { jf = inn; transform.rotation = Quaternion.LookRotation(inn); }   // u52: chưa kịp quay vào đài
        Vector3 b = a + jf * 1.4f;
        b.y = FloorY;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            Vector3 p = Vector3.Lerp(a, b, t);
            p.y = Mathf.Lerp(a.y, b.y, t * t) + Mathf.Sin(t * Mathf.PI) * 0.3f;
            transform.position = p;
            yield return null;
        }
        onTop = false;
        scripted = false;
        State = WState.Idle;
        Sfx.Slam();
    }

    // A khi đứng cạnh đối thủ đang nằm
    bool TryGroundStrike()
    {
        var v = opponent;
        if (TryBreakStomp()) return true;   // u58: dẫm phá thế đè / khoá
        if (v == null || v.State != WState.Down || !SameLevel || v.onTable != null || Flat(v.LyingPelvis() - transform.position).magnitude > 1.9f) return false;   // u36: người nằm trên bàn thì không dẫm
        // Bấm đều: dẫm nhẹ. Dẫm liên tiếp lần thứ 3 (trong 1.5 giây) mới tung đòn nằm đã chọn (Elbow Drop / Splash...)
        stompCombo = Time.time - lastStompT < 1.5f ? stompCombo + 1 : 1;
        lastStompT = Time.time;
        if (stompCombo >= 3) { stompCombo = 0; StartCoroutine(AimedRoutine(groundStrikeMove ?? MoveDef.ElbowDrop, true)); }
        else StartCoroutine(StompRoutine());
        return true;
    }

    int stompCombo;
    float lastStompT;

    // Dẫm nhẹ đối thủ đang nằm: nhanh, sát thương nhỏ, đối thủ vẫn nằm
    IEnumerator StompRoutine(Wrestler target = null)
    {
        // target != null (u58): dẫm vào người đang đè / khoá hoặc người đang bị đè / khoá để phá thế
        State = WState.Attacking;
        attackKind = 2;
        animSerial++;
        AutoFace();
        float windup = 0.2f * TimeMult, total = 0.45f * TimeMult;
        var v0 = target != null ? target : opponent;
        if (target != null) transform.rotation = Quaternion.LookRotation(Flat(target.LyingPelvis() - transform.position).sqrMagnitude > 0.01f ? Flat(target.LyingPelvis() - transform.position) : transform.forward);
        Vector3 aim = v0 != null ? Flat(v0.LyingPelvis()) : Flat(transform.position + transform.forward);   // điểm dẫm
        if (v0 != null) v0.crushIncomingT = Time.time;
        // u52: dẫm mới (BsStomp Đ ngửa / BsStompProne Đ sấp): bước tới cách ngực 0.5 m rồi dẫm vào ngực
        var sb = v0 != null && baked != null ? BakedMove.Load(v0.prone ? "BsStompProne" : "BsStomp") : null;
        float rate = Tune.StompRate / TimeMult;
        if (sb != null)
        {
            windup = StompHitF / (sb.fps * rate); total = (sb.frames - 1) / (sb.fps * rate);
            Vector3 chest = aim + Flat(v0.LyingHeadDir()).normalized * 0.42f * v0.baked.Scale;
            Vector3 dir = chest - Flat(transform.position);
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Flat(transform.forward).normalized;
            Vector3 from = transform.position, to = chest - dir * 0.5f * baked.Scale;
            to.y = from.y;
            transform.rotation = Quaternion.LookRotation(dir);
            PlayPunch(sb, rate);
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / windup));
                yield return null;
            }
        }
        else { kickT = 0f; kickTotal = total; yield return new WaitForSeconds(windup); }
        var v = target != null ? target : opponent;
        if (target != null)
        {
            var h = HoldOwner(target);
            if (h != null && Flat(target.LyingPelvis() - transform.position).magnitude < 2.1f)
            {
                Vector3 kd = Flat(h.transform.position - transform.position);
                Debug.Log("[Phá thế] " + displayName + " dẫm " + target.displayName + " -> phá thế của " + h.displayName);
                float dm = Random.Range(2.5f, 4f) * DamageMult;
                h.lastAttacker = this; h.lastAttackedT = Time.time;
                if (target != h && !IsAlly(target)) target.Damage(dm);
                h.TakeHit(target == h ? dm : 0f, kd.sqrMagnitude > 0.001f ? kd.normalized : transform.forward, false);   // TakeHit -> BreakHoldOnHit thả người bị giữ
                target.hitPop = 1f;
                Sfx.Hit();
                CameraRig.Shake(0.15f);
                Crowd.Excite();
            }
            else Sfx.Whoosh();
        }
        else if (v != null && v.State == WState.Down && Flat(v.LyingPelvis() - aim).magnitude <= Tune.CrushMissRadius
            && Flat(v.LyingPelvis() - transform.position).magnitude < 2.1f)
        {
            v.Damage(Random.Range(2.5f, 4f) * DamageMult);
            v.hitPop = 1f;
            Sfx.Hit();
            CameraRig.Shake(0.12f);
            Say("DẪM!");
            if (sb != null && v == v0) v.PlayStomped(sb, rate);
        }
        else
        {
            Sfx.Whoosh();
            if (v != null) { attackKind = 0; CrushMissed(false, "dẫm"); yield break; }
        }
        yield return new WaitForSeconds(total - windup);
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // Đòn làm sẵn nhắm vào chỗ đối thủ đang đứng / nằm; người ra đòn được kéo dần từ chỗ thật về đúng quỹ đạo
    IEnumerator AimedRoutine(MoveDef m, bool victimDown)
    {
        if (m.topStand) { yield return TopStandRoutine(m); yield break; }   // u57
        if (m.dive) { yield return DiveRoutine(m); yield break; }   // u50: 24 đòn diving có cách diễn riêng
        var v = opponent;
        var bm = BakedMove.Load(m.baked);
        if (bm == null || baked == null || v.baked == null)
        {
            onTop = false; scripted = false; State = WState.Idle;
            yield break;
        }
        State = WState.Attacking;
        attackKind = 4;
        animSerial++;
        running = false;
        bool fromHigh = onTop || onApron || airborneFromApron || (onTable != null && v.onTable != onTable);   // nhảy từ trên dây / apron (u34: cả Springboard, u36: từ bàn)
        airborneFromApron = false;
        propFromHigh = fromHigh;   // u36: rơi xuống người nằm trên bàn thì bàn mất máu x3
        if (onTable != null) onTable = null;
        if (!victimDown)
        {
            v.StopAllCoroutines();
            v.whipped = false;
            v.knockVel = Vector3.zero;
            v.State = WState.Held; v.opponent = this;
            v.scripted = true;
            v.escapeMeter = 0f;
            v.throwTilt = 0f;
        }
        else v.crushIncomingT = Time.time;   // đợt 2 - E: đối thủ nằm chưa bị khoá, còn lăn né được tới lúc chạm
        leanTilt = 0f;

        Vector3 vp0 = bm.SamplePelvis(1, 0f), ap0 = bm.SamplePelvis(0, 0f);
        Vector3 me = Flat(transform.position);
        Quaternion R;
        Vector3 vpos = victimDown ? v.LyingPelvis() : v.transform.position;
        if (victimDown)
        {
            // đầu đối thủ trong đòn hướng theo đầu thật; chọn chiều nào khiến điểm xuất phát gần mình hơn
            Vector3 h = v.LyingHeadDir();
            Quaternion r1 = Quaternion.LookRotation(h.normalized), r2 = Quaternion.LookRotation(-h.normalized);
            Vector3 off = new Vector3(ap0.x - vp0.x, 0f, ap0.z - vp0.z);
            float d1 = (Flat(vpos) + r1 * off - me).sqrMagnitude;
            float d2 = (Flat(vpos) + r2 * off - me).sqrMagnitude;
            R = d1 <= d2 ? r1 : r2;
        }
        else
        {
            Vector3 d = Flat(v.transform.position - transform.position);
            R = Quaternion.LookRotation(d.sqrMagnitude > 0.001f ? d.normalized : transform.forward);
        }

        baked.Play(bm, 0, transform, 0.15f);
        if (!victimDown) v.baked.Play(bm, 1, transform, 0.2f);
        Vector3 myPelvis = baked.SnapPelvis;
        float sc = v.baked.Scale;
        Vector3 anchor = vpos - R * new Vector3(vp0.x, 0f, vp0.z) * sc;
        anchor.y = v.FloorY;                 // nhảy từ apron xuống sàn: mốc ở mặt sàn của đối thủ
        Vector3 aim = Flat(vpos);            // điểm rơi
        bool victimFloor = v.onFloor, victimApron = v.onApron;
        onTop = false;
        scripted = false;
        transform.position = anchor;
        transform.rotation = R;
        if (!victimDown)
        {
            v.transform.position = anchor;
            v.transform.rotation = R * Quaternion.Euler(0f, 180f, 0f);
        }
        baked.correction = myPelvis - baked.BakedPelvisWorld();
        baked.correctionEnd = Mathf.Max(1f, m.bakedImpact - 2f);

        float fps = bm.fps, frame = 0f;
        bool hit = false, missed = false;
        Prop landTb = null;   // u50: người ra đòn cũng nằm trên bàn (chỉ gắn lúc hết đòn)
        while (frame < m.bakedEnd)
        {
            aimedFlightT = Time.time;   // u36: đang bay, không kẹp vị trí theo khu vực
            frame += Time.deltaTime * fps;
            if (victimDown && !hit) baked.frame = frame; else SetBakedFrame(v, frame);
            if (hit)   // u50: bàn vỡ lúc chạm thì cả hai hạ xuống sàn
            {
                Vector3 ay = transform.position; ay.y = Mathf.MoveTowards(ay.y, v.FloorY, 4f * Time.deltaTime); transform.position = ay;
            }
            if (!hit && !missed && frame >= m.bakedImpact)
            {
                if (victimDown)
                {
                    // trúng chỉ khi đối thủ vẫn nằm trong vòng 1 m quanh điểm rơi
                    bool inZone = v.State == WState.Down && !v.scripted && Flat(v.LyingPelvis() - aim).magnitude <= Tune.CrushMissRadius;
                    if (!inZone) { missed = true; break; }
                    v.StopAllCoroutines();
                    v.whipped = false;
                    v.knockVel = Vector3.zero;
                    v.State = WState.Held; v.opponent = this;
                    v.scripted = true;
                    v.escapeMeter = 0f;
                    v.throwTilt = 0f;
                    v.transform.position = anchor;
                    v.transform.rotation = R * Quaternion.Euler(0f, 180f, 0f);
                    v.baked.Play(bm, 1, transform, 0.08f);
                    SetBakedFrame(v, frame);
                }
                hit = true;
                v.Damage(m.damage * DamageMult);
                v.hitPop = 1f;
                Sfx.Slam();
                CameraRig.Shake(m.shake);
                Crowd.Excite();
                Say(m.name.ToUpper() + "!");
                // u50: bàn vỡ ĐÚNG lúc chạm (giống đòn vật ở u49)
                TableImpact(m, v, victimFloor ? 2 : victimApron ? 1 : 0, v.baked.BakedPelvisWorld(), baked.BakedPelvisWorld());
                tableDoneAtHit = true;
                landTb = onTable; onTable = null;
            }
            yield return null;
        }
        if (landTb != null && !landTb.broken) onTable = landTb;
        baked.correction = Vector3.zero;
        if (missed)
        {
            propFromHigh = false;   // u36
            // HỤT: người nhảy rơi xuống chỗ trống
            if (victimFloor && !onFloor) { onApron = false; onFloor = true; selfOutT = Time.time; }   // u39: tự nhảy ra ngoài
            else if (victimApron && !onFloor) onApron = true;   // u33: nhảy vào người trên apron thì rơi xuống apron
            transform.position = PlaceInZone(baked.BakedPelvisWorld(), onFloor ? 2 : onApron ? 1 : 0);
            baked.Stop(0.25f);
            attackKind = 0;
            CrushMissed(fromHigh, m.name);
            yield break;
        }
        if (v.onFloor && !onFloor) { onApron = false; onFloor = true; selfOutT = Time.time; }   // tiếp đất cùng đối thủ dưới sàn
        else if (victimApron && !onFloor) onApron = true;                 // u33: đối thủ trên apron: cả hai ở lại apron
        FinishBaked(m, v);
    }

    // Dẫm / nhảy đè hụt: tự mất ít máu và choáng; nhảy từ trên cao hụt thì nằm lại, Thăng bằng tụt nhiều
    void CrushMissed(bool fromHigh, string what)
    {
        Sfx.Slam();
        CameraRig.Shake(fromHigh ? 0.3f : 0.1f);
        HP = Mathf.Max(0f, HP - (fromHigh ? Tune.TopMissSelfDmg : Tune.CrushMissSelfDmg));
        Say(displayName + (fromHigh ? " NHẢY HỤT!" : " HỤT!"));
        Debug.Log("[Miss] " + displayName + " " + what + " hụt (đối thủ lăn khỏi điểm rơi)" + (fromHigh ? " - từ trên cao, nằm lại" : ""));
        if (fromHigh)
        {
            balance = Mathf.Max(0f, balance - Tune.TopMissBalance);
            lie = 1f;
            GoDown(Tune.TopMissDown);
        }
        else
        {
            State = WState.Stunned;
            stateTimer = Tune.CrushMissStun;
        }
    }
}
