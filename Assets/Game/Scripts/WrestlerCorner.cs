using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Ném đối thủ vào góc, nhảy từ apron xuống sàn, dò xương để biết đầu / chân khi nằm.
public partial class Wrestler
{
    [System.NonSerialized] public bool inCorner;
    float cornerRec, cornerFrame;
    BakedMove cornerBm;
    bool setupWalk, grappleWalk;
    Dictionary<string, Transform> boneCache;

    Transform FindBone(string n)
    {
        if (boneCache == null) boneCache = new Dictionary<string, Transform>();
        if (boneCache.TryGetValue(n, out var t) && t != null) return t;
        t = null;
        if (visual != null)
            foreach (var c in visual.GetComponentsInChildren<Transform>(true))
                if (c.name == n) { t = c; break; }
        boneCache[n] = t;
        return t;
    }

    // Vị trí hông thật (đang hiển thị) khi nằm, và hướng từ hông tới đầu
    public Vector3 LyingPelvis()
    {
        var p = FindBone("pelvis");
        Vector3 v = p != null ? p.position : transform.position;
        v.y = FloorY;
        return v;
    }

    public Vector3 LyingHeadDir()
    {
        var p = FindBone("pelvis");
        var h = FindBone("Head") ?? FindBone("neck_01");
        if (p != null && h != null)
        {
            Vector3 d = Flat(h.position - p.position);
            if (d.sqrMagnitude > 0.01f) return d.normalized;
        }
        Vector3 f = Flat(-transform.forward);
        return f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
    }

    public Vector3 LyingFeet()
    {
        var a = FindBone("foot_l"); var b = FindBone("foot_r");
        if (a != null && b != null) { Vector3 v = (a.position + b.position) * 0.5f; v.y = FloorY; return v; }
        return LyingPelvis() - LyingHeadDir() * 0.9f;
    }

    // ---------- Vật sát cột + bấm đúp hướng về cột: kéo Đ úp lưng vào góc ----------
    bool TryCornerWhip(Vector3 d)
    {
        var v = opponent;
        if (v == null || onApron || onFloor) return false;
        Vector3 vp = Flat(v.transform.position);
        Vector3 cp = new Vector3(Mathf.Sign(vp.x) * CornerD, 0f, Mathf.Sign(vp.z) * CornerD);
        Vector3 toC = cp - Flat(transform.position);
        if ((cp - vp).magnitude > 2.0f || Vector3.Dot(d, toC.normalized) < 0.6f) return false;
        StartCoroutine(CornerWhipRoutine(cp));
        return true;
    }

    IEnumerator CornerWhipRoutine(Vector3 cp)
    {
        var v = opponent;
        State = WState.Attacking;
        attackKind = 5;
        animSerial++;
        v.StopAllCoroutines();
        v.whipped = false;
        v.knockVel = Vector3.zero;
        v.State = WState.Stunned;
        v.scripted = true;
        v.stateTimer = 5f;
        Say("ÉP VÀO GÓC!");
        Sfx.Whoosh();
        Vector3 a = v.transform.position;
        Vector3 spot = cp * (3.82f / CornerD);
        spot.y = GroundY;
        Vector3 inward = Flat(-cp).normalized;
        v.transform.rotation = Quaternion.LookRotation(inward);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            v.transform.position = Vector3.Lerp(a, spot, t * t);
            yield return null;
        }
        v.transform.position = spot;
        v.Damage(4f * DamageMult);
        v.hitPop = 1f;
        Sfx.Hit();
        CameraRig.Shake(0.12f);
        v.EnterCorner(cp);
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    void EnterCorner(Vector3 cp)
    {
        inCorner = true;
        cornerRec = 0f;
        cornerFrame = 0f;
        scripted = true;
        State = WState.Stunned;
        stateTimer = 5f;
        cornerBm = baked != null ? BakedMove.Load("CornerSlump") : null;
        // hoạt ảnh: Đ (nhân vật 2) quay mặt ngược hướng gốc => gốc quay ra phía cột
        transform.rotation = Quaternion.LookRotation(Flat(cp).normalized);
        if (cornerBm != null) baked.Play(cornerBm, 1, transform, 0.2f);
    }

