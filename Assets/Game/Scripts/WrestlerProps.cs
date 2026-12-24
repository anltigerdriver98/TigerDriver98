using System.Collections;
using UnityEngine;

// u36 (15/12/2026): đô vật dùng ĐỒ VẬT (xem Props.cs).
//   X + Z: nhặt / thả ghế, khiêng / đặt bàn.  A (S+A, chạy+A) khi cầm ghế: vung ghế (DQ bật = thua fall).
//   Z sát bàn: trèo lên bàn (cái gì gần hơn thì leo cái đó: bàn hay mép đài).
//   Trên bàn: đi chậm, đi ra mép = nhảy xuống, A = đá người đứng dưới / nhảy đè người nằm, Z = xuống.
//   Đang vật Đ sát bàn + đúp mũi tên về phía bàn = đặt Đ nằm lên bàn.  S cạnh người đứng trên bàn = kéo chân.
public partial class Wrestler
{
    [System.NonSerialized] public Prop heldProp;      // đồ đang cầm
    [System.NonSerialized] public Prop onTable;       // đang đứng / nằm trên bàn này
    float propAnimT = 1f;                              // 0 = đồ còn ở chỗ cũ, 1 = đã trong tay (nhặt / đặt)
    Vector3 propFromPos; Quaternion propFromRot;
    float chairSwingT;                                 // 0..1 trong lúc vung ghế (0 = không vung)
    bool tableWalk;
    float tableEdgeT, aimedFlightT = -99f;
    bool propFromHigh;                                 // đòn vừa rồi là nhảy từ trên cao (bàn mất máu x3)
    PropHoldIK propIK;

    public Animator BodyAnimator => animator;
    public bool HoldingProp => heldProp != null;
    // u42: HoldingChair = đang cầm VŨ KHÍ bất kỳ (ghế gập, kendo, búa, nắp thùng) - giữ tên cũ cho AI / nút bấm
    public bool HoldingChair => heldProp != null && heldProp.IsWeapon;
    public bool HoldingTable => heldProp != null && heldProp.Throwable;    // bàn gỗ / bàn kính: ném qua dây được (u37)
    public bool HoldingCarry => heldProp != null && heldProp.Carryable;    // khiêng (bàn, thùng rác)
    public float HeldWeaponRange => heldProp != null && heldProp.Weapon != null ? heldProp.Weapon.Range : PropSettings.ChairRange;
    public bool OnTableTop => onTable != null && State == WState.OnTop;
    bool InAimedFlight => Time.time - aimedFlightT < 0.1f;
    int MyZone => onRoof ? 3 : onFloor ? 2 : onApron ? 1 : 0;
    public int ZoneNow => MyZone;   // u37
    float CarryMult => heldProp == null ? 1f : heldProp.kind == PropKind.TrashCan ? PropSettings.TrashCarrySpeed : heldProp.Carryable ? PropSettings.TableCarrySpeed : PropSettings.ChairCarrySpeed;

    void HintProp(string s) { if (isPlayer) MatchManager.Popup(s); }

    // ---------- mỗi khung (gọi từ Update) ----------
    void TickProps()
    {
        TickFlyingTable();   // u37: bàn đang bay (ném qua dây)
        // trên bàn: đứng = OnTop (xem HandleTableTop)
        if (onTable != null)
        {
            if (onTable.broken || onTable.holder != null) onTable = null;
            else if (State == WState.Idle || State == WState.Moving) State = WState.OnTop;
        }
        // đang cầm đồ mà bị đánh / bị vật / ngã ... thì rơi đồ
        if (heldProp != null)
        {
            // chỉ giữ đồ khi đứng / đi, đang nhặt / vung (attackKind 9, 10) hoặc đang chuyển khu (attackKind 0)
            bool ok = State == WState.Idle || State == WState.Moving || (State == WState.Attacking && (attackKind == 0 || attackKind == 9 || attackKind == 10 || attackKind == 12));
            if (!ok || heldProp.broken) DropHeld(true);
            else if (HoldingCarry) running = false;
        }
    }

    // ---------- X + Z ----------
    public void PressInteract()
    {
        if (MatchOver) return;
        if (heldProp != null)
        {
            if (IsFree) StartCoroutine(PutDownRoutine());
            return;
        }
        if (!IsFree) return;
        var p = PropManager.NearestPickup(this, MyZone);
        if (p == null) { HintProp("Không có đồ vật ở gần (X+Z để nhặt)"); return; }
        StartCoroutine(PickUpRoutine(p));
    }

