using System.Collections;
using UnityEngine;

// u50 (23/12/2026): 24 ĐÒN DIVING (batch47, Blender\Diving, xuất bằng export_new27.py -> Moves/Dive*.txt). Ô "Góc đài: đối thủ nằm" trong Bộ đòn.
// Dùng khi: đứng trên cột / trên bàn / trên apron (Đ nằm dưới sàn) / Springboard mà Đ đang nằm, bấm A.
// Clip: P đứng trên cột (khung 0), bật ở khung 8, chạm ở bakedImpact, tự lui ra và đứng dậy ở bakedEnd. P bay về +Z, điểm chạm trên người Đ ở gốc (0,0),
//   Đ nằm ngửa đầu về -X. Hai người dùng HAI mốc riêng: mốc Đ xoay theo đúng hướng Đ đang nằm (Đ không bị giật xoay), mốc P theo hướng bay thật.
// Trúng: P đứng dậy, Đ nằm. Hụt (Đ lăn khỏi điểm rơi): P nằm lại như cũ (CrushMissed).
public partial class Wrestler
{
    const float DiveLaunchF = 8f;            // khung rời cột (BAT = 9 trong Blender)
    Transform divePAnchor, diveVAnchor;
    BakedMove diveBm;
    bool diving;
    float diveTurnUntil = -99f;              // đang quay lưng vào đài trên cột (đòn nhảy ngược): khoá điều khiển
    public bool DiveTurning => Time.time < diveTurnUntil;

    static Transform DiveAnchor(ref Transform t, string n)
    {
        if (t == null) t = new GameObject(n).transform;
        return t;
    }

