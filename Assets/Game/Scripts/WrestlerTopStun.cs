using System.Collections;
using UnityEngine;

// u58 (24/12/2026, batch 59): BỊ ĐÁNH LÚC CHUI QUA DÂY + CHOÁNG TRÊN CỘT (Blender\Fx: fx_ropes_stun_v2, fx_top_stun_v2, fx_top_recover_v1, fx_top_stun_fall_v1; export_new33.py).
public partial class Wrestler
{
    // ---------- 1. Bị đánh lúc chui qua dây ----------
    // Trước u58: TakeHit dừng coroutine giữa chừng nhưng hoạt ảnh SoloBaked vẫn "đang phát" (treo ở khung cuối, mốc đứng yên) -> nhân vật đứng đơ.
    //   Nay: (a) SoloBaked bị cắt ngang thì tự tắt (TickSolo: chui dây, lên / xuống apron, leo cột); (b) đang chui dây mà trúng đòn -> FxRopesStun, về đúng chỗ + đúng vùng cũ.
    BakedMove soloBm; float soloT = -9f;
    bool ropeOn; Vector3 ropeBack, ropeDir;
    bool RopeCrossing => ropeOn && Time.time - soloT < 0.15f;
    void TickSolo()
    {
        if (soloBm == null || Time.time - soloT < 0.12f) return;
        if (baked != null && baked.Current == soloBm) { baked.correction = Vector3.zero; baked.Stop(0.2f); }
        soloBm = null; ropeOn = false;
    }

    IEnumerator RopesStunRoutine()
    {
        var bm = BakedMove.Load("FxRopesStun");
        State = WState.Stunned; stateTimer = 3f;
        attackKind = 0; animSerial++;
        scripted = true; whipped = false; knockVel = Vector3.zero;
        Debug.Log("[Fx] " + displayName + " bị đánh lúc chui dây -> về chỗ cũ");
        Quaternion R = Quaternion.LookRotation(ropeDir);
        if (bm != null)
        {
            soloBm = null;
            // clip: hướng đang đi = +Y, về chỗ cũ sau lưng. ropeOn vẫn bật: bị đánh tiếp thì diễn lại, vẫn về đúng chỗ đó
            yield return FxPlay(bm, R, 0f, 0f, true, ropeBack, 0f, bm.frames - 1, 1f, f => { soloT = Time.time; return false; }, true);
        }
        ropeOn = false;
        transform.SetPositionAndRotation(ropeBack, R);
        scripted = false;
        stateTimer = 0f;
        if (State == WState.Stunned) State = WState.Idle;
    }

    // ---------- 2. Choáng trên cột ----------
    [System.NonSerialized] public bool topStun;
    [System.NonSerialized] public int topStunId;       // đổi mỗi lần bị choáng (AI quyết định 1 lần)
    float topF; Transform topAnchor;
    public bool TopStunned => topStun && State == WState.Stunned;
    bool OnPost => onTable == null && (State == WState.OnTop || TopStunned);
    Vector3 PostTop => new Vector3(topCorner.x * (4.02f / CornerD), GroundY + 1.23f, topCorner.z * (4.02f / CornerD));

    // Đang đứng / ngồi choáng trên cột mà trúng đòn. down = hết Thăng bằng
    void TopReact(bool down)
    {
        StopAllCoroutines();
        DropHeld(true);
        topStun = false; diving = false; diveTurnUntil = -99f; attackKind = 0; animSerial++;
        scripted = true; whipped = false; knockVel = Vector3.zero;
        hitPop = 1f;
        StartCoroutine(down ? TopFallRoutine() : TopStunRoutine());
    }

    void PlayPost(BakedMove bm, float f, float fade)
    {
        var a = DiveAnchor(ref topAnchor, name + "_TopAnchor");
        Vector3 c = topCorner * (3.82f / CornerD); c.y = GroundY;
        a.SetPositionAndRotation(c, Quaternion.LookRotation(Flat(topCorner)));     // chung gốc với CornerSeat và mọi đòn trên cột
        baked.Play(bm, 1, a, fade);
        baked.frame = f;
        fxBm = bm; fxTickT = Time.time;
    }

