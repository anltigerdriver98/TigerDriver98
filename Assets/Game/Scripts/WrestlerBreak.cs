using UnityEngine;

// u37 (15/12): trận nhiều người (>= 3 người) - PHÁ THẾ.
// Người đang khoá / vật / đè bị người thứ 3 đánh trúng thì huỷ thế đó và thả người bị giữ (không tính fall).
// Thêm "canh gác": người bị giữ mà người giữ không còn giữ nữa (bị vật, bị đánh...) thì tự thoát sau Tune.HoldOrphanTime giây.
// Trận 1 đấu 1 không đổi.
public partial class Wrestler
{
    float holdOrphanT;
    [System.NonSerialized] public float selfOutT = -99f;   // u39: lần cuối TỰ ra sàn ngoài (bước qua dây, nhảy từ apron)

    static bool IsHeldState(WState s) => s == WState.Held || s == WState.Grappled || s == WState.GroundHeld || s == WState.Pinned;
    bool IsHolderState => State == WState.Setup || State == WState.Grappling || State == WState.Attacking || State == WState.GroundGrab || State == WState.Pinning;
    static bool MultiMatch => MatchManager.Instance != null && MatchManager.Instance.Multi;

    // Trận nhiều người: người đang đè / cầm đầu-chân / khoá nằm sàn cũng bị đánh được (để phá thế)
    bool BreakableHolder => MultiMatch && (State == WState.Pinning || State == WState.GroundGrab);

    // ----- u41: ROPE BREAK: người bị đè / khoá chạm dây (đầu, tay, chân hoặc hông ra sát dây) -----
    static readonly HumanBodyBones[] RopeBones = { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
    public bool TouchingRopes()
    {
        if (!MatchRules.RopeBreak || onFloor || onApron) return false;
        float lim = Tune.RopeBreakEdge;
        bool Out(Vector3 p) => Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) >= lim;
        if (animator != null && animator.isHuman)
        {
            foreach (var b in RopeBones)
            {
                var t = animator.GetBoneTransform(b);
                if (t != null && Out(t.position)) return true;
            }
            return false;
        }
        return Out(transform.position);
    }

    // Gọi trong TakeHit, TRƯỚC khi dừng coroutine
    void BreakHoldOnHit()
    {
        if (!MultiMatch) return;
        var v = opponent;
        if (v == null || v == this || v.opponent != this || !IsHeldState(v.State) || !IsHolderState) return;
        Debug.Log("[Phá thế] " + displayName + " bị đánh trúng lúc " + State + " -> thả " + v.displayName + " (" + v.State + "), không tính fall");
        Say("PHÁ THẾ!");
        submitting = false;
        if (baked != null && baked.Current != null)
        {
            int zone = onFloor ? 2 : onApron ? 1 : 0;
            AnchorHips(PlaceInZone(baked.BakedPelvisWorld(), zone));
            baked.correction = Vector3.zero;
            baked.Stop(0.25f);
        }
        v.ReleaseFromHold();
    }