    IEnumerator PickUpRoutine(Prop p)
    {
        State = WState.Attacking;
        attackKind = 10;
        animSerial++;
        running = false;
        Vector3 to = Flat((p.Carryable ? p.ClampTop(transform.position, 0.1f) : p.transform.position) - transform.position);
        if (to.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(to);
        if (p.Carryable)
        {
            // khiêng bàn: đứng sát cạnh dài, mặt quay vào bàn
            Vector3 n = p.OutDir(transform.position);
            transform.rotation = Quaternion.LookRotation(-Flat(n).normalized);
        }
        propFromPos = p.transform.position; propFromRot = p.transform.rotation;
        p.SetHeld(this);
        heldProp = p;
        if (propIK == null) { propIK = gameObject.AddComponent<PropHoldIK>(); propIK.w = this; }
        propAnimT = 0f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Tune.PropPickTime)
        {
            propAnimT = t;
            if (heldProp != p) yield break;
            yield return null;
        }
        propAnimT = 1f;
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
        Debug.Log("[Đồ vật] " + displayName + (p.Carryable ? " khiêng " : " cầm ") + p.DisplayName);
        HintProp(p.Carryable ? "Khiêng " + p.DisplayName + " · X+Z: đặt xuống" : "Cầm " + p.DisplayName + " · A: vung · X+Z: thả");
    }

    IEnumerator PutDownRoutine()
    {
        var p = heldProp;
        State = WState.Attacking;
        attackKind = 10;
        animSerial++;
        running = false;
        GroundPose(p, false, out Vector3 gp, out Quaternion gr, out int z);
        propFromPos = gp; propFromRot = gr;
        for (float t = 1f; t > 0f; t -= Time.deltaTime / Tune.PropPickTime)
        {
            propAnimT = t;
            if (heldProp != p) yield break;
            yield return null;
        }
        heldProp = null;
        propAnimT = 1f;
        p.Release(gp, gr, z, 0f);
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
        Debug.Log("[Đồ vật] " + displayName + (p.Carryable ? " đặt " : " thả ") + p.DisplayName);
    }

    // Tư thế đồ khi nằm dưới sàn (đặt xuống / bị rơi)
    void GroundPose(Prop p, bool dropped, out Vector3 pos, out Quaternion rot, out int z)
    {
        z = MyZone;
        if (p.kind == PropKind.TrashCan)
        {
            // u42: thùng rác đặt nằm ngang trước mặt, trục dài song song vai
            Vector3 fw = Flat(transform.forward).sqrMagnitude > 0.01f ? Flat(transform.forward).normalized : Vector3.forward;
            pos = PlaceInZone(transform.position + fw * (dropped ? 0.6f : 0.8f), z);
            if (z == 1) { z = 2; pos = PlaceInZone(pos, 2); }
            pos.y = z == 0 ? GroundY : 0f;
            rot = Quaternion.LookRotation(fw);
            return;
        }
        if (p.IsTable)
        {
            Vector3 want = transform.position + Flat(transform.forward) * (dropped ? 0.6f : 1.0f);
            if (z == 0)
            {
                // u37: đặt bàn trong đài: trước mặt, cạnh dài vắt ngang (song song vai)
                pos = PropManager.RingSpot(want);
                rot = Quaternion.LookRotation(Flat(transform.forward).sqrMagnitude > 0.01f ? Flat(transform.forward).normalized : Vector3.forward);
                return;
            }
            z = 2;
            pos = PropManager.LaneSnap(want, onFloor && outCell);
            rot = PropManager.LaneRot(want);
            return;
        }
        Vector3 c = transform.position + Flat(transform.forward) * (dropped ? 0.4f : 0.6f);
        c = PlaceInZone(c, z);
        float yaw = transform.eulerAngles.y + (dropped ? Random.Range(-60f, 60f) : 0f);
        if (p.kind != PropKind.Chair)
        {
            // u42: kendo / búa / nắp thùng: nằm dưới sàn
            Quaternion y = Quaternion.Euler(0f, yaw, 0f);
            rot = PropManager.RestRot(p.kind, y * Vector3.forward, y * Vector3.forward);
            c.y += PropManager.RestLift(p.kind);
            pos = c;
            return;
        }
        if (dropped)
        {
            rot = Quaternion.Euler(-88f, yaw, 0f);   // ghế đổ nằm ngửa
            c.y += 0.04f;                            // u42: ghế gập dày ~8 cm
        }
        else rot = Quaternion.Euler(0f, yaw, 0f);
        pos = c;
    }

