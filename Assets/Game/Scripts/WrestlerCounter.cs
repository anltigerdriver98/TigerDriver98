using System.Collections;
using UnityEngine;

// Hệ thống COUNTER: thanh Hồi phục hiện vùng đỏ + chấm vàng. Bấm nút bất kỳ lúc chấm trong vùng đỏ = phản thành công.
// Độ rộng vùng đỏ = base + 0.03·(Skill thủ − Skill công), kẹp [0.05, 0.60].
public enum CounterType { Block, Dodge, Reversal, MoveCounter, Pin }

public partial class Wrestler
{
    public const int CK_STRIKE = 0, CK_GRAPPLE = 1, CK_RUN = 2, CK_CORNER = 3;   // 3 = u58: đòn góc / đòn trên cột (WrestlerCornerCounter.cs)
    const float AiCounterRate = 0.45f;   // AI: tần suất thử phản (sau này = độ khó)
    // Trọng số các loại counter. CHỈ dùng MOVE_COUNTER (đòn phản đòn): các loại cũ (block/dodge/reversal/pin) = 0.
    // Đòn nào bị phản bằng đòn nào: xem cột counter trong MoveSettings.txt. Muốn bật lại loại cũ thì đổi về 40/20/20/15/5.
    public static float WBlock = 0f, WDodge = 0f, WReversal = 0f, WMoveCounter = 15f, WPin = 0f;

    [System.NonSerialized] public bool cwActive;
    int cwKind;
    Wrestler cwFrom;
    MoveDef cwMove;
    bool cwSingle, cwPending;
    float cwDot, cwDir = 1f, cwSpeed, cwCenter, cwLock, cwAiT, cwPrePress = -9f, cwT;
    float blockBoostT;
    CounterType bigCounterType;
    WrestlerAI aiComp;

    public float CounterDot => cwDot;
    public float CounterCenter => cwCenter;
    public float CounterWidth => cwActive ? CounterChance() : 0f;
    public bool CounterLocked => cwLock > 0f;
    bool AIControlled => !isPlayer && aiComp != null && aiComp.enabled;

    // Người ra đòn mở cửa sổ counter cho đối thủ. sweepTime > 0: chấm chạy 1 lượt trong khoảng đó; = 0: chạy qua lại liên tục.
    public void OpenCounter(Wrestler from, int kind, MoveDef m, float sweepTime)
    {
        if (MatchOver || from == null) return;
        if (!AnyCounterType(kind, m)) return;   // không có loại phản nào hợp lệ: không hiện thanh counter
        cwActive = true; cwKind = kind; cwFrom = from; cwMove = m;
        cwPending = false;
        cwSingle = sweepTime > 0f;
        cwDot = 0f; cwDir = 1f; cwT = 0f;
        cwSpeed = cwSingle ? 1f / Mathf.Max(0.08f, sweepTime) : 1.7f;
        float w = CounterChance();
        cwCenter = Random.Range(w * 0.5f, 1f - w * 0.5f);
        cwAiT = cwSingle ? Random.Range(0f, sweepTime) : Random.Range(0.3f, 0.9f);
        aiComp = GetComponent<WrestlerAI>();
        // bấm ngay trước khi cửa sổ mở (đòn đánh rất nhanh): tính như gieo xúc xắc theo độ rộng vùng đỏ
        if (cwSingle && isPlayer && Time.time - cwPrePress < 0.2f && cwLock <= 0f)
        {
            cwPrePress = -9f;
            if (Random.value < w) cwPending = true; else cwLock = 0.3f;
        }
    }

    static bool AnyCounterType(int kind, MoveDef m)
    {
        if (kind == CK_CORNER) return CornerCtr.Of(m) != null;
        if (kind == CK_GRAPPLE)
        {
            var cm = MoveDef.CounterMovesFor(m);
            return WBlock + WDodge + WReversal + WPin > 0f || (WMoveCounter > 0f && cm != null && cm.Length > 0);
        }
        return WBlock + WDodge + WReversal > 0f;   // đòn đánh / big attack: không có MOVE_COUNTER, PIN
    }

    public void CloseCounter(Wrestler from)
    {
        if (cwFrom != from) return;
        cwActive = false; cwFrom = null; cwPending = false;
    }

    float CounterChance()
    {
        if (cwFrom == null) return 0f;
        float b;
        if (cwKind == CK_STRIKE) b = 0.25f;
        else if (cwKind == CK_RUN) b = 0.30f;
        else b = cwFrom.State == WState.Setup ? 0.15f + 0.25f * Mathf.Clamp01(escapeMeter / 100f) : 0.20f;
        // W3D.V1.1: vùng đỏ = A x (Skill người phòng thủ / 50) x C ; C = 0.5 khi đối thủ ra đòn tủ ; không trừ Skill người tấn công
        float ease = ((cwKind == CK_GRAPPLE || cwKind == CK_CORNER) && cwMove != null) ? cwMove.counterEase : 1f;
        float c = b * ease * (skill / 50f) + (blockBoostT > 0f ? 0.10f : 0f);
        if (cwFrom.finishing) c *= 0.5f;
        return Mathf.Clamp(c, 0.04f, 0.70f);
    }