    // Thả người đang bị giữ: đang đứng giữ nhau thì loạng choạng; đang bị nhấc / nằm thì nằm tại chỗ hoạt ảnh
    public void ReleaseFromHold()
    {
        StopAllCoroutines();
        bool bakedOn = baked != null && baked.Current != null;
        int zone = onFloor ? 2 : onApron ? 1 : 0;
        scripted = false;
        throwTilt = 0f;
        whipped = false;
        knockVel = Vector3.zero;
        escapeMeter = 0f;
        if (State == WState.Grappled)
        {
            // vòng giữ trước / sau (đứng): chỉ buông ra
            if (bakedOn) { AnchorHips(PlaceInZone(baked.BakedPelvisWorld(), zone)); baked.correction = Vector3.zero; baked.Stop(0.25f); }
            State = WState.Stunned;
            stateTimer = 0.4f;
            return;
        }
        Vector3 p = bakedOn ? baked.BakedPelvisWorld() : transform.position;
        Vector3 r = PlaceInZone(p, zone);
        if (bakedOn)
        {
            Vector3 hd = baked.HeadDirFlat();
            transform.position = r;
            if (hd.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(-hd);
            baked.correction = Vector3.zero;
            baked.Stop(0.3f);
        }
        prone = false;
        lie = 1f;
        landedFromThrow = true;
        AnchorHips(r);
        GoDown(Tune.HoldBreakDownTime);
    }

    // ----- u39: phá thế bằng S (vật) -----
    // Người này đang giữ ai đó (khoá / đè / cầm đầu-chân / vật)?
    public bool IsHoldingSomeone
    {
        get
        {
            var v = opponent;
            return Alive && IsHolderState && v != null && v != this && v.opponent == this && IsHeldState(v.State);
        }
    }

    // Người đang giữ ai đó, gần mình nhất (trong r mét), không phải đồng đội, không phải người đang giữ mình
    public Wrestler HolderNear(float r)
    {
        var mm = MatchManager.Instance;
        if (mm == null) return null;
        Wrestler best = null; float bd = r;
        foreach (var c in mm.Fighters)
        {
            if (c == null || c == this || !c.IsHoldingSomeone || IsAlly(c) || c.opponent == this) continue;
            if (c.onFloor != onFloor || c.onApron != onApron || CellSeparates(c)) continue;
            float d = Flat(c.transform.position - transform.position).magnitude;
            if (d < bd) { bd = d; best = c; }
        }
        return best;
    }

    // ----- u58: phá thế bằng cú dẫm (A), dẫm vào AI trong hai người cũng được -----
    // Người đang đè / khoá / cầm đầu-chân mà w đang dính vào (w là người giữ hoặc người bị giữ); null = w không dính thế nằm sàn nào
    static Wrestler HoldOwner(Wrestler w)
    {
        if (w == null) return null;
        var h = w.IsHoldingSomeone ? w : IsHeldState(w.State) && w.opponent != null && w.opponent.IsHoldingSomeone && w.opponent.opponent == w ? w.opponent : null;
        if (h == null || h.State == WState.Grappling || h.State == WState.Setup) return null;
        return h.State == WState.Pinning || h.State == WState.GroundGrab || h.submitting ? h : null;
    }

    bool TryBreakStomp()
    {
        if (!MultiMatch || !IsFree || MatchOver || heldProp != null) return false;
        Wrestler best = null; float bd = 1.9f;
        foreach (var c in MatchManager.Instance.Fighters)
        {
            if (c == null || c == this || !c.Alive) continue;
            var h = HoldOwner(c);
            if (h == null || h == this || h.opponent == this || IsAlly(h) || c.onFloor != onFloor || c.onApron != onApron || CellSeparates(c)) continue;
            float d = Flat(c.LyingPelvis() - transform.position).magnitude;
            if (c == h) d -= 0.05f;                 // ngang nhau thì dẫm người đang đè / khoá
            if (IsAlly(c)) d += 0.4f;               // đồng đội đang bị giữ: ưu tiên dẫm đối phương
            if (c == opponent) d -= 0.4f;           // đang nhắm ai thì dẫm người đó
            if (d < bd) { bd = d; best = c; }
        }
        if (best == null) return false;
        // đang nhắm một người khác đứng ngay trước mặt thì đánh người đó như thường
        if (opponent != null && opponent != best && HoldOwner(opponent) == null && opponent.CanBeHit && OpponentInReach(Tune.StrikeRange, 60f)) return false;
        StartCoroutine(StompRoutine(best));
        return true;
    }

    // Bấm S cạnh người đang đè / khoá (trận >= 3 người) = xô ngã người đó, huỷ thế
    public bool TryBreakByGrab()
    {
        if (!MultiMatch || !IsFree || MatchOver) return false;
        var h = HolderNear(Tune.GrabBreakRange);
        if (h == null) return false;
        Vector3 d = Flat(h.transform.position - transform.position);
        if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d.normalized);
        Debug.Log("[Phá thế] " + displayName + " bấm S xô " + h.displayName + " (đang giữ " + h.opponent.displayName + ")");
        Sfx.Hit();
        h.lastAttacker = this;
        h.lastAttackedT = Time.time;
        h.TakeHit(2f * DamageMult, d.sqrMagnitude > 0.001f ? d.normalized : transform.forward, false);   // TakeHit -> BreakHoldOnHit thả người bị giữ
        return true;
    }

    // Canh gác (gọi trong Update): người giữ không còn giữ mình thì tự thoát
    void TickHoldWatchdog(float dt)
    {
        if (!MultiMatch || MatchOver || !IsHeldState(State) || fxBm != null) { holdOrphanT = 0f; return; }
        var h = opponent;
        bool held = h != null && h != this && h.opponent == this && h.IsHolderState;
        holdOrphanT = held ? 0f : holdOrphanT + dt;
        if (holdOrphanT < Tune.HoldOrphanTime) return;
        holdOrphanT = 0f;
        Debug.Log("[Phá thế] " + displayName + " (" + State + "): người giữ " + (h != null ? h.displayName + " đang " + h.State : "không có") + " -> tự thoát");
        ReleaseFromHold();
    }
}