    IEnumerator TopStunRoutine()
    {
        var bm = BakedMove.Load("FxTopStun");
        if (bm == null || baked == null) { onTop = false; scripted = false; GoDown(1.2f); yield break; }
        topStun = true; topStunId++;
        State = WState.Stunned; stateTimer = 5f;
        transform.position = PostTop;
        Say(displayName + " choáng trên cột!");
        PlayPost(bm, 7f, 0.1f);
        topF = 7f;
        for (float t = 0f; t < Tune.TopStunTime || topF < 27f; t += Time.deltaTime)
        {
            fxTickT = Time.time;
            stateTimer = 5f;
            topF += Time.deltaTime * bm.fps;
            if (topF > 51f) topF -= 24f;
            baked.frame = topF;
            if (MatchOver) yield break;
            yield return null;
        }
        topStun = false;
        State = WState.Climbing;
        var rb = BakedMove.Load("FxTopRecover");
        if (rb != null)
        {
            PlayPost(rb, 0f, 0.15f);
            for (float f = 0f; f < rb.frames - 1; f += Time.deltaTime * rb.fps) { fxTickT = Time.time; baked.frame = f; yield return null; }
        }
        fxBm = null;
        baked.Stop(0.15f);
        transform.SetPositionAndRotation(PostTop, Quaternion.LookRotation(Flat(-topCorner)));
        onTop = true;
        State = WState.OnTop;
    }

    // Hết Thăng bằng: ngã sấp vào trong đài. Gốc clip = chỗ người đánh, cột cách 1 m phía trước -> căn theo hông của người trên cột
    IEnumerator TopFallRoutine()
    {
        var bm = BakedMove.Load("FxTopStunFall");
        onTop = false;
        if (bm == null || baked == null) { scripted = false; GoDown(1.2f); yield break; }
        State = WState.Climbing;                 // đang rơi: không bị đánh / bị vật
        Say(displayName + " ngã từ góc đài!");
        Quaternion R = Quaternion.LookRotation(Flat(topCorner));
        Vector3 p9 = bm.SamplePelvis(1, 9f) * baked.Scale;
        Vector3 anc = Flat(PostTop) - R * new Vector3(p9.x, 0f, p9.z); anc.y = GroundY;
        var a = DiveAnchor(ref topAnchor, name + "_TopAnchor");
        a.SetPositionAndRotation(anc, R);
        baked.Play(bm, 1, a, 0.12f);
        fxBm = bm;
        bool land = false;
        float mult = lastAttacker != null ? lastAttacker.DamageMult : 1f;
        for (float f = 9f; f < bm.frames - 1; f += Time.deltaTime * bm.fps)
        {
            fxTickT = Time.time;
            baked.frame = f;
            Vector3 pw = baked.BakedPelvisWorld();
            transform.position = new Vector3(pw.x, Mathf.Max(GroundY, pw.y - bm.h0 * baked.Scale), pw.z);
            if (!land && f >= 59f) { land = true; Damage(Tune.TopFallDmg * mult); balance = 0f; Sfx.Slam(); CameraRig.Shake(0.4f); Crowd.Excite(); }
            yield return null;
        }
        LandFromFx(bm, 0, true, 2f);
    }