    void TickCounter(float dt)
    {
        TickFinisher(dt);
        if (blockBoostT > 0f) blockBoostT -= dt;
        if (cwLock > 0f) cwLock -= dt;
        if (!cwActive) { cwPending = false; return; }
        bool valid = cwFrom != null && !MatchOver
            && (cwKind == CK_STRIKE ? (CanBeHit && !inCorner) : State == WState.Held || (cwKind == CK_CORNER && inCorner && State == WState.Stunned));
        if (!valid) { cwActive = false; cwFrom = null; cwPending = false; return; }
        if (cwPending) { cwPending = false; ResolveCounter(); return; }
        cwT += dt;
        if (cwSingle && cwT > 1f / cwSpeed + 0.3f) { cwActive = false; cwFrom = null; return; }   // người ra đòn bị ngắt giữa chừng

        cwDot += cwDir * cwSpeed * dt;
        if (cwSingle) cwDot = Mathf.Min(cwDot, 1f);
        else if (cwDot > 1f) { cwDot = 1f; cwDir = -1f; }
        else if (cwDot < 0f) { cwDot = 0f; cwDir = 1f; }

        if (AIControlled)
        {
            cwAiT -= dt;
            if (cwAiT <= 0f)
            {
                cwAiT = cwSingle ? 99f : 1f;   // giữ thế: thử lại mỗi giây
                if (Random.value < AiCounterRate && Random.value < CounterChance()) ResolveCounter();
            }
        }
    }

    // Gọi khi bấm nút bất kỳ. true = nút đã được dùng cho counter (không làm việc khác).
    bool CounterPress()
    {
        if (!cwActive) { cwPrePress = Time.time; return false; }
        if (!isPlayer && AIControlled) return false;
        if (cwLock > 0f || cwPending) return cwKind != CK_GRAPPLE;
        float w = CounterChance();
        if (Mathf.Abs(cwDot - cwCenter) <= w * 0.5f) { ResolveCounter(); return true; }
        cwLock = 0.3f;
        if (isPlayer) Sfx.Whoosh();
        return cwKind != CK_GRAPPLE;
    }

    void ResolveCounter()
    {
        var a = cwFrom;
        int kind = cwKind;
        MoveDef mv = cwMove;
        cwActive = false; cwFrom = null; cwPending = false;
        if (a == null) return;
        if (kind == CK_CORNER) { a.cornerCtrReq = true; Crowd.Excite(); AddFinisher(FinGainCounter); Say(displayName + " PHẢN ĐÒN!"); return; }   // u58
        bool grapple = kind == CK_GRAPPLE;
        MoveDef[] cm = grapple ? MoveDef.CounterMovesFor(mv) : null;

        // trọng số: BLOCK 40, DODGE 20, REVERSAL 20, MOVE_COUNTER 15, PIN 5 (chỉ loại hợp lệ)
        bool boosted = blockBoostT > 0f;
        float wB = boosted ? WBlock * 0.25f : WBlock, wD = WDodge, wR = WReversal;
        float wM = cm != null && cm.Length > 0 ? WMoveCounter : 0f;
        float wP = grapple ? WPin : 0f;
        if (!grapple) wM = 0f;
        if (wB + wD + wR + wM + wP <= 0f) return;
        if (boosted) { wD *= 1.5f; wR *= 1.5f; wM *= 1.5f; wP *= 1.5f; }
        float r = Random.value * (wB + wD + wR + wM + wP);
        CounterType t;
        if (r < wB) t = CounterType.Block;
        else if ((r -= wB) < wD) t = CounterType.Dodge;
        else if ((r -= wD) < wR) t = CounterType.Reversal;
        else if ((r -= wR) < wM) t = CounterType.MoveCounter;
        else t = CounterType.Pin;

        Crowd.Excite();
        AddFinisher(FinGainCounter);   // counter thành công nạp thanh Finisher
        if (kind == CK_RUN) { a.bigCounterType = t; a.bigCounterReq = true; return; }
        if (kind == CK_STRIKE) { StrikeCounter(a, t); return; }
        StartCoroutine(GrappleCounterRoutine(a, t, cm, mv));
    }

    // ----- Phản đòn đánh (đấm, đá, big attack) -----
    void StrikeCounter(Wrestler a, CounterType t)
    {
        a.StopAllCoroutines();
        a.attackKind = 0;
        a.kickT = -1f;
        a.animSerial++;
        a.State = WState.Stunned;
        a.stateTimer = 0.4f;
        StopAllCoroutines();
        scripted = false;
        attackKind = 0;
        Vector3 d = Flat(a.transform.position - transform.position);
        if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
        switch (t)
        {
            case CounterType.Block:
                blockBoostT = 4f;
                a.stateTimer = 0.35f;
                a.knockVel = -a.transform.forward * 1.2f;
                StartCoroutine(GuardRoutine(0.45f));
                Sfx.Hit();
                Say(displayName + " ĐỠ ĐÒN!");
                break;
            case CounterType.Dodge:
                Vector3 side = Vector3.Cross(Vector3.up, d.sqrMagnitude > 0.001f ? d.normalized : transform.forward) * (Random.value < 0.5f ? 1f : -1f);
                knockVel = side * 4.5f;
                State = WState.Idle;
                a.stateTimer = 0.6f;
                a.knockVel = a.transform.forward * 1.5f;   // hụt đòn, chúi người tới
                Sfx.Whoosh();
                Say(displayName + " NÉ ĐÒN!");
                break;
            default:
                StartCoroutine(ReversalStrike(a));
                break;
        }
    }

