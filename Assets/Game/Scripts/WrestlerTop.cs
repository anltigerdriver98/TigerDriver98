using System.Collections;
using UnityEngine;

// u57 (24/12/2026): 20 ĐÒN DIVING LÊN ĐỐI THỦ ĐỨNG (Blender\\Diving\\top_*, xuất bằng export_new31.py -> Moves/Top*.txt). Ô "Diving / Standing".
// Dùng khi: trên cột / bàn / apron / Springboard / nóc Hell in a Cell mà Đ đang đứng, bấm A.
// Clip: P rời cột ở khung 8, chạm Đ ở grabFrame, trừ máu ở bakedImpact. Trước grabFrame Đ còn tự do (né được); đường bay bám theo Đ một chút (Tune.TopHoming).
// Từ grabFrame: hai người dùng chung 1 mốc nên vị trí so với nhau đúng như Blender. Sát dây / rào thì cả cụm tự dời vào (PlanTravel).
public partial class Wrestler
{
    float diveFaceT = -99f;          // (người bị nhảy vào) đang bị xoay từ từ cho đúng hướng trong clip
    Quaternion diveFaceTo, diveFaceCur;

    void TickDiveFace(float dt)
    {
        if (Time.time > diveFaceT || !(IsFree || State == WState.Stunned)) return;
        diveFaceCur = Quaternion.RotateTowards(diveFaceCur, diveFaceTo, Tune.TopTurnSpeed * dt);
        transform.rotation = diveFaceCur;
    }

    void FaceForDive(Quaternion q)
    {
        if (Time.time > diveFaceT) diveFaceCur = transform.rotation;
        diveFaceTo = q;
        diveFaceT = Time.time + 0.06f;
    }