    // Làm rơi đồ đang cầm (bị đánh, bị vật...)
    public void DropHeld(bool knocked)
    {
        var p = heldProp;
        if (p == null) return;
        heldProp = null;
        propAnimT = 1f;
        chairSwingT = 0f;
        if (p.broken) { p.holder = null; return; }
        GroundPose(p, knocked, out Vector3 gp, out Quaternion gr, out int z);
        p.Release(gp, gr, z, knocked ? 0.3f : 0f);
        if (knocked) Debug.Log("[Đồ vật] " + displayName + " làm rơi " + p.DisplayName);
    }

    // Vị trí / hướng của đồ đang cầm (PropHoldIK gọi mỗi khung)
    public void HeldPropPose(out Vector3 pos, out Quaternion rot)
    {
        var p = heldProp;
        if (tableThrowHold) { pos = tableThrowPos; rot = tableThrowRot; return; }   // u37: đang ném bàn qua dây
        Quaternion R = transform.rotation;
        float hs = bodyScale.y;
        if (p.Carryable)
        {
            // khiêng ngang trước bụng, cạnh dài vắt ngang người (bàn: mặt bàn cao ~1 m; thùng rác: tâm thùng cao ~1 m)
            float lift = p.kind == PropKind.TrashCan ? 0.26f : p.Height;
            pos = transform.position + R * new Vector3(0f, 1.0f * hs - lift, 0.25f + p.HalfWid);
            rot = R;
        }
        else if (WeaponPose(p, out pos, out rot)) { }   // u42: theo đường đi vũ khí trong hoạt ảnh Blender
        else
        {
            // cầm 2 góc trên lưng ghế; khi vung: đưa qua đầu rồi đập xuống trước mặt
            Vector3 pivot; float ang;
            ChairSwingKeys(chairSwingT, out pivot, out ang);
            Quaternion cr = R * Quaternion.AngleAxis(ang, Vector3.right);
            pos = transform.position + R * new Vector3(pivot.x, pivot.y * hs, pivot.z) - cr * Prop.ChairHandleMid;
            rot = cr;
        }
        if (propAnimT < 1f)
        {
            float k = Mathf.SmoothStep(0f, 1f, propAnimT);
            pos = Vector3.Lerp(propFromPos, pos, k);
            rot = Quaternion.Slerp(propFromRot, rot, k);
        }
    }

    static readonly float[] SwT = { 0f, 0.45f, 0.62f, 1f };
    static readonly Vector3[] SwP = { new Vector3(0f, 1.15f, 0.42f), new Vector3(0f, 1.95f, 0.05f), new Vector3(0f, 1.2f, 0.62f), new Vector3(0f, 1.15f, 0.42f) };
    static readonly float[] SwA = { 0f, 150f, 280f, 360f };   // góc lật ghế quanh 2 tay (đi qua đỉnh đầu)