    IEnumerator GuardRoutine(float time)
    {
        State = WState.Attacking;
        attackKind = 7;   // giơ tay đỡ
        animSerial++;
        yield return new WaitForSeconds(time);
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    IEnumerator ReversalStrike(Wrestler a)
    {
        State = WState.Attacking;
        attackKind = 1;
        combo = 2;
        animSerial++;
        Say(displayName + " PHẢN CÔNG!");
        yield return new WaitForSeconds(0.15f);
        if (a != null && a.CanBeHit)
        {
            a.TakeStrike(Random.Range(8f, 11f) * DamageMult, transform.forward, false, true);   // đợt 2 - D: chỉ ngã khi hết Thăng bằng (cũ: 50% ngã)
            Sfx.Hit();
            CameraRig.Shake(0.15f);
        }
        yield return new WaitForSeconds(0.3f);
        attackKind = 0;
        combo = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // ----- Phản đòn vật: tua nhanh về thế ôm cơ bản rồi xử lý -----
    IEnumerator GrappleCounterRoutine(Wrestler a, CounterType t, MoveDef[] cm, MoveDef hitBy)
    {
        opponent = a; a.opponent = this;   // trận nhiều người: cặp đang đấu với nhau
        a.StopAllCoroutines();
        a.holdMove = null;
        a.executeQueued = false;
        a.setupWalk = false;
        a.State = WState.Attacking;
        a.attackKind = 4;
        State = WState.Held;
        string label = t == CounterType.Block ? " CHẶN ĐÒN!" : t == CounterType.Dodge ? " THOÁT ĐÒN!"
                     : t == CounterType.Reversal ? " ĐẢO THẾ!" : t == CounterType.Pin ? " LĂN NGƯỜI ĐÈ!" : " PHẢN ĐÒN!";
        Say(displayName + label);
        Sfx.Hit();

        // u52: có clip chuyển giao (Blender ctr_*) thì đi thẳng từ thế đang bị sang thế phản
        if (t == CounterType.MoveCounter && a.baked != null && baked != null && PickCounterClip(hitBy, cm, out var link, out var cmv))
        {
            yield return CounterClipRoutine(a, link, cmv);
            yield break;
        }

        if (a.baked != null && a.baked.Active && baked != null)
        {
            a.baked.walk = 0f;
            baked.dangle = 0f;
            float f0 = a.baked.frame;
            float dur = Mathf.Clamp(f0 / 30f * 0.5f, 0.12f, 0.35f);
            for (float k = 0f; k < 1f; k += Time.deltaTime / dur)
            {
                float f = Mathf.Lerp(f0, 0f, k);
                a.baked.frame = f;
                baked.frame = f;
                yield return null;
            }
            a.baked.Stop(0.15f);
            baked.Stop(0.15f);
        }

        // thế ôm cơ bản: đứng đối mặt trước người ra đòn
        scripted = false;
        throwTilt = 0f;
        a.leanTilt = 0f;
        a.attackKind = 0;
        Vector3 p = a.transform.position + a.transform.forward * 0.85f;
        p.y = FloorY;
        transform.position = p;
        transform.rotation = Quaternion.LookRotation(-a.transform.forward);
        knockVel = Vector3.zero;
        a.knockVel = Vector3.zero;

        switch (t)
        {
            case CounterType.Block:
                blockBoostT = 4f;
                a.State = WState.Grappling;
                a.stateTimer = 3f;
                a.grappleRear = false;
                State = WState.Grappled;
                escapeMeter = 0f;
                break;
            case CounterType.Dodge:
                State = WState.Idle;
                knockVel = a.transform.forward * 2f;
                a.State = WState.Stunned;
                a.stateTimer = 0.7f;
                a.knockVel = -a.transform.forward * 1.5f;
                break;
            case CounterType.Reversal:
                a.State = WState.Idle;
                BeginGrapple();   // giành thế ôm
                yield break;
            case CounterType.MoveCounter:
                var m = cm[Random.Range(0, cm.Length)];
                a.State = WState.Grappled;
                a.escapeMeter = 0f;
                State = WState.Grappling;
                grappleRear = false;
                Say(displayName + " phản đòn: " + m.name);
                yield return RunMove(m);
                break;
            default:   // Pin: lăn người đè (roll-up)
                a.State = WState.Idle;
                a.GoDown(1f);
                State = WState.Idle;
                StartPin();
                break;
        }
    }
}