    // Kết thúc một hoạt ảnh rơi: nằm lại đúng chỗ, đúng vùng (0 trong đài, 1 apron, 2 sàn ngoài)
    void LandFromFx(BakedMove bm, int zone, bool face, float down)
    {
        fxBm = null;
        onApron = zone == 1; onFloor = zone == 2;
        if (zone != 2) { onRoof = false; outCell = false; }
        Vector3 hd = baked.HeadDirFlat(), e = PlaceInZone(baked.BakedPelvisWorld(), zone);
        transform.position = e;
        if (hd.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(-hd);
        prone = face; lie = 1f; landedFromThrow = true;
        scripted = false; throwTilt = 0f; knockVel = Vector3.zero; attackKind = 0;
        AnchorHips(e);
        GoDown(down);
        baked.correction = Vector3.zero;
        if (baked.Current == bm) baked.Stop(0.3f);
    }

    // P đứng dưới (trong đài) bấm S lúc Đ choáng trên cột = ra ngay đòn "Góc - trên cột" của P
    public bool TryTopStunMove()
    {
        var v = opponent;
        if (MatchOver || !IsFree || v == null || !v.TopStunned || onFloor || onApron || heldProp != null || baked == null || v.baked == null) return false;
        if (Flat(v.transform.position - transform.position).magnitude > Tune.TopStunReach) return false;
        var m = cornerTopMove ?? MoveDef.AllCornerTop[0];
        if (BakedMove.Load(m.baked) == null) return false;
        StartCoroutine(TopStunMoveRoutine(m, v));
        return true;
    }

    IEnumerator TopStunMoveRoutine(MoveDef m, Wrestler v)
    {
        float f = v.topF;
        v.StopAllCoroutines();
        v.topStun = false; v.onTop = false; v.fxBm = null;
        v.State = WState.Held; v.opponent = this;
        v.scripted = true; v.escapeMeter = 0f; v.knockVel = Vector3.zero;
        State = WState.Attacking; attackKind = 12; animSerial++;
        running = false; scripted = true; knockVel = Vector3.zero;
        Debug.Log("[Góc đài] " + displayName + " -> " + m.name + " (đối thủ choáng trên cột)");
        Vector3 c = v.topCorner * (3.82f / CornerD); c.y = GroundY;
        Quaternion R = Quaternion.LookRotation(Flat(v.topCorner));
        Vector3 s0 = BakedMove.Load(m.baked).SamplePelvis(0, 0f) * baked.Scale, from = transform.position, spot = c + R * new Vector3(s0.x, 0f, s0.z);
        Quaternion q0 = transform.rotation;
        var cc = CornerCtr.Of(m);
        float need = Mathf.Max(0.2f, (27f - f) / 30f);
        if (cc != null) need = Mathf.Max(need, Tune.CornerCounterMin - cc.at / 30f);
        cornerCtrReq = false;
        if (cc != null) v.OpenCounter(this, CK_CORNER, m, need + cc.at / 30f);
        for (float t = 0f; t < need || f < 27f; t += Time.deltaTime)
        {
            if (v.State != WState.Held || State != WState.Attacking) { scripted = false; StandLockAbort(v); yield break; }
            float k = Mathf.SmoothStep(0f, 1f, t / 0.2f);
            transform.SetPositionAndRotation(Vector3.Lerp(from, spot, k), Quaternion.Slerp(q0, R, k));
            f += Time.deltaTime * 30f; if (f > 51f) f -= 24f;
            v.baked.frame = f;
            yield return null;
        }
        attackKind = 4;
        scripted = false;
        transform.SetPositionAndRotation(c, R);
        v.transform.position = c;
        yield return CornerTopRoutine(m, v);
    }

    // Big / Running strike vào người trên cột: chỉ người ra đòn diễn clip, Đ choáng hoặc ngã theo Thăng bằng
    IEnumerator BigVsPost(MoveDef m, BakedMove bm, Wrestler v)
    {
        State = WState.Attacking; attackKind = 4; animSerial++;
        running = false;
        Vector3 d = Flat(v.transform.position - transform.position);
        Quaternion R = d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d) : transform.rotation;
        float sc = baked.Scale, dist = d.magnitude, best = 1e9f, f = 0f;
        Vector3 vp0 = bm.SamplePelvis(1, 0f) * sc;
        for (int k = 0; k < (int)m.bakedImpact - 1; k++)
        {
            float e = Mathf.Abs(vp0.z - bm.SamplePelvis(0, k).z * sc - dist);
            if (e < best) { best = e; f = k; }
        }
        Vector3 anc = Flat(v.transform.position) - R * new Vector3(vp0.x, 0f, vp0.z); anc.y = FloorY;
        baked.Play(bm, 0, transform, 0.12f);
        transform.SetPositionAndRotation(anc, R);
        bool hit = false;
        for (; f < m.bakedEnd; f += Time.deltaTime * bm.fps)
        {
            baked.frame = f;
            if (!hit && f >= m.bakedImpact)
            {
                hit = true;
                if (v.OnPost)
                {
                    float dmg = m.damage * DamageMult * SpecMult;
                    v.lastAttacker = this; v.lastAttackedT = Time.time;
                    v.Damage(dmg);
                    v.balance = Mathf.Max(0f, v.balance - dmg * BalanceLossPerDmg * Tune.BigStrikeBalanceMult);
                    v.lastBalanceHitT = Time.time;
                    if (finishing) { v.balance = 0f; FinLand(v); }
                    Sfx.Hit(); Sfx.Slam();
                    CameraRig.Shake(m.shake);
                    Say(m.name.ToUpper() + "!");
                    v.TopReact(v.balance <= 0.01f);
                }
                else Sfx.Whoosh();
            }
            yield return null;
        }
        FinishBakedSolo(m);
    }
}