    static void ChairSwingKeys(float t, out Vector3 pivot, out float ang)
    {
        if (t <= 0f) { pivot = SwP[0]; ang = 0f; return; }
        int i = 0;
        while (i < SwT.Length - 2 && t > SwT[i + 1]) i++;
        float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SwT[i], SwT[i + 1], t));
        pivot = Vector3.Lerp(SwP[i], SwP[i + 1], s);
        ang = Mathf.Lerp(SwA[i], SwA[i + 1], s);
    }

    // ---------- u42: vung vũ khí bằng hoạt ảnh Blender (WpnChair / WpnKendo / WpnHammer / WpnLid) ----------
    // Chỉ phát phần người vung; vũ khí đi theo đường đi trong Blender (Resources/Props/Wpn*_Track.txt), 2 tay bám chỗ cầm (PropHoldIK).
    // Tới khung trúng: ai trong tầm trước mặt thì dính đòn bằng phản ứng có sẵn (búa: ngã). Thiếu file thì dùng kiểu vung ghế cũ (u36).
    BakedMove swingBm;          // đang vung bằng hoạt ảnh này (null = không)
    WeaponTrack swingTrack;

    // Vị trí / hướng vũ khí: đang vung = theo khung hoạt ảnh; đứng / đi = khung đầu của hoạt ảnh (tư thế cầm sẵn)
    bool WeaponPose(Prop p, out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero; rot = Quaternion.identity;
        var def = p.Weapon;
        if (def == null) return false;
        var tr = WeaponTrack.Load(def.anim);
        var bm = BakedMove.Load(def.anim);
        if (tr == null || bm == null) return false;
        if (swingBm == bm && fxBm == bm && fxAnchor != null)
        {
            tr.Sample(fxFrame, out Vector3 tp, out Quaternion tq);
            float sc = baked != null ? baked.Scale : 1f;
            pos = fxAnchor.position + fxAnchor.rotation * (tp * sc);
            rot = fxAnchor.rotation * tq;
            return true;
        }
        Quaternion R = transform.rotation;
        float hs = bodyScale.y;
        Vector3 p0 = bm.SamplePelvis(0, 0f);
        Vector3 anchor = transform.position - R * new Vector3(p0.x * hs, 0f, p0.z * hs);
        pos = anchor + R * (tr.pos[0] * hs);
        rot = R * tr.rot[0];
        return true;
    }

    bool TryChairSwing()
    {
        if (!HoldingChair || !IsFree || MatchOver) return false;
        var def = heldProp.Weapon;
        var bm = def != null ? BakedMove.Load(def.anim) : null;
        var tr = def != null ? WeaponTrack.Load(def.anim) : null;
        if (bm != null && tr != null && baked != null) StartCoroutine(WeaponSwingRoutine(def, bm, tr));
        else StartCoroutine(ChairSwingRoutine());
        return true;
    }

    IEnumerator WeaponSwingRoutine(WeaponDef def, BakedMove bm, WeaponTrack tr)
    {
        var p = heldProp;
        State = WState.Attacking;
        attackKind = 9;
        animSerial++;
        running = false;
        TurnToTarget(Tune.StrikeSnapDeg * 1.5f);
        Sfx.Whoosh();
        swingBm = bm; swingTrack = tr;
        bool hit = false;
        float last = Mathf.Min(bm.frames, tr.Frames) - 1;
        float spd = def.Speed / Mathf.Max(0.3f, TimeMult);
        yield return FxPlay(bm, transform.rotation, 0f, 0f, false, Vector3.zero, 0f, last, spd, f =>
        {
            if (State != WState.Attacking || heldProp != p) return true;
            if (!hit && f >= tr.hitFrame) { hit = true; WeaponImpact(def); }
            return false;
        }, true);
        swingBm = null; swingTrack = null;
        if (fxAborted) yield break;
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // Vung ghế kiểu cũ (u36) - chỉ dùng khi thiếu file hoạt ảnh
    IEnumerator ChairSwingRoutine()
    {
        var p = heldProp;
        State = WState.Attacking;
        attackKind = 9;
        animSerial++;
        running = false;
        TurnToTarget(Tune.StrikeSnapDeg * 1.5f);
        float total = Tune.ChairSwingTime * TimeMult, impact = total * SwT[2];
        float turnRate = Tune.StrikeTurnBase + Tune.StrikeTurnPerSpeed * speed;
        bool done = false;
        Sfx.Whoosh();
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            if (State != WState.Attacking || heldProp != p) { chairSwingT = 0f; yield break; }
            chairSwingT = t / total;
            if (t < impact) TurnToTarget(turnRate * Time.deltaTime);
            if (!done && t >= impact) { done = true; WeaponImpact(p.Weapon ?? WeaponDef.Chair); }
            yield return null;
        }
        chairSwingT = 0f;
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    void WeaponImpact(WeaponDef def)
    {
        var o = opponent;
        if (o == null || !o.Alive || o.onFloor != onFloor || CellSeparates(o) || o.scripted) { Sfx.Whoosh(); return; }
        bool down = o.State == WState.Down;
        Vector3 aim = down ? o.LyingPelvis() : o.transform.position;
        Vector3 d = Flat(aim - transform.position);
        float range = def.Range + (down ? 0.3f : 0f);
        if (d.magnitude > range || Vector3.Angle(transform.forward, d) > 75f || !(down || o.CanBeHit))
        {
            Sfx.Whoosh();
            Debug.Log("[Miss] " + displayName + " vung " + def.name + " hụt " + o.displayName);
            return;
        }
        float dmg = def.Damage * DamageMult;
        if (down)
        {
            dmg *= 0.8f;
            if (o.onTable != null) { o.Damage(dmg * (1f + PropSettings.BonusFor(o.onTable))); o.onTable.Damage(dmg, def.name + " đập người nằm trên bàn"); }
            else o.Damage(dmg);
            o.hitPop = 1f;
        }
        else
        {
            bool behind = Vector3.Angle(o.transform.forward, Flat(transform.position - o.transform.position)) > 110f;
            o.balance = def.Knockdown ? 0f : Mathf.Max(0f, o.balance - def.Balance);   // búa: trúng là ngã
            o.TakeStrike(dmg, transform.forward, behind, false);
        }
        o.lastAttacker = this; o.lastAttackedT = Time.time;
        Sfx.Slam();
        CameraRig.Shake(def.Knockdown ? 0.45f : 0.3f);
        Crowd.Excite();
        Say(def.kind == PropKind.Chair ? "GHẾ!!" : def.kind == PropKind.Kendo ? "KENDO!" : def.kind == PropKind.Hammer ? "BÚA TẠ!!" : "NẮP THÙNG!");
        Debug.Log("[Đồ vật] " + displayName + " đập " + def.name + " trúng " + o.displayName + " (-" + dmg.ToString("0") + " máu)");
        if (MatchRules.DQ && MatchManager.Instance != null) MatchManager.Instance.Disqualify(this, o);   // DQ áp dụng mọi vũ khí
    }

    // AI: trên apron nhảy xuống đối thủ ở sàn ngoài (kể cả người nằm trên bàn)
    public bool PressSDive() { return !MatchOver && IsFree && heldProp == null && TryApronDive(); }

    // ---------- Trèo lên bàn (Z) ----------
    // Gọi từ TryTransition khi đứng dưới sàn. Trả về true nếu bàn gần hơn mép đài.
    bool TryClimbTable(Vector3 p, float ringDist)
    {
        var tb = PropManager.NearestTable(p, Tune.TableClimbRange, null, MyZone);   // u37: chỉ bàn cùng khu
        if (tb == null) return false;
        float d = tb.EdgeDist(p);
        if (d > ringDist && ringDist <= 0.9f) return false;   // mép đài gần hơn (và với tới): leo lên apron
        if (heldProp != null) { HintProp("Thả đồ xuống trước (X+Z)"); return true; }
        StartCoroutine(ClimbTableRoutine(tb));
        return true;
    }

    IEnumerator ClimbTableRoutine(Prop tb)
    {
        State = WState.Climbing;
        animSerial++;
        scripted = true;
        running = false;
        Vector3 a = transform.position;
        Vector3 b = tb.ClampTop(a, 0.3f);
        Vector3 to = Flat(b - a);
        if (to.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(to);
        Debug.Log("[Bàn] " + displayName + " trèo lên bàn");
        for (float t = 0f; t < 1f; t += Time.deltaTime / Tune.TableClimbTime)
        {
            if (tb.broken || tb.holder != null) break;
            float k = Mathf.SmoothStep(0f, 1f, t);
            Vector3 q = Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, t)));
            q.y = Mathf.Lerp(a.y, tb.TopY, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.7f, t))) + Mathf.Sin(k * Mathf.PI) * 0.1f;
            transform.position = q;
            yield return null;
        }
        scripted = false;
        if (tb.broken || tb.holder != null) { State = WState.Idle; yield break; }
        transform.position = new Vector3(b.x, tb.TopY, b.z);
        onTable = tb;
        State = WState.OnTop;
        tableEdgeT = 0f;
        Crowd.Excite();
        if (isPlayer) Say("Trên bàn! (A: đánh · Z: xuống · đi ra mép: nhảy xuống)");
    }

    // Đứng trên bàn: đi chậm trong mặt bàn, đi ra mép thì nhảy xuống
    void HandleTableTop(float dt)
    {
        Vector3 dir = new Vector3(moveInput.x, 0f, moveInput.y);
        tableWalk = false;
        if (dir.sqrMagnitude > 0.09f && !MatchOver)
        {
            dir.Normalize();
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 10f);
            Vector3 next = transform.position + dir * moveSpeed * Tune.TableWalkMult * dt;
            if (onTable.InsideTop(next, 0.15f)) { transform.position = next; tableWalk = true; tableEdgeT = 0f; }
            else
            {
                tableEdgeT += dt;
                if (tableEdgeT > 0.25f) { tableEdgeT = 0f; StartCoroutine(TableJumpDownRoutine(dir)); }
            }
            return;
        }
        tableEdgeT = 0f;
        if (opponent != null)
        {
            Vector3 to = Flat(opponent.transform.position - transform.position);
            if (to.sqrMagnitude > 0.05f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), dt * 6f);
        }
    }

    // Nhảy / bước xuống khỏi bàn theo hướng dir (không có hướng: ra mép gần nhất)
    IEnumerator TableJumpDownRoutine(Vector3 dir)
    {
        var tb = onTable;
        if (tb == null) yield break;
        if (dir.sqrMagnitude < 0.09f) dir = tb.OutDir(transform.position);
        dir = Flat(dir).normalized;
        State = WState.Climbing;
        animSerial++;
        scripted = true;
        Vector3 a = transform.position;
        int tz = tb.zone == 0 ? 0 : 2;   // u37: bàn trong đài thì nhảy xuống thảm đài
        Vector3 b = PlaceInZone(a + dir * 1.0f, tz);
        // ra khỏi chân bàn
        for (int i = 0; i < 3 && tb.EdgeDist(b) < 0.3f; i++) b = PlaceInZone(b + dir * 0.4f, tz);
        onTable = null;
        transform.rotation = Quaternion.LookRotation(dir);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            Vector3 q = Vector3.Lerp(a, b, t);
            q.y = Mathf.Lerp(a.y, b.y, t * t) + Mathf.Sin(t * Mathf.PI) * 0.25f;
            transform.position = q;
            yield return null;
        }
        transform.position = b;
        scripted = false;
        State = WState.Idle;
        Sfx.Slam();
    }

    // A trên bàn: đá người đứng sát dưới bàn / nhảy đè người nằm / nhảy tới người đứng xa
    bool TableTopAttack()
    {
        var v = opponent;
        if (v == null || !v.Alive) { StartCoroutine(TableJumpDownRoutine(transform.forward)); return true; }
        float dist = Flat(v.transform.position - transform.position).magnitude;
        if (v.State == WState.Down && !v.scripted && Flat(v.LyingPelvis() - transform.position).magnitude < Tune.TableDiveRange)
        {
            StartCoroutine(AimedRoutine(topDownMove ?? MoveDef.DvFrogSplash, true));
            return true;
        }
        if (v.CanBeHit && v.onTable == null && v.ZoneNow == onTable.zone && dist < Tune.TableKickRange)
        {
            StartCoroutine(Strike(true));   // đá từ trên bàn (Thăng bằng Đ tụt thêm: xem Strike)
            return true;
        }
        if (v.CanBeHit && v.onTable == null && v.ZoneNow == onTable.zone && v.State != WState.OnTop && dist < Tune.TableDiveRange)
        {
            StartCoroutine(AimedRoutine(StandDive, false));
            return true;
        }
        if (v.CanBeHit && v.onTable == onTable && dist < Tune.TableKickRange)
        {
            StartCoroutine(Strike(false));   // cùng đứng trên bàn: đấm
            return true;
        }
        StartCoroutine(TableJumpDownRoutine(transform.forward));
        return true;
    }

    // ---------- Ngã khỏi bàn ----------
    // Đang đứng trên bàn bị đánh hết Thăng bằng / bị kéo chân
    void FallOffTable(Vector3 dir, string why)
    {
        var tb = onTable;
        onTable = null;
        if (tb == null) return;
        knockVel = Flat(dir).sqrMagnitude > 0.01f ? Flat(dir).normalized * 3.5f : tb.OutDir(transform.position) * 3.5f;
        Say(displayName + " ngã khỏi bàn!");
        Debug.Log("[Bàn] " + displayName + " ngã khỏi bàn (" + why + ")");
        tb.Damage(PropSettings.TableFallDmg, displayName + " ngã khỏi bàn");
    }

    // Bàn sập: ai đang ở trên thì rơi xuống sàn
    public void OnTableBroken()
    {
        onTable = null;
        knockVel = Vector3.zero;
        switch (State)
        {
            case WState.OnTop: case WState.Idle: case WState.Moving: case WState.Stunned: case WState.Attacking:
                StopAllCoroutines();
                scripted = false;
                attackKind = 0;
                Damage(5f);
                hitPop = 1f;
                balance = 0f;
                GoDown(1.4f);
                break;
            case WState.Down:
                stateTimer += 0.8f;
                hitPop = 1f;
                break;
        }
    }

    // ---------- S cạnh người đứng trên bàn: kéo chân ----------
    bool TryPullFromTable()
    {
        var v = opponent;
        if (v == null || v.onTable == null || v.State != WState.OnTop || onTable != null || MyZone != v.onTable.zone) return false;
        if (FlatDistance() > Tune.TablePullRange) return false;
        StartCoroutine(PullFromTableRoutine(v));
        return true;
    }

    IEnumerator PullFromTableRoutine(Wrestler v)
    {
        State = WState.Attacking;
        attackKind = 3;
        animSerial++;
        AutoFace();
        Sfx.Whoosh();
        yield return new WaitForSeconds(0.25f);
        if (v.State == WState.OnTop && v.onTable != null && FlatDistance() < Tune.TablePullRange + 0.4f)
        {
            Say("KÉO CHÂN!");
            v.StopAllCoroutines();
            v.FallOffTable(Flat(transform.position - v.transform.position), "bị kéo chân");
            v.Damage(PropSettings.TablePullDmg);
            v.hitPop = 1f;
            v.balance = 0f;
            v.GoDown(1.4f);
            Sfx.Slam();
            CameraRig.Shake(0.2f);
        }
        yield return new WaitForSeconds(0.3f);
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // ---------- Đang vật + đúp mũi tên về phía bàn: đặt Đ nằm lên bàn ----------
    bool TryPlaceOnTable(Vector3 d)
    {
        var v = opponent;
        if (v == null || onApron || v.ZoneNow != MyZone || onTable != null) return false;   // u37: cả trong đài
        var tb = PropManager.NearestTable(v.transform.position, Tune.TablePlaceRange, null, MyZone);
        if (tb == null) tb = PropManager.NearestTable(transform.position, Tune.TablePlaceRange, null, MyZone);
        if (tb == null) return false;
        Vector3 to = Flat(tb.ClampTop(v.transform.position, 0.3f) - transform.position);
        if (to.sqrMagnitude > 0.01f && Vector3.Dot(to.normalized, d) < 0.3f) return false;   // bấm đúp không hướng về bàn
        if (TryThrowTableClip(tb)) return true;   // u52: ném lên bàn (hoạt ảnh Blender)
        StartCoroutine(PlaceOnTableRoutine(tb));
        return true;
    }

    IEnumerator PlaceOnTableRoutine(Prop tb)
    {
        var v = opponent;
        State = WState.Attacking;
        attackKind = 4;
        animSerial++;
        v.StopAllCoroutines();
        v.State = WState.BeingThrown;
        v.scripted = true;
        v.whipped = false;
        v.knockVel = Vector3.zero;
        Vector3 center = tb.ClampTop(tb.transform.position, 0f);   // giữa mặt bàn
        Vector3 axis = tb.transform.right;                           // trục dài của bàn
        if (Vector3.Dot(axis, Flat(v.transform.position - center)) < 0f) axis = -axis;
        Vector3 face = Flat(center - transform.position);
        if (face.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(face);
        Say("ĐẶT LÊN BÀN!");
        Debug.Log("[Bàn] " + displayName + " đặt " + v.displayName + " nằm lên bàn");
        Sfx.Whoosh();
        Vector3 a = v.transform.position;
        Vector3 b = center + axis * 0.35f;   // chân Đ về phía người đặt, lưng nằm dọc bàn
        b.y = tb.TopY;
        Quaternion r0 = v.transform.rotation, r1 = Quaternion.LookRotation(axis);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Tune.TablePlaceTime)
        {
            if (tb.broken) break;
            float k = Mathf.SmoothStep(0f, 1f, t);
            Vector3 q = Vector3.Lerp(a, b, k);
            q.y = Mathf.Lerp(a.y, b.y, k) + Mathf.Sin(t * Mathf.PI) * 1.1f;
            v.transform.position = q;
            v.transform.rotation = Quaternion.Slerp(r0, r1, k);
            v.throwTilt = Mathf.Lerp(0f, -80f, k);
            yield return null;
        }
        v.scripted = false;
        v.throwTilt = 0f;
        if (!tb.broken)
        {
            v.onTable = tb;
            v.transform.position = b;
            v.transform.rotation = r1;
            v.AnchorHips(center);
        }
        v.lie = 1f;
        v.landedFromThrow = true;
        v.prone = false;
        v.Damage(3f * DamageMult);
        v.hitPop = 1f;
        v.GoDown(Tune.TablePlaceDown);
        Sfx.Slam();
        CameraRig.Shake(0.15f);
        yield return new WaitForSeconds(0.25f);
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // AI: đang vật sát bàn thì đặt Đ lên bàn
    public bool AiPlaceOnTable()
    {
        if (State != WState.Grappling || opponent == null || onApron) return false;
        var tb = PropManager.NearestTable(opponent.transform.position, Tune.TablePlaceRange, null, MyZone);
        if (tb == null) return false;
        Vector3 to = Flat(tb.ClampTop(opponent.transform.position, 0.3f) - transform.position);
        return to.sqrMagnitude > 0.01f && TryPlaceOnTable(to.normalized);
    }

    // ---------- Đòn tiếp đất trên bàn (gọi trong FinishBaked) ----------
    // Đ đang nằm trên bàn, hoặc bị quật rơi trúng bàn: Đ mất thêm máu, bàn mất máu (hết thì sập).
    [System.NonSerialized] public Prop throwTable;   // u41: đòn "Ném ra" nhắm trúng bàn ngoài đài -> bàn vỡ luôn
    void TableImpact(MoveDef m, Wrestler v, int vz, Vector3 vp, Vector3 ap)
    {
        if (onRoof) { propFromHigh = false; throwTable = null; v.onTable = null; if (!m.drop) RoofImpact(v, vp); return; }   // u56; u58: đập xuống mái -> võng / vỡ
        bool high = propFromHigh;
        propFromHigh = false;
        var smashTb = throwTable;
        throwTable = null;
        var tb = smashTb != null && vz == 2 ? smashTb : v.onTable;
        if (tb == null && vz != 1) tb = PropManager.TableAt(vp, 0.15f, vz);   // u37: cả bàn trong đài
        if (tb == null || tb.broken) { v.onTable = null; return; }
        float dmg = m.damage * DamageMult;
        if (smashTb != null && tb == smashTb)
        {
            v.Damage(dmg * PropSettings.BonusFor(tb));
            v.onTable = null;
            Say("XUYÊN QUA BÀN!");
            if (tb.kind == PropKind.CommentaryTable) { tb.Damage(dmg * PropSettings.TableHighMult, "ném người ra ngoài trúng bàn bình luận"); return; }   // u42: bàn bình luận nhiều máu
            Debug.Log("[Bàn] " + v.displayName + " bị ném ra ngoài trúng bàn - bàn vỡ");
            tb.Break();
            return;
        }
        v.Damage(dmg * PropSettings.BonusFor(tb));
        v.onTable = tb;
        bool meOnIt = m.attackerFalls && tb.InsideTop(ap, -0.3f);
        Say(high ? "XUYÊN QUA BÀN!" : "TRÊN BÀN!");
        tb.Damage(dmg * (high ? PropSettings.TableHighMult : 1f), m.name + (high ? " (từ trên cao)" : ""));
        if (!tb.broken && meOnIt) onTable = tb;
    }

    // Nằm trên bàn + mũi tên (đã sẵn sàng): lăn khỏi bàn xuống sàn
    IEnumerator RollOffTableRoutine(Vector3 dir)
    {
        var tb = onTable;
        rolling = true;
        rollUntil = Time.time + 0.6f;
        readyT = 0f;
        scripted = true;
        onTable = null;
        Vector3 a = transform.position;
        int tz = tb != null && tb.zone == 0 ? 0 : 2;   // u37
        Vector3 b = PlaceInZone(a + Flat(dir).normalized * 1.1f, tz);
        if (tb != null) for (int i = 0; i < 3 && tb.EdgeDist(b) < 0.35f; i++) b = PlaceInZone(b + Flat(dir).normalized * 0.4f, tz);
        bool flipped = false;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
        {
            if (State != WState.Down) break;
            Vector3 q = Vector3.Lerp(a, b, t);
            q.y = Mathf.Lerp(a.y, b.y, t * t);
            transform.position = q;
            if (!flipped && t >= 0.5f) { prone = !prone; flipped = true; }
            yield return null;
        }
        transform.position = b;
        scripted = false;
        rolling = false;
        Sfx.Slam();
        nextRollT = Time.time + Tune.RollCooldown;
    }

    // Kẹp vị trí khi ở trên bàn. Trả về true nếu đã xử lý.
    bool ClampOnTable()
    {
        if (onTable == null) return false;
        bool lying = State == WState.Down || State == WState.Pinned || State == WState.GroundHeld || State == WState.Held;
        Vector3 p = onTable.ClampTop(transform.position, lying ? -Tune.TableLieMargin : 0.15f);
        transform.position = p;
        return true;
    }
}