    void UpdateCorner(float dt)
    {
        stateTimer = Mathf.Max(stateTimer, 0.3f);
        if (CornerMoveLocked()) return;   // u34: đang chịu đòn góc đài (WrestlerFx.cs)
        if (cornerBm != null)
        {
            cornerFrame = (cornerFrame + dt * cornerBm.fps) % 24f;
            baked.frame = cornerFrame;
        }
        cornerRec += dt * (Tune.CornerRecBase + Stam10 * Tune.CornerRecPerStam10);   // u35: Sức bền về thang 1-10
        if (cornerRec >= 100f) ExitCorner(true);
    }

    public void ExitCorner(bool walkOut)
    {
        if (!inCorner) return;
        inCorner = false;
        scripted = false;
        if (baked != null && cornerBm != null) baked.Stop(0.3f);
        cornerBm = null;
        Vector3 inward = Flat(-transform.forward);
        if (inward.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(inward);
        if (walkOut)
        {
            transform.position += inward.normalized * 0.3f;
            State = WState.Idle;
            if (isPlayer) Say("Thoát khỏi góc!");
        }
    }

    // ---------- Trên apron, đối thủ ở sàn ngoài: A = nhảy xuống tấn công ----------
    bool TryApronDive()
    {
        var v = opponent;
        if (v == null || !onApron || !v.onFloor || CellSeparates(v)) return false;
        float dist = Flat(v.transform.position - transform.position).magnitude;
        if (dist > 3.5f) return false;
        if (v.State == WState.Down) { StartCoroutine(AimedRoutine(topDownMove ?? MoveDef.DvFrogSplash, true)); return true; }
        if (v.CanBeHit) { StartCoroutine(AimedRoutine(StandDive, false)); return true; }
        return false;
    }

    // ---------- Đ dựa góc + S: đặt Đ ngồi lên dây trên cùng, rồi A / Z / X ra đòn trên cao ----------
    [System.NonSerialized] public int[] cornerIdx;
    [System.NonSerialized] public MoveDef cornerTopMove;   // u39
    bool cornerHolding;
    int cornerBtn = -1;
    float legPhase;

    bool TryCornerSeat()
    {
        var v = opponent;
        if (v == null || !v.inCorner || !SameLevel || FlatDistance() > 1.7f || baked == null || v.baked == null) return false;
        var bm = BakedMove.Load("CornerSeat");
        if (bm == null) return false;
        StartCoroutine(CornerSeatRoutine(bm));
        return true;
    }

    IEnumerator CornerSeatRoutine(BakedMove bm)
    {
        var v = opponent;
        Vector3 spot = v.transform.position;
        Quaternion R = v.transform.rotation;          // gốc của Đ trong góc quay ra phía cột
        v.inCorner = false;
        v.cornerBm = null;
        v.StopAllCoroutines();
        v.State = WState.Held; v.opponent = this;
        v.scripted = true;
        v.escapeMeter = 0f;
        State = WState.Attacking;
        attackKind = 4;
        animSerial++;
        baked.Play(bm, 0, transform, 0.2f);
        v.baked.Play(bm, 1, transform, 0.2f);
        Vector3 myP = baked.SnapPelvis;
        transform.position = spot;
        transform.rotation = R;
        v.transform.position = spot;
        baked.correction = myP - baked.BakedPelvisWorld();
        baked.correctionEnd = 8f;
        Say("ĐẶT LÊN GÓC ĐÀI!");
        float fps = bm.fps, frame = 0f;
        while (frame < 21f) { frame += Time.deltaTime * fps; SetBakedFrame(v, frame); yield return null; }
        baked.correction = Vector3.zero;

        // giữ Đ trên góc, chờ nút
        cornerHolding = true;
        cornerBtn = -1;
        var cc = CornerCtr.Of(cornerTopMove ?? MoveDef.AllCornerTop[0]);   // u58: thanh đỏ counter mở ngay lúc giữ trên cột
        cornerCtrReq = false;
        if (cc != null) v.OpenCounter(this, CK_CORNER, cornerTopMove ?? MoveDef.AllCornerTop[0], Mathf.Max(Tune.CornerCounterMin, Tune.CornerTopDelay + cc.at / 30f));
        // u39: chỉ 1 đòn "Góc - trên cột" (hồ sơ cornerTop): giữ Tune.CornerTopDelay giây rồi tự ra đòn (bấm nút bất kỳ = ra ngay)
        float t = 0f;
        while (true)
        {
            float dt = Time.deltaTime;
            t += dt;
            SetBakedFrame(v, 21f + (t * fps) % 24f);
            v.escapeMeter = Mathf.Max(0f, v.escapeMeter - dt * 10f);
            if (t > Tune.CornerTopDelay && cornerBtn < 0) cornerBtn = 0;
            if ((cornerBtn >= 0 && (cc == null || t + cc.at / 30f >= Tune.CornerCounterMin)) || v.escapeMeter >= 100f || t > 7f || MatchOver) break;
            yield return null;
        }
        cornerHolding = false;
        int b = cornerBtn;
        cornerBtn = -1;
        if (b >= 0 && b < 3 && v.escapeMeter < 100f && !MatchOver)
        {
            var m = cornerTopMove ?? MoveDef.AllCornerTop[0];
            Debug.Log("[Góc đài] " + displayName + " -> " + m.name + " (trên cột)");
            if (BakedMove.Load(m.baked) != null) { yield return CornerTopRoutine(m, v); yield break; }
        }
        v.CloseCounter(this);
        // thả / Đ giãy thoát: Đ tuột xuống ngồi trong góc rồi ngã
        if (v.escapeMeter >= 100f) Say(v.displayName + " thoát khỏi góc!");
        FinishBaked(MoveDef.HipToss, v);
        State = WState.Idle;
    }

    // ---------- Vật Đ đang trên apron + bấm đúp hướng vào đài: kéo Đ qua dây vào trong ----------
    bool TryPullIntoRing(Vector3 d)
    {
        var v = opponent;
        if (v == null || !v.onApron || onApron || onFloor) return false;
        Vector3 p = Flat(v.transform.position);
        bool xs = Mathf.Abs(p.x) >= Mathf.Abs(p.z);
        Vector3 n = xs ? new Vector3(Mathf.Sign(p.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(p.z));
        if (Vector3.Dot(d, -n) < 0.5f) return false;
        StartCoroutine(PullIntoRingRoutine(Side(n, RingHalf - 1.1f, xs ? p.z : p.x)));
        return true;
    }

    IEnumerator PullIntoRingRoutine(Vector3 target)
    {
        var v = opponent;
        State = WState.Attacking;
        attackKind = 5;
        animSerial++;
        v.StopAllCoroutines();
        v.State = WState.BeingThrown;
        v.scripted = true;
        Say("KÉO VÀO TRONG ĐÀI!");
        Sfx.Whoosh();
        Vector3 a = v.transform.position;
        target.y = GroundY;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
        {
            Vector3 q = Vector3.Lerp(a, target, t);
            q.y = GroundY + Mathf.Sin(t * Mathf.PI) * 0.9f;     // bay qua dây trên cùng
            v.transform.position = q;
            v.throwTilt = Mathf.Lerp(0f, -80f, t);
            yield return null;
        }
        v.transform.position = target;
        v.throwTilt = 0f;
        v.onApron = false;
        v.scripted = false;
        v.landedFromThrow = true;
        v.Damage(5f * DamageMult);
        v.GoDown(1.4f);
        Sfx.Slam();
        CameraRig.Shake(0.15f);
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // ---------- Đang vật mà đi: hai chân cùng bước, thân trên vẫn giằng co ----------
    void GrappleLegs()
    {
        bool walking = (State == WState.Grappling && grappleWalk) ||
                       (State == WState.Grappled && opponent != null && opponent.State == WState.Grappling && opponent.grappleWalk);
        if (!walking) return;
        legPhase += Time.deltaTime * 9f;
        Vector3 ax = transform.right;
        for (int sd = -1; sd <= 1; sd += 2)
        {
            string s = sd < 0 ? "_l" : "_r";
            var th = FindBone("thigh" + s); var ca = FindBone("calf" + s);
            if (th == null || ca == null) continue;
            float ph = legPhase + (sd > 0 ? Mathf.PI : 0f);
            float swing = -Mathf.Sin(ph) * 24f, knee = Mathf.Max(0f, Mathf.Cos(ph)) * 34f;
            Quaternion caW = ca.rotation;
            th.rotation = Quaternion.AngleAxis(swing, ax) * th.rotation;
            ca.rotation = Quaternion.AngleAxis(swing + knee, ax) * caW;
        }
    }
}