    IEnumerator DiveRoutine(MoveDef m)
    {
        var v = opponent;
        var bm = BakedMove.Load(m.baked);
        if (v == null || bm == null || baked == null || v.baked == null)
        {
            Debug.LogWarning("[Diving] Thiếu hoạt ảnh " + m.baked + " (Resources/Moves) - bỏ qua đòn " + m.name);
            StartCoroutine(JumpDownRoutine());
            yield break;
        }
        bool roof = roofDive; roofDive = false;   // u57: nhảy từ nóc Hell in a Cell (WrestlerRoof.cs)
        float LF = m.drop ? m.takeoff : DiveLaunchF;   // u57: khung bật
        bool air = airborneFromApron;        // Springboard: đang ở trên không, bỏ đoạn nhún
        airborneFromApron = false;

        // 1. Đòn nhảy ngược: quay lưng vào đối thủ trước
        if (m.diveBack && !air)
        {
            Quaternion q0 = transform.rotation;
            Vector3 toV = Flat(v.LyingPelvis() - transform.position);
            Quaternion q1 = Quaternion.LookRotation(toV.sqrMagnitude > 0.001f ? -toV.normalized : -transform.forward);
            for (float t = 0f; t < 1f; t += Time.deltaTime / (m.drop ? Tune.DropTurnTime : Tune.DiveTurnTime))
            {
                diveTurnUntil = Time.time + 0.1f;
                transform.rotation = Quaternion.Slerp(q0, q1, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            transform.rotation = q1;
            diveTurnUntil = -99f;
        }
        if (MatchOver) yield break;
        // Đ đã đứng dậy trong lúc quay: nhảy xuống thường
        if (v.State != WState.Down) { if (onTop && onTable == null) StartCoroutine(JumpDownRoutine()); yield break; }

        State = WState.Attacking;
        attackKind = 4;
        animSerial++;
        running = false;
        scripted = true;
        leanTilt = 0f;
        propFromHigh = !m.drop;              // rơi xuống người nằm trên bàn: bàn mất máu x3
        onTable = null;
        v.crushIncomingT = Time.time;

        // 2. Mốc của Đ: đầu Đ trong clip (-X) trùng đầu thật -> phải (+X) = -đầu
        Vector3 vpel = v.LyingPelvis();
        Vector3 head = v.LyingHeadDir(); head.y = 0f; head.Normalize();
        Quaternion Rv = Quaternion.LookRotation(Vector3.Cross(-head, Vector3.up));
        Vector3 vp0 = bm.SamplePelvis(1, 0f);
        Vector3 contact = vpel - Rv * new Vector3(vp0.x, 0f, vp0.z) * v.baked.Scale;   // điểm chạm (gốc clip)
        contact.y = v.FloorY;
        // 3. Mốc của P: hướng bay thật, nhưng không bay dọc thân Đ (lệch khỏi phương vuông góc tối đa Tune.DiveMaxSkew độ)
        Vector3 fly = Flat(contact - transform.position);
        if (fly.sqrMagnitude < 0.01f) fly = Flat(transform.forward) * (m.diveBack ? -1f : 1f);
        Vector3 perp = Vector3.Cross(head, Vector3.up);
        if (Vector3.Dot(perp, fly) < 0f) perp = -perp;
        Quaternion Rp = Quaternion.RotateTowards(Quaternion.LookRotation(perp), Quaternion.LookRotation(fly.normalized), Tune.DiveMaxSkew);

        var pa = DiveAnchor(ref divePAnchor, name + "_DiveP");
        var va = DiveAnchor(ref diveVAnchor, name + "_DiveV");
        pa.SetPositionAndRotation(contact, Rp);
        va.SetPositionAndRotation(contact, Rv);
        Vector3 aim = Flat(vpel);
        bool victimFloor = v.onFloor, victimApron = v.onApron;

        float frame = air ? LF : 0f, fps = bm.fps;
        if (m.runMax > 0f)   // u57: có chạy đà: vào giữa đoạn chạy cho khớp khoảng cách thật
        {
            float dist = fly.magnitude, bestE = 1e9f;
            for (int f = 0; f <= (int)m.runMax; f++)
            {
                float e = Mathf.Abs(-bm.SamplePelvis(0, f).z * baked.Scale - dist);
                if (e < bestE) { bestE = e; frame = f; }
            }
        }
        float holdF = m.runMax > 0f ? frame : LF;
        baked.Play(bm, 0, pa, air ? 0.2f : 0.15f);
        baked.frame = frame;
        baked.correction = baked.SnapPelvis - baked.BakedPelvisWorld();   // từ chỗ đứng thật...
        baked.correctionHold = holdF;                               // ...giữ nguyên tới lúc bật nhảy...
        baked.correctionEnd = Mathf.Max(holdF + 1f, m.bakedImpact - 1f);   // ...rồi nhập dần vào đường bay
        Vector3 roofC = baked.correction;
        if (roof) baked.correctionHold = 1e6f;   // từ nóc lồng: tự tính đường rơi bên dưới
        diveBm = bm;
        diving = true;
        onTop = false;
        Debug.Log("[Diving] " + displayName + ": " + m.name + " (cách " + fly.magnitude.ToString("0.0") + " m)");

        bool hit = false, launched = false, vPosed = false, vProne = v.prone;
        BakedMove pbm = null;                // u57: phản ứng của Đ nằm sấp (dùng chung cho mọi đòn drop)
        const float ProneHitF = 26f;
        Vector3 slide = Vector3.zero;        // Đ nhích khỏi chỗ cũ (dưới 1 m): dời mốc P theo dần sau khi chạm
        while (frame < m.bakedEnd)
        {
            aimedFlightT = Time.time;        // không kẹp vị trí theo khu vực
            frame += Time.deltaTime * fps * (roof && launched && !hit ? Tune.RoofDiveRate : 1f);
            if (!launched && frame >= LF) { launched = true; if (roof) LeaveRoof(); v.crushIncomingT = Time.time; Sfx.Whoosh(); }
            if (!hit && frame >= m.bakedImpact)
            {
                bool inZone = v.State == WState.Down && !v.scripted && Flat(v.LyingPelvis() - aim).magnitude <= Tune.CrushMissRadius;
                if (!inZone && roof) RoofDiveLanded();
                if (!inZone) { DiveMissed(m, victimFloor, victimApron); yield break; }
                hit = true;
                slide = Flat(v.LyingPelvis()) - aim;
                // Đ nằm ngửa: diễn phản ứng của clip. Đ nằm sấp: giữ nguyên tư thế sấp (chỉ giật người)
                if (m.drop && v.prone) { pbm = BakedMove.Load("DropElbowDropProne"); if (pbm != null) vp0 = pbm.SamplePelvis(1, 0f); }   // u57
                if (!v.prone || pbm != null)
                {
                    v.StopAllCoroutines();
                    v.whipped = false;
                    v.knockVel = Vector3.zero;
                    v.State = WState.Held; v.opponent = this;
                    v.scripted = true;
                    v.escapeMeter = 0f;
                    v.throwTilt = 0f;
                    Vector3 h2 = v.LyingHeadDir(); h2.y = 0f;
                    Quaternion r2 = h2.sqrMagnitude > 0.01f ? Quaternion.LookRotation(Vector3.Cross(-h2.normalized, Vector3.up)) : Rv;
                    Vector3 c2 = v.LyingPelvis() - r2 * new Vector3(vp0.x, 0f, vp0.z) * v.baked.Scale;
                    c2.y = v.FloorY;
                    va.SetPositionAndRotation(c2, r2);
                    v.baked.Play(pbm != null ? pbm : bm, 1, va, 0.08f);
                    vPosed = true;
                }
                v.Damage(m.damage * DamageMult * SpecMult * (roof ? Tune.RoofDiveMult : 1f));
                if (finishing) FinLand(v);   // u57: Special
                if (roof) RoofDiveLanded();
                v.hitPop = 1f;
                Sfx.Slam();
                CameraRig.Shake(m.shake);
                Crowd.Excite();
                Say(m.name.ToUpper() + "!");
                int hz = victimFloor ? 2 : victimApron ? 1 : 0;
                TableImpact(m, v, hz, v.LyingPelvis(), baked.BakedPelvisWorld());   // bàn vỡ đúng lúc chạm
            }
            baked.frame = frame;
            if (hit)
            {
                if (vPosed) v.baked.frame = pbm != null ? Mathf.Min(frame - m.bakedImpact + ProneHitF, pbm.frames - 1) : frame;
                // nhích theo Đ + hạ xuống khi bàn đã vỡ
                Vector3 step = Vector3.ClampMagnitude(slide, 4f * Time.deltaTime);
                slide -= step;
                float fy = v.FloorY;
                Vector3 p = pa.position + step; p.y = Mathf.MoveTowards(p.y, fy, 4f * Time.deltaTime); pa.position = p;
                Vector3 q = va.position; q.y = Mathf.MoveTowards(q.y, fy, 4f * Time.deltaTime); va.position = q;
            }
            if (roof && launched && !hit) RoofFlight(roofC, (frame - LF) / Mathf.Max(1f, m.bakedImpact - 1f - LF));
            // gốc nhân vật đi theo hông (camera, va chạm); độ cao = mặt sàn chỗ đáp
            Vector3 pel = baked.BakedPelvisWorld();
            if (hit && frame > m.bakedImpact + 8f)   // u57: lúc đứng dậy không lấn qua dây / rào
            {
                Vector3 inn = PlaceInZone(pel, victimFloor ? 2 : victimApron ? 1 : 0);
                Vector3 off = Flat(inn - pel);
                if (off.sqrMagnitude > 0.0004f) pa.position += Vector3.ClampMagnitude(off, 2f * Time.deltaTime);
            }
            transform.position = new Vector3(pel.x, roof && !hit ? Mathf.Max(pa.position.y, pel.y - bm.h0 * baked.Scale) : launched ? pa.position.y : transform.position.y, pel.z);
            yield return null;
        }

        // 4. Kết thúc: P đứng dậy nhìn Đ, Đ nằm lại
        if (victimFloor && !onFloor) { onApron = false; onFloor = true; selfOutT = Time.time; }
        else if (victimApron && !onFloor) onApron = true;
        else if (!victimFloor && !victimApron) { onApron = false; onFloor = false; }
        int zone = onFloor ? 2 : onApron ? 1 : 0;
        if (vPosed && v.State == WState.Held && v.opponent == this)
        {
            Vector3 vr = PlaceInZone(v.baked.BakedPelvisWorld(), zone);
            if (v.onTable != null && v.onTable.broken) v.onTable = null;
            if (v.onTable != null) vr.y = v.FloorY;
            Vector3 hd = v.baked.HeadDirFlat();
            v.transform.position = vr;
            if (hd.sqrMagnitude > 0.01f) v.transform.rotation = Quaternion.LookRotation(-hd);
            v.scripted = false;
            v.throwTilt = 0f;
            v.prone = pbm != null && vProne;
            v.lie = 1f;
            v.landedFromThrow = true;
            v.AnchorHips(vr);
            v.GoDown(m.downTime * (finishing ? 1.6f : 1f));
            v.baked.Stop(0.3f);
        }
        else if (v.State == WState.Down) v.stateTimer = Mathf.Max(v.stateTimer, m.downTime);
        if (zone == 1)   // u33 / u34: đòn trên apron làm tụt Thăng bằng
        {
            v.balance = v.HPPercent < Tune.ApronLowHpPct ? 0f : Mathf.Max(0f, v.balance - m.damage * DamageMult * Tune.ApronMoveBalanceMult);
            v.lastBalanceHitT = Time.time;
            if (v.balance <= 0.01f) { v.pendingPushOut = true; Say(v.displayName + " mất thăng bằng, lăn khỏi apron!"); }
        }
        Vector3 me = PlaceInZone(baked.BakedPelvisWorld(), zone);
        transform.position = me;
        Vector3 look = Flat(contact - me);
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
        EndDive(0.2f);
        if (State == WState.Attacking) State = WState.Idle;
    }

    void EndDive(float fade)
    {
        diving = false;
        diveBm = null;
        scripted = false;
        attackKind = 0;
        baked.correction = Vector3.zero;
        baked.Stop(fade);
    }

    // Đ đã lăn khỏi điểm rơi: P rơi xuống sàn trống, nằm lại (tiếp đất ngực úp thì nằm sấp)
    void DiveMissed(MoveDef m, bool victimFloor, bool victimApron)
    {
        propFromHigh = false;
        if (m.drop)   // u57: nhảy từ mặt sàn: hụt như dẫm / đập sàn hụt (choáng, không nằm lại)
        {
            transform.position = PlaceInZone(baked.BakedPelvisWorld(), onFloor ? 2 : onApron ? 1 : 0);
            EndDive(0.25f);
            CrushMissed(false, m.name);
            return;
        }
        if (victimFloor && !onFloor) { onApron = false; onFloor = true; selfOutT = Time.time; }
        else if (victimApron && !onFloor) onApron = true;
        else if (!victimFloor && !victimApron) { onApron = false; onFloor = false; }
        Vector3 hd = baked.HeadDirFlat();
        Vector3 p = PlaceInZone(baked.BakedPelvisWorld(), onFloor ? 2 : onApron ? 1 : 0);
        transform.position = p;
        if (hd.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(-hd);   // quy ước nằm: đầu = -forward
        prone = m.diveProne;
        landedFromThrow = true;
        AnchorHips(p);
        EndDive(0.25f);
        CrushMissed(true, m.name);
    }

    // An toàn: đang diễn clip mà bị đánh ngắt: thả hoạt ảnh, về đúng chỗ
    void TickDive()
    {
        if (!diving) return;
        if (State == WState.Attacking && scripted) return;
        if (MatchOver) return;
        Vector3 p = baked.BakedPelvisWorld();
        if (baked.Current == diveBm) { transform.position = PlaceInZone(p, onFloor ? 2 : onApron ? 1 : 0); baked.correction = Vector3.zero; baked.Stop(0.25f); }
        diving = false;
        diveBm = null;
    }
}