    IEnumerator TopStandRoutine(MoveDef m)
    {
        var v = opponent;
        var bm = BakedMove.Load(m.baked);
        bool roof = roofDive; roofDive = false;
        bool air = airborneFromApron; airborneFromApron = false;
        if (v == null || bm == null || baked == null || v.baked == null)
        {
            Debug.LogWarning("[Diving] Thiếu hoạt ảnh " + m.baked + " (Resources/Moves) - bỏ qua đòn " + m.name);
            StartCoroutine(JumpDownRoutine());
            yield break;
        }
        if (m.diveBack && !air)      // đòn nhảy ngược: quay lưng về phía Đ trước
        {
            Quaternion q0 = transform.rotation;
            Vector3 toV = Flat(v.transform.position - transform.position);
            Quaternion q1 = Quaternion.LookRotation(toV.sqrMagnitude > 0.001f ? -toV.normalized : -transform.forward);
            for (float t = 0f; t < 1f; t += Time.deltaTime / Tune.DiveTurnTime)
            {
                diveTurnUntil = Time.time + 0.1f;
                transform.rotation = Quaternion.Slerp(q0, q1, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            transform.rotation = q1;
            diveTurnUntil = -99f;
        }
        if (MatchOver) yield break;
        if (!v.CanBeHit || v.State == WState.OnTop) { if (onTop && onTable == null) StartCoroutine(JumpDownRoutine()); yield break; }

        State = WState.Attacking;
        attackKind = 4;
        animSerial++;
        running = false;
        scripted = true;
        leanTilt = 0f;
        propFromHigh = true;
        onTable = null;
        bool victimFloor = v.onFloor, victimApron = v.onApron;
        float grab = m.grabFrame, fps = bm.fps, frame = air ? DiveLaunchF : 0f;
        Vector3 vpC = bm.SamplePelvis(1, grab) * v.baked.Scale; vpC.y = 0f;
        Vector3 fly = Flat(v.transform.position - transform.position);
        Quaternion R = Quaternion.LookRotation(fly.sqrMagnitude > 0.01f ? fly.normalized : Flat(transform.forward).normalized);
        Quaternion vface = m.faceVictimAway ? R : R * Quaternion.Euler(0f, 180f, 0f);
        Vector3 aim = Flat(v.transform.position), aim0 = aim;
        var pa = DiveAnchor(ref divePAnchor, name + "_DiveP");
        Vector3 anc = aim - R * vpC; anc.y = v.FloorY;
        pa.SetPositionAndRotation(anc, R);

        baked.Play(bm, 0, pa, air ? 0.2f : 0.15f);
        baked.frame = frame;
        baked.correction = baked.SnapPelvis - baked.BakedPelvisWorld();   // chỗ đứng thật -> nhập dần vào đường bay sau khi rời cột
        baked.correctionHold = roof ? 1e6f : DiveLaunchF;
        baked.correctionEnd = Mathf.Max(DiveLaunchF + 1f, grab - 1f);
        Vector3 roofC = baked.correction;
        diveBm = bm;
        diving = true;
        onTop = false;
        Debug.Log("[Diving] " + displayName + ": " + m.name + " vào " + v.displayName + " đang đứng (cách " + fly.magnitude.ToString("0.0") + " m)");

        // 1. Bay tới. Đ chưa bị khoá
        bool launched = false;
        while (frame < grab)
        {
            aimedFlightT = Time.time;
            frame += Time.deltaTime * fps * (roof && launched ? Tune.RoofDiveRate : 1f);
            if (!launched && frame >= DiveLaunchF) { launched = true; v.crushIncomingT = Time.time; Sfx.Whoosh(); if (roof) LeaveRoof(); }
            baked.frame = Mathf.Min(frame, grab);
            if (launched)
            {
                // bám theo Đ, tối đa Tune.TopHomingMax m so với lúc bật
                Vector3 want = aim0 + Vector3.ClampMagnitude(Flat(v.transform.position) - aim0, Tune.TopHomingMax);
                Vector3 step = Vector3.MoveTowards(aim, want, Tune.TopHoming * Time.deltaTime) - aim;
                aim += step; pa.position += step;
                if (m.faceVictimAway || frame > grab - 9f) v.FaceForDive(vface);
                if (roof) RoofFlight(roofC, (frame - DiveLaunchF) / Mathf.Max(1f, grab - 1f - DiveLaunchF));
            }
            Vector3 pel = baked.BakedPelvisWorld();
            transform.position = new Vector3(pel.x, roof ? Mathf.Max(pa.position.y, pel.y - bm.h0 * baked.Scale) : launched ? pa.position.y : transform.position.y, pel.z);
            yield return null;
        }
        bool ok = v.Alive && v.CanBeHit && v.State != WState.OnTop && !v.scripted && v.onTable == null && v.onFloor == victimFloor && v.onApron == victimApron
            && Flat(v.transform.position - aim).magnitude <= Tune.CrushMissRadius;
        if (!ok) { if (roof) RoofDiveLanded(); DiveMissed(m, victimFloor, victimApron); yield break; }

        // 2. Chạm: từ đây hai người dùng chung mốc = transform của P
        diving = false; diveBm = null;
        if (victimFloor && !onFloor) { onApron = false; onFloor = true; selfOutT = Time.time; }
        else if (victimApron && !onFloor) onApron = true;
        else if (!victimFloor && !victimApron) { onApron = false; onFloor = false; }
        if (victimFloor) outCell = v.outCell;
        Vector3 vNow = Flat(v.transform.position);
        v.StopAllCoroutines();
        v.whipped = false; v.running = false; v.bigAttacking = false; v.inCorner = false;
        v.attackKind = 0;
        v.knockVel = Vector3.zero;
        v.State = WState.Held; v.opponent = this;
        v.scripted = true;
        v.escapeMeter = 0f;
        v.throwTilt = 0f;
        scripted = false;
        transform.SetPositionAndRotation(pa.position, R);
        baked.correction = Vector3.zero;
        baked.SetAnchor(transform);
        PlaceBakedVictim(v);
        v.baked.Play(bm, 1, transform, 0.1f);
        v.baked.correction = vNow - aim;                  // lệch vài chục cm: kéo Đ vào đúng chỗ trong 8 khung
        v.baked.correctionHold = grab; v.baked.correctionEnd = grab + 8f;
        SetBakedFrame(v, frame);
        PlanTravel(m, bm, grab, v);
        if (m.bakedImpact > grab + 1f) { Sfx.Hit(); v.hitPop = 0.5f; }

        bool hit = false, pinNow = m.pinFrame > 0f && MatchRules.Pin && !MatchOver;
        float stop = pinNow ? m.pinFrame : m.bakedEnd;
        while (frame < stop)
        {
            aimedFlightT = Time.time;
            ApplyTravel(frame, v);
            SetBakedFrame(v, frame);
            if (!hit && frame >= m.bakedImpact)
            {
                hit = true;
                v.Damage(m.damage * DamageMult * SpecMult * (roof ? Tune.RoofDiveMult : 1f));
                if (finishing) FinLand(v);
                if (roof) RoofDiveLanded();
                v.hitPop = 1f;
                Sfx.Slam();
                CameraRig.Shake(m.shake);
                Crowd.Excite();
                Say(m.name.ToUpper() + "!");
                TableImpact(m, v, victimFloor ? 2 : victimApron ? 1 : 0, v.baked.BakedPelvisWorld(), baked.BakedPelvisWorld());
                tableDoneAtHit = true;
            }
            yield return null;
            frame += Time.deltaTime * fps;
        }
        propFromHigh = false;
        if (pinNow) { tableDoneAtHit = false; yield return InstantPinHold(m, v); yield break; }
        FinishBaked(m, v);
    }

    // ---------- Chạy + A khi Đ đang NẰM phía trước (Running Leg Drop / Rolling Senton) ----------
    [System.NonSerialized] public MoveDef runDownMove;
    bool RunDownReady()
    {
        var v = opponent;
        if (MatchOver || !IsFree || heldProp != null || v == null || v.State != WState.Down || v.scripted || !SameLevel || v.onApron != onApron || onApron || v.onTable != null || baked == null || v.baked == null) return false;
        Vector3 d = Flat(v.LyingPelvis() - transform.position);
        return d.magnitude < Tune.RunDownRange && d.magnitude > 0.7f && Vector3.Angle(transform.forward, d) < 50f;
    }
    public bool TryRunDown(MoveDef m)
    {
        if (m == null) m = runDownMove ?? MoveDef.AllRunDown[0];
        if (!RunDownReady() || BakedMove.Load(m.baked) == null) return false;
        StartCoroutine(DiveRoutine(m));
        return true;
    }

    // ---------- ĐÒN STRIKE SPECIAL: mỗi đô vật 1 đòn, tốn 1 lượt Finisher, sát thương x2 ----------
    // u58: chỉ ra khi đang bật chế độ Finisher (phím D / bấm vào hình tròn Finisher), bằng ĐÚNG NÚT của loại đòn đó:
    //   btn 0 = A (đòn chạy, đòn drop lên người nằm, đòn Diving đánh) · 1 = S (đòn Diving vật) · 2 = S + A (đòn đánh đứng) · 3 = AI, cách nào cũng được
    // Đòn dùng được tuỳ loại: đòn đánh đứng -> Đ đứng · đòn drop -> Đ nằm · đòn Diving -> đang ở trên cao.
    [System.NonSerialized] public MoveDef specialMove;
    float SpecMult => finishing ? FinDamageMult : 1f;

    // ---------- u58: ô Diving chia 2: A = đòn đánh, S = đòn vật ----------
    [System.NonSerialized] public MoveDef topGrabMove;
    bool divePressS;                   // nút vừa bấm từ trên cao là S
    MoveDef StandDive => (divePressS ? topGrabMove : topStandMove) ?? MoveDef.MissileDropkick;
    // S trên apron / nóc lồng: nhảy vào đối thủ đang đứng bằng đòn vật
    bool TryDiveGrab()
    {
        var v = opponent;
        if (v == null || heldProp != null || v.State == WState.Down) return false;
        if (onRoof) return TryRoofDive(null);
        if (!onApron) return false;
        if (v.onFloor) return TryApronDive();
        return !v.onApron && FlatDistance() > Tune.SpringGrabMin && TrySpringboard();
    }

    public bool TrySpecial(int btn)
    {
        var m = specialMove; var v = opponent;
        if (m == null || v == null || MatchOver || !FinMode || finishing || DiveTurning || heldProp != null || baked == null || v.baked == null || BakedMove.Load(m.baked) == null) return false;
        IEnumerator r = null;
        if (m.topStand || (m.dive && !m.drop))
        {
            bool grab = System.Array.IndexOf(MoveDef.AllTopGrab, m) >= 0;
            if (btn != 3 && (grab ? btn != 1 : btn == 1)) return false;
            bool vOk = m.topStand ? v.CanBeHit && v.State != WState.OnTop && v.onTable == null : v.State == WState.Down;
            if (!vOk) return false;
            float dist = Flat(v.transform.position - transform.position).magnitude;
            if (State == WState.OnTop) { if (dist > 5f || CageSeparates(v)) return false; }
            else if (IsFree && onRoof) { if (!RoofDiveReady()) return false; roofDive = true; }
            else if (!(IsFree && onApron && v.onFloor && dist < 3.5f && !CellSeparates(v))) return false;
            r = m.topStand ? TopStandRoutine(m) : DiveRoutine(m);
        }
        else if (m.drop)
        {
            if (btn == 1 || !IsFree || v.State != WState.Down || v.scripted || !SameLevel || onApron || v.onTable != null) return false;
            if (m.runMax > 0f ? !RunDownReady() : Flat(v.LyingPelvis() - transform.position).magnitude > 1.9f) return false;
            r = DiveRoutine(m);
        }
        else
        {
            if (btn == 1 || (btn == 0 && !running) || !IsFree || v.inCorner || v.onTable != null || !(v.CanBeHit || v.whipped) || v.cageHang || CellSeparates(v) || v.onFloor != onFloor) return false;
            Vector3 d = Flat(v.transform.position - transform.position);
            if (d.magnitude > 3.4f || d.magnitude < 0.3f) return false;
            r = BigAttackRoutine(m);
        }
        StartCoroutine(SpecialRoutine(m, r));
        return true;
    }

    IEnumerator SpecialRoutine(MoveDef m, IEnumerator r)
    {
        finishing = true;
        MatchManager.Big("SPECIAL!");
        Say(displayName + ": " + m.name);
        Crowd.Excite();
        Debug.Log("[Special] " + displayName + ": " + m.name);
        yield return r;
        finishing = false;
    }
}
