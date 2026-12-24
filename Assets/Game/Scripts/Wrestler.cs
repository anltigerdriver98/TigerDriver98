using System.Collections;
using UnityEngine;

public enum WState { Idle, Moving, Attacking, Stunned, Grappling, Grappled, BeingThrown, Down, GettingUp, Pinning, Pinned, Victory, Setup, Held, Climbing, OnTop, GroundGrab, GroundHeld }
public enum GrappleMove { BodySlam, Suplex, Throw, Finisher }

// Một đô vật: máu, trạng thái, đòn đánh, đòn vật, đè người và chuyển động cơ thể.
public partial class Wrestler : MonoBehaviour
{
    public const float GroundY = 0.52f;
    public float FloorY => onTable != null ? onTable.TopY : onRoof ? RoofY : (onFloor ? ArenaLayout.GroundAt(transform.position) : GroundY);   // u47: sàn ngoài đài theo độ cao arena (ramp / cầu thang / ban công)   // mặt đứng hiện tại (sàn ngoài đài = 0, trên bàn = mặt bàn - u36)
    public const float RingHalf = 3.9f;

    public string displayName = "Đô vật";
    public float maxHP = 100f;
    public float moveSpeed = 2.2f;
    public bool isPlayer;
    public bool running;
    public Wrestler opponent;

    // Chỉ số (1-10) và đòn tủ
    public int strength = 75, speed = 75, stamina = 75, skill = 75;   // thang 50-100 (W3D.V1.1)
    public int finisher = 0;
    Vector3 bodyScale = Vector3.one;

    float DamageMult => strength / 50f;                       // sát thương = Dam x Power/50
    float Stam10 => stamina * 0.1f;                           // quy về thang cũ (1-10) cho các công thức thoát đè / pin
    float TimeMult => 1.15f - speed * 0.1f * 0.03f;
    public Finisher MyFinisher => Finisher.All[WrestlerProfile.Wrap(finisher, Finisher.All.Length)];
    // FinisherReady / thanh Finisher: xem WrestlerFinisher.cs

    public float HP { get; private set; }
    public WState State { get; private set; } = WState.Idle;
    public float HPPercent => maxHP <= 0f ? 0f : HP / maxHP;
    public bool IsFree => (State == WState.Idle || State == WState.Moving) && !DiveTurning;   // u50: đang quay lưng để nhảy ngược thì chưa nhận lệnh khác
    public bool IsDown => State == WState.Down;
    public bool CanBeHit => State == WState.Idle || State == WState.Moving || State == WState.Attacking || State == WState.Stunned || State == WState.OnTop || BreakableHolder || HangHittable;   // u58: + đang bám vách lồng   // u37: trận nhiều người đánh được người đang đè / giữ dưới sàn
    public bool CanBeGrappled => CanBeHit && State != WState.OnTop && State != WState.Pinning && State != WState.GroundGrab && !topStun && !cageHang;

    Transform visual, armL, armR, legL, legR;
    // Nhân vật 3D
    WrestlerAnimator anim;
    Animator animator;
    Transform thighR, calfR;
    float kickT = -1f, kickTotal;
    float leanTilt; // người ra đòn ngả ra sau (suplex)
    Transform hips;
    BakedPosePlayer baked;
    Vector3 hipAnchor;
    float hipAnchorTime;
    int combo;
    float lastPunchTime = -10f;
    public bool showcase; // tư thế khoe dáng ở màn tạo đô vật
    Texture2D bodyTex;
    Material bodyMat;
    int animSerial, playedSerial = -1;
    WState animState = (WState)(-1);
    bool landedFromThrow;
    Vector2 moveInput;
    Vector3 knockVel;
    float stateTimer, animTime, lie, hitPop, throwTilt, escapeMeter;
    int attackKind; // 0 không, 1 đấm, 2 đá, 3 tay đưa ra trước
    bool scripted;
    public float pinMeter;
    [System.NonSerialized] public bool whipped;   // đang bị Irish Whip: chạy theo đà
    float downMax;
    // Thanh hồi phục (0..1): thoát đè / thoát khóa / đứng dậy
    public float RecoverPct
    {
        get
        {
            switch (State)
            {
                case WState.Pinned: return Mathf.Clamp01(pinMeter / 100f);
                case WState.Grappled:
                case WState.Held: return Mathf.Clamp01(escapeMeter / 100f);
                case WState.Stunned:
                    return inCorner ? Mathf.Clamp01(cornerRec / 100f) : 1f;
                case WState.Down:
                    if (koHold) return Mathf.Clamp01(koMash / KoMashNeed);
                    if (onApron) return Mathf.Clamp01(edgeRec / 100f);
                    return downMax > 0.01f ? Mathf.Clamp01(1f - stateTimer / downMax) : 0f;
                case WState.GettingUp: return 1f;
                default: return 1f;
            }
        }
    }

    static bool MatchOver => MatchManager.Instance != null && MatchManager.Instance.Frozen;

    void Awake() { HP = maxHP; }

    // ---------- Dựng hình nhân vật từ khối cơ bản ----------
    // u32: chỉ đổi dáng người trên nhân vật đang có (thanh kéo trong màn tạo đô vật, không dựng lại cả nhân vật)
    public void ApplyBuildShapes(WrestlerProfile p)
    {
        if (visual != null) CharacterModel.ApplyBuild(visual.gameObject, p);
    }

    public void ApplyProfile(WrestlerProfile p)
    {
        p.Sanitize();
        curProfile = p;
        frontMoves = MoveDef.FromIndices(p.moves);
        rearIdx = p.rearMoves; groundIdx = p.groundMoves;
        bigMove = MoveDef.AllBig[WrestlerProfile.Wrap(p.bigAttack, MoveDef.AllBig.Length)];
        runningMove = MoveDef.AllRunning[WrestlerProfile.Wrap(p.runningAttack, MoveDef.AllRunning.Length)];
        counterMoveDef = MoveDef.AllCounter[p.counterMove];
        groundStrikeMove = MoveDef.AllGroundStrike[p.groundStrike];
        topDownMove = MoveDef.AllTopDown[p.topDown];
        topStandMove = MoveDef.AllTopStand[p.topStand];
        topGrabMove = MoveDef.AllTopGrab[p.topGrab];   // u58
        runDownMove = MoveDef.AllRunDown[p.runDown];   // u57
        specialMove = MoveDef.AllSpecial[Mathf.Max(0, MoveDef.SpecialIndex(p.specialStrike))];
        cornerIdx = p.cornerMoves;
        cornerTopMove = MoveDef.AllCornerTop[WrestlerProfile.Wrap(p.cornerTop, MoveDef.AllCornerTop.Length)];   // u39
        finisherRearMove = MoveDef.AllRear[WrestlerProfile.Wrap(p.finisherRear, MoveDef.AllRear.Length)];   // u39
        cornerStandMove = MoveDef.AllCornerStand[WrestlerProfile.Wrap(p.cornerStand, MoveDef.AllCornerStand.Length)];
        cornerRunMove = MoveDef.AllCornerRun[WrestlerProfile.Wrap(p.cornerRun, MoveDef.AllCornerRun.Length)];
        runGrabRearMove = MoveDef.AllRunGrabRear[p.runGrabRear];   // u58
        runGrabMove = MoveDef.AllRunGrab[WrestlerProfile.Wrap(p.runGrab, MoveDef.AllRunGrab.Length)];   // u37
        outDiveMove = MoveDef.AllOutDive[WrestlerProfile.Wrap(p.outDive, MoveDef.AllOutDive.Length)];   // u53
        displayName = p.name;
        strength = p.strength;
        speed = p.speed;
        stamina = p.stamina;
        skill = p.skill;
        finisher = p.finisher;
        finisherMove = MoveDef.All[WrestlerProfile.Wrap(p.finisherMove, MoveDef.All.Length)];
        ResetFinisher();
        maxHP = (Tune.HpBase + Tune.HpPerPower * strength) * Tune.HpMult;   // u51: x5 (Tune.cs)
        moveSpeed = 1.75f + speed * 0.1f * 0.08f;   // đi chậm hơn; chạy = x2.2
        HP = maxHP;
        float h = WrestlerProfile.HeightScale[p.height];
        bodyScale = new Vector3(1f, h, 1f);   // u44: bỏ "Vóc dáng" (không còn phóng ngang cả người)

        anim = null;
        if (CharacterModel.Available)
        {
            if (visual != null) Destroy(visual.gameObject);
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            visual.localScale = bodyScale;
            armL = armR = legL = legR = null;
            var model = CharacterModel.Build(visual, p, ref bodyTex, ref bodyMat, out animator);
            if (model != null)
            {
                anim = model.GetComponent<WrestlerAnimator>();
                baked = model.AddComponent<BakedPosePlayer>();
                baked.root = transform;
                animState = (WState)(-1);
                if (animator != null && animator.isHuman)
                {
                    hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                    thighR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                    calfR = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                }
                return;
            }
        }
        Build(p.SkinColor, p.TrunksColor, p.BootsColor, p.HairColor);
    }

    void OnDestroy()
    {
        if (bodyTex != null) Destroy(bodyTex);
        if (bodyMat != null) Destroy(bodyMat);
    }

    public void Build(Color skin, Color trunks, Color boots, Color hair)
    {
        if (visual != null) Destroy(visual.gameObject);
        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        visual.localScale = bodyScale;

        legL = Pivot("LegL", new Vector3(-0.17f, 0.75f, 0f));
        legR = Pivot("LegR", new Vector3(0.17f, 0.75f, 0f));
        foreach (var leg in new[] { legL, legR })
        {
            Gfx.Prim(PrimitiveType.Cube, leg, new Vector3(0f, -0.3f, 0f), new Vector3(0.24f, 0.5f, 0.26f), skin);
            Gfx.Prim(PrimitiveType.Cube, leg, new Vector3(0f, -0.64f, 0.04f), new Vector3(0.27f, 0.24f, 0.36f), boots);
        }

        Gfx.Prim(PrimitiveType.Cube, visual, new Vector3(0f, 0.86f, 0f), new Vector3(0.62f, 0.3f, 0.38f), trunks, "Trunks");
        Gfx.Prim(PrimitiveType.Capsule, visual, new Vector3(0f, 1.3f, 0f), new Vector3(0.74f, 0.45f, 0.46f), skin, "Torso");
        Gfx.Prim(PrimitiveType.Sphere, visual, new Vector3(0f, 1.95f, 0f), new Vector3(0.4f, 0.42f, 0.4f), skin, "Head");
        Gfx.Prim(PrimitiveType.Cube, visual, new Vector3(0f, 2.13f, -0.02f), new Vector3(0.36f, 0.1f, 0.36f), hair, "Hair");
        Gfx.Prim(PrimitiveType.Cube, visual, new Vector3(-0.08f, 1.99f, 0.19f), new Vector3(0.06f, 0.06f, 0.04f), Color.black, "EyeL");
        Gfx.Prim(PrimitiveType.Cube, visual, new Vector3(0.08f, 1.99f, 0.19f), new Vector3(0.06f, 0.06f, 0.04f), Color.black, "EyeR");

        armL = Pivot("ArmL", new Vector3(-0.47f, 1.65f, 0f));
        armR = Pivot("ArmR", new Vector3(0.47f, 1.65f, 0f));
        foreach (var arm in new[] { armL, armR })
        {
            Gfx.Prim(PrimitiveType.Cube, arm, new Vector3(0f, -0.33f, 0f), new Vector3(0.2f, 0.62f, 0.2f), skin);
            Gfx.Prim(PrimitiveType.Cube, arm, new Vector3(0f, -0.6f, 0f), new Vector3(0.23f, 0.09f, 0.23f), trunks);
        }
    }

    Transform Pivot(string n, Vector3 pos)
    {
        var t = new GameObject(n).transform;
        t.SetParent(visual, false);
        t.localPosition = pos;
        return t;
    }

    // ---------- Vòng lặp chính ----------
    void Update()
    {
        float dt = Time.deltaTime;
        animTime += dt;
        if (!onFloor || Cage.Type != Cage.Hiac) outCell = false;   // u55
        TickRoof();   // u56 (WrestlerRoof.cs)
        TickCounter(dt);
        TickTarget();
        TickBasicAnims(dt);
        TickHoldTimer();
        TickHoldWatchdog(dt);   // u37: người giữ mình không còn giữ thì tự thoát (WrestlerBreak.cs)
        TickSolo();   // u58 (WrestlerTopStun.cs)
        TickFx();   // u34: hoạt ảnh fx bị cắt ngang thì dừng (WrestlerFx.cs)
        TickProps();   // u36: đồ vật (WrestlerProps.cs)
        TickSteps();   // u46: đi vào bậc thép = tự bước lên / xuống (WrestlerZones.cs)
        TickEdgeHold(dt);   // u48: giữ mũi tên ở mép = tự ra / vào đài (WrestlerZones.cs)
        TickGrabReach();    // u49 (WrestlerGrab.cs)
        TickDive();         // u50 (WrestlerDive.cs)
        TickOutDive();      // u53 (WrestlerOutDive.cs)
        TickPinCover();   // u46 (WrestlerFx2.cs)
        TickClip(dt);     // u52 (WrestlerClips.cs)
        if (stateTimer > 0f) stateTimer -= dt;
        if (State != WState.Stunned) whipped = false;
        if (State == WState.Down) { if (stateTimer > downMax) downMax = stateTimer; } else downMax = 0f;

        switch (State)
        {
            case WState.Idle:
            case WState.Moving:
                if (DiveTurning) break;   // u50
                HandleMovement(dt);
                break;
            case WState.Stunned:
                if (inCorner) { UpdateCorner(dt); break; }
                if (whipped) UpdateWhip(dt);
                if (stateTimer <= 0f) State = WState.Idle;
                break;
            case WState.Grappling:
                if (opponent != null && opponent.State == WState.Grappled)
                {
                    // mũi tên: đi cùng đối thủ (đẩy / kéo), không cho đối thủ lọt ra ngoài dây
                    Vector3 gd = new Vector3(moveInput.x, 0f, moveInput.y);
                    float gm = Mathf.Clamp01(gd.magnitude);
                    grappleWalk = false;
                    if (gm > 0.3f && !basicSwitching)
                    {
                        // u51: P bước trước, Đ bị kéo theo sau (như rơ-moóc) nên cả hai tự xoay cho tới khi P dẫn đầu.
                        //      Chỉ khi Đ đứng ngay trên hướng đi thì mới là đẩy Đ lùi.
                        Vector3 gn = gd.normalized;
                        Vector3 step = gn * gm * moveSpeed * 0.5f * dt;
                        Vector3 pNext = Flat(transform.position + step);
                        Quaternion turned;
                        if (Vector3.Dot(gn, Flat(transform.forward).normalized) > Tune.GrabPushDot)
                            turned = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(gn), Tune.GrabTurnSpeed * dt);
                        else
                        {
                            Vector3 trail = Flat(transform.position + transform.forward * 0.85f) - pNext;
                            turned = Quaternion.LookRotation(trail.sqrMagnitude > 0.0001f ? trail.normalized : Flat(transform.forward));
                        }
                        if (InBounds(pNext + turned * Vector3.forward * 0.85f) && InBounds(pNext))
                        {
                            transform.rotation = turned;
                            transform.position += step;
                            grappleWalk = true;
                            moveLocal = transform.InverseTransformDirection(gd.normalized);
                        }
                    }
                    opponent.transform.position = transform.position + transform.forward * 0.85f;
                    opponent.transform.rotation = Quaternion.LookRotation(grappleRear ? transform.forward : -transform.forward);
                    if (stateTimer <= 0f) ReleaseGrapple();
                }
                else State = WState.Idle;
                break;
            case WState.Down:
                if (onApron && !scripted) UpdateApronEdge(dt);
                TickDown(dt);   // đợt 2 - F: hồi Thăng bằng khi nằm, "sẵn sàng" khi đầy, lăn / đứng dậy / nằm nhử (WrestlerDown.cs)
                break;
            case WState.OnTop:
                if (DiveTurning) break;   // u50: đang quay lưng để nhảy ngược
                if (onTable != null) HandleTableTop(dt);   // u36: đứng trên bàn
                else HandleTop(dt);
                break;
            case WState.GroundGrab:
                UpdateGroundGrab(dt);
                break;
        }

        TickDiveFace(dt);   // u57 (WrestlerTop.cs)
        if (!scripted && !InAimedFlight)   // u36: đang bay trong đòn nhảy (AimedRoutine) thì không kẹp vị trí
        {
            ApplyKnockback(dt);
            Separate();
            ClampToRing();
            if (!onApron && onTable == null) PropManager.PushOut(this);   // u36: bàn chắn đường (u37: cả bàn trong đài)
        }
        Animate(dt);
        TickRun(dt);   // u52: hoạt ảnh chạy mới (WrestlerClips.cs)
    }

    // u49: hướng chạy khi giữ nút 0 (không bấm mũi tên): tới đối thủ đang nhắm, hoặc thẳng phía trước nếu mục tiêu trống
    public Vector2 RunKeyDir()
    {
        Vector3 d = !noTarget && opponent != null && opponent.Alive ? Flat(opponent.transform.position - transform.position) : Vector3.zero;
        if (d.sqrMagnitude < 0.36f) d = Flat(transform.forward);
        d.Normalize();
        return new Vector2(d.x, d.z);
    }

    void HandleMovement(float dt)
    {
        Vector3 dir = new Vector3(moveInput.x, 0f, moveInput.y);
        if (dir.sqrMagnitude > 1f) dir.Normalize();
        bool lockOn = LockedOn;
        Vector3 toOpp = opponent != null ? Flat(opponent.transform.position - transform.position) : Vector3.zero;
        // u51: khoá mục tiêu chỉ khi đi bộ / đứng. Chạy thì theo mũi tên (đúp mũi tên), nút 0 tự lao tới đối thủ (RunKeyDir)
        if (dir.sqrMagnitude > 0.01f && !MatchOver)
        {
            transform.position += dir * moveSpeed * (running ? 2.2f : 1f) * CarryMult * dt;   // u36: cầm đồ đi chậm hơn
            if (lockOn && toOpp.sqrMagnitude > 0.04f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toOpp), dt * 12f);
                moveLocal = transform.InverseTransformDirection(dir);
            }
            else
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 12f);
                moveLocal = Vector3.forward;
            }
            State = WState.Moving;
        }
        else
        {
            if (lockOn && toOpp.sqrMagnitude > 0.04f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toOpp), dt * 8f);
            State = WState.Idle;
        }
    }

    void ApplyKnockback(float dt)
    {
        if (knockVel.sqrMagnitude < 0.0001f) { knockVel = Vector3.zero; return; }
        if (whipped) { transform.position += knockVel * dt; return; }
        transform.position += knockVel * dt;
        Vector3 p = transform.position;
        bool bounced = false;
        // Nảy dây khi bị quăng mạnh vào mép võ đài
        if (Mathf.Abs(p.x) > RingHalf && knockVel.magnitude > 3f && Mathf.Sign(p.x) == Mathf.Sign(knockVel.x)) { knockVel.x = -knockVel.x * 0.85f; bounced = true; }
        if (Mathf.Abs(p.z) > RingHalf && knockVel.magnitude > 3f && Mathf.Sign(p.z) == Mathf.Sign(knockVel.z)) { knockVel.z = -knockVel.z * 0.85f; bounced = true; }
        if (bounced) { Sfx.Rope(); CameraRig.Shake(0.08f); }
        float decel = knockVel.magnitude > 4f ? 3.5f : 9f;
        knockVel = Vector3.MoveTowards(knockVel, Vector3.zero, decel * dt);
    }

    bool Solid() => State == WState.Idle || State == WState.Moving || State == WState.Attacking || (State == WState.Stunned && !topStun) || State == WState.Victory;

    void Separate() { SeparateAll(); }

    void ClampToRing()
    {
        Vector3 p = transform.position;
        if (ClampOnTable()) return;   // u36: trên bàn
        if (onFloor)
        {
            // sàn ngoài đài: giữa mép võ đài và rào chắn (u47: + 2 lối vào của arena mới)
            if (onRoof) { p = ClampRoof(p); Vector3 ph = Cage.OutOfHole(p); transform.position = ph == p ? p : Vector3.MoveTowards(p, ph, 6f * Time.deltaTime); return; }   // u58: ô mái đã vỡ = lỗ, không đứng vào được   // u56
            p = ArenaLayout.ClampFloor(p, outCell);
            outCell = ArenaLayout.BeyondCell(p);   // u55: vừa đi qua cửa Hell in a Cell đã phá
            // u36: rơi khỏi bàn thì hạ dần xuống sàn. u47: mặt sàn có độ cao (ramp / cầu thang / ban công)
            float g = ArenaLayout.GroundAt(p);
            p.y = transform.position.y > g + 0.02f ? Mathf.MoveTowards(transform.position.y, g, 6f * Time.deltaTime) : g;
            transform.position = p;
            return;
        }
        if (onApron)
        {
            // trên apron: chỉ đi dọc mép võ đài bên ngoài dây
            if (Mathf.Abs(p.x) >= Mathf.Abs(p.z)) { p.x = Mathf.Sign(p.x) * ApronD; p.z = Mathf.Clamp(p.z, -ApronD, ApronD); }
            else { p.z = Mathf.Sign(p.z) * ApronD; p.x = Mathf.Clamp(p.x, -ApronD, ApronD); }
            p.y = FloorY;
            transform.position = p;
            return;
        }
        p.x = Mathf.Clamp(p.x, -RingHalf, RingHalf);
        p.z = Mathf.Clamp(p.z, -RingHalf, RingHalf);
        p.y = FloorY;
        transform.position = p;
    }

    // ---------- Lệnh từ người chơi / AI ----------
    public void SetMove(Vector2 v) => moveInput = isPlayer ? v : ArenaLayout.SteerAI(this, v);   // u47: AI đi vòng qua miệng lối vào

    // Tương thích với AI cũ: S / P / G
    public void PressPunch() => PressS();
    public void PressKick() => PressP();
    public void PressGrab()
    {
        if (!MatchOver && IsFree && opponent != null && opponent.IsDown && opponent.onTable == null && FlatDistance() < 1.8f) { StartPin(); return; }
        PressG();
    }

    float FlatDistance()
    {
        if (CellSeparates(opponent)) return 99f;   // u55: cách nhau vách Hell in a Cell
        Vector3 d = opponent.transform.position - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    void AutoFace(float maxDist = 3f)
    {
        if (opponent == null) return;
        Vector3 d = opponent.transform.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < maxDist * maxDist && d.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(d);
    }

    // Xoay về phía mục tiêu tối đa maxDeg độ
    void TurnToTarget(float maxDeg)
    {
        if (opponent == null) return;
        Vector3 d = Flat(opponent.transform.position - transform.position);
        if (d.sqrMagnitude < 0.0001f || d.sqrMagnitude > 9f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), maxDeg);
    }

    bool OpponentInReach(float range, float angle)
    {
        if (opponent == null) return false;
        Vector3 d = opponent.transform.position - transform.position;
        d.y = 0f;
        if (d.magnitude > range) return false;
        if (opponent.onFloor != onFloor || CellSeparates(opponent)) return false;   // khác tầng (trong đài / sàn ngoài), khác phía vách lồng
        return Vector3.Angle(transform.forward, d) <= angle;
    }

    // ---------- Đấm / đá ----------
    IEnumerator Strike(bool kick)
    {
        State = WState.Attacking;
        attackKind = kick ? 2 : 1;
        if (!kick)
        {
            combo = Time.time - lastPunchTime < Tune.PunchComboWindow ? (combo + 1) % 3 : 0;
            lastPunchTime = Time.time;
        }
        // u52: đấm phải -> móc trái -> chop (hoạt ảnh Blender). Cú 3 giữ sát thương của cú đá cũ. Thiếu file / đá từ trên bàn: cách cũ
        var sb = !kick && baked != null ? BakedMove.Load(PunchClip(combo)) : null;
        if (!kick && combo == 2) { kick = true; attackKind = sb != null ? 1 : 2; }
        animSerial++;
        TurnToTarget(Tune.StrikeSnapDeg);   // đợt 2 - E: chỉ xoay ngay một chút, phần còn lại xoay dần lúc lấy đà
        float windup = (kick ? 0.25f : (combo == 2 ? 0.18f : 0.1f)) * TimeMult;
        float total = (kick ? 0.65f : (combo == 2 ? 0.5f : 0.38f)) * TimeMult;
        float hitF = combo == 2 ? ChopHitF : PunchHitF, rate = Tune.PunchRate / TimeMult, lunge = 0f;
        if (sb != null)
        {
            windup = hitF / (sb.fps * rate); total = (sb.frames - 1) / (sb.fps * rate);
            if (opponent != null && OpponentInReach(Tune.StrikeRange, 60f))
                lunge = Mathf.Clamp(FlatDistance() - (sb.SamplePelvis(1, 0f).z - sb.SamplePelvis(0, 0f).z) * baked.Scale, 0f, Tune.PunchLunge);
            PlayPunch(sb, rate);
        }
        else if (kick) { kickT = 0f; kickTotal = total; }
        // COUNTER: đối thủ có một lượt chấm chạy trong lúc vung đòn
        var oc = opponent;
        bool backHit = oc != null && Vector3.Angle(oc.transform.forward, Flat(transform.position - oc.transform.position)) > 110f;
        bool cwOpen = oc != null && oc.IsFree && !backHit && OpponentInReach(Tune.StrikeRange + 0.3f, 80f);
        if (cwOpen) oc.OpenCounter(this, CK_STRIKE, null, windup);
        // lấy đà: xoay theo mục tiêu, tốc độ xoay theo Tốc độ (người thủ nhanh bước ngang để né)
        float turnRate = Tune.StrikeTurnBase + Tune.StrikeTurnPerSpeed * speed;
        for (float wt = 0f; wt < windup; wt += Time.deltaTime)
        {
            TurnToTarget(turnRate * Time.deltaTime);
            if (lunge > 0f) transform.position += Flat(transform.forward) * lunge * Time.deltaTime / windup;
            yield return null;
        }
        if (cwOpen) oc.CloseCounter(this);

        var o = opponent;
        bool landed = o != null && OpponentInReach(Tune.StrikeRange, Tune.StrikeHitAngle) && o.CanBeHit;
        if (landed)
        {
            bool counter = o.State == WState.Stunned && o.knockVel.magnitude > 3f;
            float dmg = (kick ? Random.Range(9f, 13f) : Random.Range(5f, 8f) + combo * 1.5f) * DamageMult;
            if (counter) dmg *= 1.5f;
            bool behind = Vector3.Angle(o.transform.forward, Flat(transform.position - o.transform.position)) > 110f;
            if (behind) dmg *= BackDamageMult;
            if (onTable != null && o.onTable == null) o.balance = Mathf.Max(0f, o.balance - dmg * Tune.TableKickBalanceMult);   // u36: đá từ trên bàn xuống
            // Đòn đánh chỉ làm tụt thanh Thăng bằng; hết thanh mới ngã
            bool knockDown = o.TakeStrike(dmg, transform.forward, behind, counter);
            if (sb != null && !knockDown && !behind) o.PlayFlinch(sb, hitF, transform.rotation, rate);   // u52
            if (knockDown) Say("HẠ GỤC!");
            else if (counter) Say("PHẢN CÔNG!");
            else if (behind) Say("ĐÁNH LÉN!");
            Sfx.Hit();
            CameraRig.Shake(knockDown ? 0.25f : 0.1f);
            if (knockDown) Crowd.Excite();
        }
        else if (Cage.TryHitDoor(this, kick)) Sfx.Hit();   // u47: đánh vào cửa lồng
        else
        {
            // HỤT: hở thêm một chút, Thăng bằng tụt nhẹ (không ngã)
            Sfx.Whoosh();
            balance = Mathf.Max(1f, balance - Tune.StrikeMissBalance);
            total += Tune.StrikeMissRecover;
            if (o != null) Debug.Log("[Miss] " + displayName + (sb == null && kick ? " đá" : " đấm") + " hụt " + o.displayName
                + " (cách " + Flat(o.transform.position - transform.position).magnitude.ToString("0.00") + " m, lệch "
                + Mathf.RoundToInt(Vector3.Angle(transform.forward, Flat(o.transform.position - transform.position))) + "°)");
        }

        yield return new WaitForSeconds(total - windup);
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    public void TakeHit(float dmg, Vector3 dir, bool knockDown)
    {
        if (inCorner)
        {
            // đang dựa góc: chịu đòn tại chỗ, thanh hồi phục tụt
            Damage(dmg);
            hitPop = 1f;
            cornerRec = Mathf.Max(0f, cornerRec - Tune.CornerHitLoss);
            return;
        }
        // u58: bám vách lồng / đứng trên cột / đang chui dây: phản ứng riêng
        if (cageHang) { HangHit(dmg, knockDown); return; }
        if (OnPost) { Damage(dmg); TopReact(knockDown); return; }
        if (RopeCrossing)
        {
            Damage(dmg); hitPop = 1f;
            balance = Mathf.Max(1f, balance);
            StopAllCoroutines();
            DropHeld(true);
            StartCoroutine(RopesStunRoutine());
            return;
        }
        BreakHoldOnHit();   // u37: trận nhiều người - đang khoá / vật / đè thì huỷ thế, thả người bị giữ
        StopAllCoroutines();
        DropHeld(true);   // u36: bị đánh thì rơi đồ
        chairSwingT = 0f;
        attackKind = 0;
        scripted = false;
        animSerial++;
        Damage(dmg);
        hitPop = 1f;
        dir.y = 0f;
        whipped = false;
        knockVel = dir.normalized * (knockDown ? 4.5f : 2.2f);
        if (onTable == null && (State == WState.OnTop || State == WState.Climbing))
        {
            knockDown = true;
            Say(displayName + " ngã từ góc đài!");
        }
        onTop = false;
        if (knockDown && onTable != null) FallOffTable(dir, "hết Thăng bằng");   // u36: đứng trên bàn: chỉ ngã khi hết Thăng bằng
        if (knockDown && onApron && TryApronFallFx(false)) return;   // u46: trên apron hết Thăng bằng: ngã ngửa xuống sàn (FxApronFall)
        if (knockDown) { CheckApronPush(dir); GoDown(1.2f); }
        else { State = WState.Stunned; stateTimer = 0.35f; }
    }

    public void Damage(float d) { HP = Mathf.Max(0f, HP - d); OnDamaged(d); }

    public void GoDown(float baseTime)
    {
        edgeT = 0f; edgeRec = 0f; edgeSafe = false;
        State = WState.Down;
        stateTimer = baseTime + (1f - HPPercent) * 2.5f;
    }

    IEnumerator GetUp()
    {
        State = WState.GettingUp;
        balance = Mathf.Max(balance, MaxBalance * 0.5f);   // đứng dậy: Thăng bằng về nửa thanh
        prone = false;
        yield return new WaitForSeconds(anim != null && WrestlerAnimator.Has(WrestlerAnimator.GetUp) ? 0.95f : 0.55f);
        if (State == WState.GettingUp) State = WState.Idle;
    }

    // ---------- Vật ----------
    void TryGrapple()
    {
        AutoFace();
        if (opponent != null && OpponentInReach(Tune.GrabStartRange, 80f) && opponent.CanBeGrappled)
        {
            // không còn đảo thế ngẫu nhiên lúc ôm: phản đòn chỉ qua hệ thống COUNTER (phải bấm nút)
            if (TryAnimatedGrab()) return;   // u49: vươn tay chộp (BsGrab); sau lưng / thiếu file: bắt ngay như cũ
            if (OpponentInReach(1.35f, 80f)) BeginGrapple();
            else StartCoroutine(Whiff());
        }
        else if (!TryAnimatedWhiff()) StartCoroutine(Whiff());   // u49: chộp hụt (BsGrabMiss)
    }

    public void BeginGrapple()
    {
        DropHeld(false);            // u36
        opponent.DropHeld(true);
        StopAllCoroutines();
        opponent.StopAllCoroutines();
        opponent.scripted = false;
        opponent.attackKind = 0;
        attackKind = 0;
        Vector3 d = opponent.transform.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.001f) d = transform.forward;
        grappleRear = Vector3.Angle(opponent.transform.forward, -d) > 110f;
        opponent.prone = false;   // giữ nguyên khu vực: có thể vật qua dây (mình trong đài, đối thủ trên apron)
        grabNewLoop = true; grabPullF = -1f;   // u52: luôn dùng vòng lặp giữ mới (trước: BsGrab, sau: BsRearGrab2); grab có vươn tay đặt lại grabPullF sau
        if (opponent.inCorner) opponent.ExitCorner(false);
        transform.rotation = Quaternion.LookRotation(d);
        State = WState.Grappling;
        if (grappleRear) Say("Ôm sau lưng!");
        stateTimer = 3f;
        opponent.State = WState.Grappled; opponent.opponent = this;
        opponent.escapeMeter = 0f;
        opponent.knockVel = Vector3.zero;
        knockVel = Vector3.zero;
        Sfx.Hit();

    }

    IEnumerator Whiff()
    {
        State = WState.Attacking;
        attackKind = 3;
        animSerial++;
        Sfx.Whoosh();
        yield return new WaitForSeconds(0.35f);
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    void Struggle()
    {
        if (EscapeLocked) { hitPop = 0.15f; return; }   // Tune.GrabEscapeLock: mới bị vật, chưa giãy được
        escapeMeter += (8f + 12f * HPPercent + Stam10 * 0.6f) * Tune.GrabEscapeMult;
        hitPop = 0.4f;
        if (escapeMeter >= 100f && opponent != null)
        {
            opponent.ReleaseGrapple();
            Say(displayName + " thoát ra!");
        }
    }

    public void ReleaseGrapple()
    {
        if (State != WState.Grappling) return;
        State = WState.Idle;
        if (opponent.State == WState.Grappled)
        {
            opponent.State = WState.Idle;
            opponent.knockVel = transform.forward * 2.5f;
        }
        knockVel = -transform.forward * 1.5f;
    }

    IEnumerator GrappleMoveRoutine(GrappleMove move)
    {
        Wrestler v = opponent;
        State = WState.Attacking;
        attackKind = move == GrappleMove.Throw ? 5 : 4;
        animSerial++;

        if (move == GrappleMove.Throw)
        {
            v.State = WState.Stunned;
            v.stateTimer = 3f;
            v.knockVel = transform.forward * 6.5f;
            v.whipped = true;
            v.whipBounces = 0;
            v.whipT = 0f;
            v.transform.rotation = Quaternion.LookRotation(transform.forward);
            v.Damage(3f);
            Say(onFloor ? "QUĂNG RA XA!" : "QUĂNG VÀO DÂY!");   // u54: ngoài đài = đẩy chạy theo hướng (ramp, rào...)
            if (onFloor) Debug.Log("[Irish Whip] " + displayName + " quăng " + v.displayName + " ngoài đài");
            Sfx.Whoosh();
            yield return new WaitForSeconds(0.35f);
            attackKind = 0;
            if (State == WState.Attacking) State = WState.Idle;
            yield break;
        }

        if (move == GrappleMove.Suplex || (move == GrappleMove.Finisher && MyFinisher.endTilt == 270f))
        {
            yield return SuplexRoutine(v, move == GrappleMove.Finisher);
            yield break;
        }

        v.State = WState.BeingThrown;
        v.scripted = true;
        Vector3 fwd = transform.forward;
        Quaternion vRot = v.transform.rotation;
        Vector3 start = v.transform.position;

        float dur, height, endTilt, endForward, spin = 0f, dmg, downTime;
        string label;
        bool isFinisher = move == GrappleMove.Finisher;
        if (isFinisher)
        {
            var f = MyFinisher;
            dur = f.duration; height = f.height; endTilt = f.endTilt; endForward = f.endForward; spin = f.spin;
            dmg = Random.Range(24f, 30f); downTime = 3f; label = f.name.ToUpper() + "!!!";
        }
        else if (move == GrappleMove.BodySlam)
        {
            dur = 0.75f; height = 2.1f; endTilt = -90f; endForward = 1.15f;
            dmg = Random.Range(12f, 16f); downTime = 1.6f; label = "QUẬT NGÃ!";
        }
        else
        {
            dur = 0.85f; height = 1.6f; endTilt = 270f; endForward = -1.05f;
            dmg = Random.Range(15f, 20f); downTime = 2f; label = "SUPLEX!";
        }
        dur *= Mathf.Lerp(1f, TimeMult, 0.5f);
        if (isFinisher) { Say(MyFinisher.name + "!"); Crowd.Excite(); }

        Vector3 end = transform.position + fwd * endForward;
        end.x = Mathf.Clamp(end.x, -RingHalf, RingHalf);
        end.z = Mathf.Clamp(end.z, -RingHalf, RingHalf);
        end.y = FloorY;
        Sfx.Whoosh();

        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            Vector3 p = Vector3.Lerp(start, end, k);
            p.y = FloorY + Mathf.Sin(k * Mathf.PI) * height;
            v.transform.position = p;
            v.transform.rotation = vRot * Quaternion.Euler(0f, spin * k, 0f);
            v.throwTilt = Mathf.Lerp(0f, endTilt, k);
            yield return null;
        }

        v.transform.position = end;
        v.transform.rotation = vRot;
        v.scripted = false;
        v.throwTilt = 0f;
        v.lie = 1f;
        v.landedFromThrow = true;
        v.AnchorHips(end);
        v.Damage(dmg * DamageMult);
        v.hitPop = 1f;
        v.GoDown(downTime);
        Sfx.Slam();
        CameraRig.Shake(isFinisher ? 0.7f : 0.4f);
        Crowd.Excite();
        if (isFinisher) MatchManager.Big(label);
        else Say(label);

        yield return new WaitForSeconds(0.3f);
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // Suplex: nhấc đối thủ lộn ngược thẳng đứng, giữ trên không, rồi cả hai ngả ra sau, đối thủ đập lưng xuống sàn.
    IEnumerator SuplexRoutine(Wrestler v, bool finisher)
    {
        v.State = WState.BeingThrown;
        v.scripted = true;
        Vector3 fwd = transform.forward;
        Vector3 basePos = transform.position;
        Quaternion vRot = Quaternion.LookRotation(-fwd);
        v.transform.rotation = vRot;

        // Khung hình chính: thời điểm, khoảng cách trước/sau, độ cao tâm người, độ lộn của đối thủ, độ ngả của người ra đòn
        float[] kt = { 0f, 0.3f, 0.55f, 0.85f, 1f };
        float[] kf = { 0.5f, 0.15f, 0.05f, -0.9f, -1.25f };
        float[] kh = { 1.0f, 2.35f, 2.45f, 0.7f, 0.25f };
        float[] kp = { 0f, 180f, 180f, 245f, 270f };
        float[] kl = { 0f, 5f, -8f, -60f, -85f };
        if (finisher) { kh[1] = 2.9f; kh[2] = 3.0f; }
        float dur = (finisher ? 1.6f : 1.25f) * Mathf.Lerp(1f, TimeMult, 0.5f);
        if (finisher) { Say(MyFinisher.name + "!"); Crowd.Excite(); }
        Sfx.Whoosh();

        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            int i = 0;
            while (i < kt.Length - 2 && k > kt[i + 1]) i++;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(kt[i], kt[i + 1], k));
            float f = Mathf.Lerp(kf[i], kf[i + 1], s);
            float h = Mathf.Lerp(kh[i], kh[i + 1], s);
            v.throwTilt = Mathf.Lerp(kp[i], kp[i + 1], s);
            leanTilt = Mathf.Lerp(kl[i], kl[i + 1], s);
            v.transform.position = basePos + fwd * f + Vector3.up * (h - 1f);
            // Quay chậm lúc treo trên không (chỉ với đòn tủ)
            if (finisher) Time.timeScale = k > 0.28f && k < 0.58f ? 0.45f : 1f;
            yield return null;
        }
        if (finisher) Time.timeScale = 1f;

        Vector3 end = basePos - fwd * 1.25f;
        end.x = Mathf.Clamp(end.x, -RingHalf, RingHalf);
        end.z = Mathf.Clamp(end.z, -RingHalf, RingHalf);
        end.y = FloorY;
        v.transform.position = end;
        v.transform.rotation = vRot;
        v.scripted = false;
        v.throwTilt = 0f;
        v.lie = 1f;
        v.landedFromThrow = true;
        v.AnchorHips(end);
        AnchorHips(basePos - fwd * 0.95f);
        float dmg = finisher ? Random.Range(24f, 30f) : Random.Range(15f, 20f);
        v.Damage(dmg * DamageMult);
        v.hitPop = 1f;
        v.GoDown(finisher ? 3f : 2f);

        // Người ra đòn cũng nằm ra sàn một chút rồi mới đứng dậy
        leanTilt = 0f;
        lie = 1f;
        landedFromThrow = true;
        attackKind = 0;
        State = WState.Down;
        stateTimer = 0.45f;

        Sfx.Slam();
        CameraRig.Shake(finisher ? 0.8f : 0.5f);
        Crowd.Excite();
        if (finisher) MatchManager.Big(MyFinisher.name.ToUpper() + "!!!");
        else Say("SUPLEX!");
    }

    // ---------- Đè người ----------
    void StartPin()
    {
        if (!MatchRules.Pin) { if (isPlayer) Say("Luật trận: không được đè"); return; }
        if (opponent.onTable != null || onTable != null) { if (isPlayer) Say("Không đè được trên bàn"); return; }   // u36
        if (Time.time < opponent.noPinUntil) { if (isPlayer) Say("Vừa tính điểm, chờ một chút"); return; }   // u58
        Vector3 d = transform.position - opponent.transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.01f) d = -opponent.transform.forward;
        d.Normalize();
        transform.position = opponent.transform.position + d * 0.55f;
        transform.rotation = Quaternion.LookRotation(-d);
        State = WState.Pinning;
        opponent.State = WState.Pinned; opponent.opponent = this;
        opponent.pinMeter = (opponent.HPPercent * 60f + opponent.Stam10 * 2f) * (opponent.finisherStunT > 0f ? 0.4f : 1f);
        MatchManager.Instance.StartPinCount(this, opponent);
        TryPinCover();   // u46: hoạt ảnh đè mới (PinCover); thiếu file / Đ nằm sấp thì giữ tư thế cũ
    }

    void Mash()
    {
        pinMeter += 9f;
        hitPop = 0.4f;
        kickShakeT = Time.time;
        if (pinMeter >= 100f) MatchManager.Instance.KickOut(this);
    }

    // ----- u58: AI bị đè cũng "bấm liên tục" như người chơi: máu càng thấp mỗi lần gượng càng yếu, vừa dính đòn tủ thì yếu hơn nữa -----
    float kickShakeT = -9f, aiKickT, aiKickR = 1f;
    [System.NonSerialized] public float noPinUntil = -99f;
    public float KickShake => Mathf.Max(0f, 1f - (Time.time - kickShakeT) / 0.3f) * Mathf.Sin(Time.time * 42f) * 3f;   // người bị đè giật người theo từng lần gượng (khung hoạt ảnh)
    public void PinStarted() { aiKickT = Random.Range(0.15f, 0.35f); aiKickR = Random.Range(Tune.AiKickMin, Tune.AiKickMax); }
    public void AiPinStruggle(float dt)
    {
        if (isPlayer || State != WState.Pinned) return;
        aiKickT -= dt;
        if (aiKickT > 0f) return;
        aiKickT = Random.Range(0.16f, 0.3f);
        pinMeter += 9f * Mathf.Lerp(Tune.AiKickLowHp, 1f, HPPercent) * aiKickR * (finisherStunT > 0f ? 0.85f : 1f);
        hitPop = 0.4f;
        kickShakeT = Time.time;
        if (pinMeter >= 100f) MatchManager.Instance.KickOut(this);
    }

    // ----- u58: vừa có điểm (2/3 falls, Ironman...) mà trận chưa hết: đánh tiếp từ chỗ đang đứng -----
    public void FallLost(bool ko)
    {
        HP = Mathf.Max(HP, maxHP * Tune.FallMinHp);
        koHold = false; koMash = 0f; finisherStunT = 0f;
        noPinUntil = Time.time + Tune.FallNoPin;
        if (State == WState.Pinned) OnKickOut();
        else if (ko && (IsFree || State == WState.Stunned) && !inCorner && onTable == null) GoDown(Tune.FallLieTime);
        if (State == WState.Down) stateTimer = Tune.FallLieTime;
    }
    public void FallWon() { if (State == WState.Pinning) OnKickedOff(); }

    public void OnKickOut()
    {
        State = WState.Down;
        stateTimer = 0.4f;
        pinMeter = 0f;
        hitPop = 1f;
    }

    public void OnKickedOff()
    {
        Vector3 d = transform.position - opponent.transform.position;
        d.y = 0f;
        knockVel = d.sqrMagnitude > 0.001f ? d.normalized * 3.5f : -transform.forward * 3.5f;
        State = WState.Stunned;
        stateTimer = 0.6f;
    }

    public void SetVictory() { EndHang(); StopAllCoroutines(); StopBaked(); DropHeld(false); State = WState.Victory; attackKind = 0; }
    public void SetDefeated() { EndHang(); StopAllCoroutines(); StopBaked(); DropHeld(true); State = WState.Down; stateTimer = 9999f; }
    // u58: hết trận lúc đang bám vách / trên cột / rơi: đưa về mặt sàn của khu đang ở
    void EndHang()
    {
        if (cageHang || topStun || roofFalling || State == WState.Climbing) { transform.position = PlaceInZone(transform.position, onFloor ? 2 : onApron ? 1 : 0); scripted = false; onTop = false; }
        HangReset();
    }
    void StopBaked() { if (baked != null && baked.Active) baked.Stop(0.25f); }

    public void ResetFor(Vector3 pos, Vector3 faceDir)
    {
        StopAllCoroutines();
        eliminated = false; pendingTarget = null; lastAttacker = null;
        HangReset(); soloBm = null; fxBm = null;   // u58
        onRoof = false;   // u56
        onApron = false; onTop = false; onFloor = false; prone = false; scripted = false; running = false; pendingPushOut = false;
        heldProp = null; onTable = null; propAnimT = 1f; chairSwingT = 0f; propFromHigh = false;   // u36 (đồ vật được đặt lại mỗi fall)
        HP = maxHP;
        ResetFinisher();
        State = WState.Idle;
        lie = 0f;
        knockVel = Vector3.zero;
        scripted = false;
        attackKind = 0;
        stateTimer = 0f;
        pinMeter = 0f;
        throwTilt = 0f;
        leanTilt = 0f;
        kickT = -1f;
        hipAnchorTime = 0f;
        if (baked != null) baked.Stop(0f);
        Time.timeScale = 1f;
        transform.position = pos;
        faceDir.y = 0f;
        if (faceDir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(faceDir);
    }

    // Đòn đá làm bằng code: nhấc đùi phải lên và duỗi cẳng chân, chồng lên hoạt ảnh đứng.
    // Giữ hông đứng yên tại điểm rơi trong lúc chuyển từ tư thế bay sang tư thế nằm (tránh bị giật vị trí)
    public void AnchorHips(Vector3 worldPos, float time = 0.6f)
    {
        hipAnchor = worldPos;
        hipAnchorTime = time;
    }

    void LateUpdate()
    {
        GrappleLegs();
        if (hipAnchorTime > 0f)
        {
            hipAnchorTime -= Time.deltaTime;
            if (hips != null)
            {
                Vector3 d = hipAnchor - hips.position;
                d.y = 0f;
                transform.position += d;
            }
        }
        if (kickT < 0f) return;
        if (State != WState.Attacking || attackKind != 2 || thighR == null) { kickT = -1f; return; }
        kickT += Time.deltaTime;
        float p = Mathf.Clamp01(kickT / Mathf.Max(0.05f, kickTotal));
        float lift = p < 0.4f ? Mathf.SmoothStep(0f, 1f, p / 0.4f) : 1f - Mathf.SmoothStep(0f, 1f, (p - 0.4f) / 0.6f);
        Vector3 axis = transform.right;
        thighR.rotation = Quaternion.AngleAxis(-85f * lift, axis) * thighR.rotation;
        if (calfR != null)
        {
            // Duỗi thẳng cẳng chân theo hướng đùi
            Vector3 thighDir = (calfR.position - thighR.position).normalized;
            Transform foot = calfR.childCount > 0 ? calfR.GetChild(0) : null;
            if (foot != null)
            {
                Vector3 calfDir = (foot.position - calfR.position).normalized;
                Quaternion straighten = Quaternion.FromToRotation(calfDir, thighDir);
                calfR.rotation = Quaternion.Slerp(Quaternion.identity, straighten, lift) * calfR.rotation;
            }
        }
        if (p >= 1f) kickT = -1f;
    }

    // ---------- Hoạt ảnh cho nhân vật 3D ----------
    void AnimateModel(float dt)
    {
        hitPop = Mathf.MoveTowards(hitPop, 0f, dt * 5f);
        visual.localScale = bodyScale * (1f + hitPop * 0.06f);

        if (State == WState.BeingThrown || State == WState.Held)
        {
            Quaternion r = Quaternion.Euler(throwTilt, 0f, 0f);
            Vector3 c = new Vector3(0f, 1f, 0f);
            visual.localRotation = r;
            visual.localPosition = c - r * c;
        }
        else
        {
            float k = 1f - Mathf.Exp(-dt * 12f);
            // đi ngang khi khoá mục tiêu: xoay thân về hướng đi, mắt (gốc) vẫn nhìn đối thủ
            float yawT = State == WState.Moving && !running && Mathf.Abs(moveLocal.x) > Mathf.Abs(moveLocal.z) ? Mathf.Sign(moveLocal.x) * 60f : 0f;
            strafeYaw = Mathf.Lerp(strafeYaw, yawT, k);
            bool lying = State == WState.Down || State == WState.Pinned || State == WState.GroundHeld;
            if (prone && lying)
            {
                // nằm úp: lật thân 180 độ quanh trục dọc người, nâng lên cho khỏi chìm sàn
                visual.localRotation = Quaternion.Slerp(visual.localRotation, Quaternion.Euler(0f, 0f, 180f), k);
                visual.localPosition = Vector3.Lerp(visual.localPosition, new Vector3(0f, 0.26f, 0f), k);
            }
            else
            {
                if (Mathf.Abs(leanTilt) > 0.01f) visual.localRotation = Quaternion.Euler(leanTilt, 0f, 0f);
                else visual.localRotation = Quaternion.Slerp(visual.localRotation, Quaternion.Euler(0f, strafeYaw, 0f), k);
                visual.localPosition = Vector3.Lerp(visual.localPosition, Vector3.zero, k);
            }
        }

        bool changed = State != animState || animSerial != playedSerial;
        WState prev = animState;
        animState = State;
        playedSerial = animSerial;

        switch (State)
        {
            case WState.Idle: anim.Play(showcase ? WrestlerAnimator.FoldArms : WrestlerAnimator.Idle); break;
            case WState.Moving:
                if (running) anim.Play(WrestlerAnimator.Jog, false, moveSpeed * 2.2f / 4.2f);
                else
                {
                    string walk = WrestlerAnimator.Has(WrestlerAnimator.Walk) ? WrestlerAnimator.Walk : WrestlerAnimator.Jog;
                    float sp = moveSpeed * CarryMult / 1.8f;
                    anim.Play(walk, false, moveLocal.z < -0.3f ? -sp : sp);   // lùi: phát ngược
                }
                break;
            case WState.Climbing:
                anim.Play(WrestlerAnimator.Has(WrestlerAnimator.Climb) ? WrestlerAnimator.Climb : WrestlerAnimator.Air, changed, 1.3f);
                break;
            case WState.OnTop:
                if (onTable != null && tableWalk) anim.Play(WrestlerAnimator.Has(WrestlerAnimator.Walk) ? WrestlerAnimator.Walk : WrestlerAnimator.Jog, false, moveSpeed * Tune.TableWalkMult / 1.8f);   // u36: đi trên bàn
                else anim.Play(WrestlerAnimator.Idle);
                break;
            case WState.Attacking:
                if (attackKind == 1)
                {
                    string clip = combo == 0 ? WrestlerAnimator.Jab : combo == 1 ? WrestlerAnimator.Cross : WrestlerAnimator.Hook;
                    anim.Play(clip, changed, (combo == 2 ? 1.5f : 1.3f) / TimeMult);
                }
                else if (attackKind == 2) anim.Play(WrestlerAnimator.Idle);
                else if (attackKind == 5) anim.Play(WrestlerAnimator.Whip, changed, 1.6f, 0.2f);
                else if (attackKind == 6) anim.Play(WrestlerAnimator.Yes, changed);
                else if (attackKind == 7) anim.Play(WrestlerAnimator.FoldArms, changed, 2f, 0.1f);
                else if (attackKind == 4) anim.Play(WrestlerAnimator.Lift, changed, 1.4f, 0.25f);
                else if (attackKind == 8) anim.Play(WrestlerAnimator.Jog, false, 2.2f);   // u34: chạy tới đòn góc đài
                else if (attackKind == 12) anim.Play(WrestlerAnimator.Has(WrestlerAnimator.Walk) ? WrestlerAnimator.Walk : WrestlerAnimator.Jog, false, 1.1f);   // u48: bước lên / xuống bậc thép
                else if (attackKind == 9) anim.Play(WrestlerAnimator.Whip, changed, WrestlerAnimator.Length(WrestlerAnimator.Whip) / Mathf.Max(0.2f, Tune.ChairSwingTime * TimeMult), 0f);   // u36: vung ghế
                else if (attackKind == 10) anim.Play(WrestlerAnimator.Lift, changed, 1.6f, 0.1f);   // u36: nhặt / đặt đồ
                else anim.Play(WrestlerAnimator.Push, changed);
                break;
            case WState.Stunned:
                if (whipped) anim.Play(WrestlerAnimator.Jog, false, Mathf.Clamp(knockVel.magnitude / 3.3f, 0.8f, 2.2f));
                else anim.Play(WrestlerAnimator.HitHead, changed, 1.2f);
                break;
            case WState.Grappling: anim.Play(WrestlerAnimator.Push); break;   // thân trên vẫn giằng co, chân bước riêng (GrappleLegs)
            case WState.Grappled: anim.Play(WrestlerAnimator.Push); break;
            case WState.BeingThrown: anim.Play(WrestlerAnimator.Air); break;
            case WState.Held: anim.Play(WrestlerAnimator.Air); break;
            case WState.Setup: anim.Play(WrestlerAnimator.Lift, false, 0f, 0.6f); break;
            case WState.GroundGrab: anim.Play(WrestlerAnimator.Kneel); break;
            case WState.Down:
            case WState.Pinned:
            case WState.GroundHeld:
                if (changed && prev != WState.Down && prev != WState.Pinned && prev != WState.GroundHeld)
                {
                    anim.Play(WrestlerAnimator.Fall, true, 1.3f, landedFromThrow ? 1f : 0f);
                    if (landedFromThrow) anim.SnapToCurrent();
                    landedFromThrow = false;
                }
                break;
            case WState.GettingUp:
                if (changed)
                {
                    if (WrestlerAnimator.Has(WrestlerAnimator.GetUp))
                        anim.Play(WrestlerAnimator.GetUp, true, WrestlerAnimator.Length(WrestlerAnimator.GetUp) / 0.95f);
                    else
                        anim.Play(WrestlerAnimator.Fall, true, -WrestlerAnimator.Length(WrestlerAnimator.Fall) / 0.5f, 1f);
                }
                break;
            case WState.Pinning: anim.Play(WrestlerAnimator.Crouch); break;
            case WState.Victory: anim.Play(WrestlerAnimator.Dance); break;
        }
    }

    // ---------- Chuyển động cơ thể (hoạt ảnh bằng code) ----------
    void Animate(float dt)
    {
        if (visual == null) return;
        if (anim != null) { AnimateModel(dt); return; }

        float lieTarget = (State == WState.Down || State == WState.Pinned) ? 1f : 0f;
        if (State != WState.BeingThrown && State != WState.Held) lie = Mathf.MoveTowards(lie, lieTarget, dt * 3.5f);
        float kneel = State == WState.Pinning ? 1f : 0f;

        if (State == WState.BeingThrown || State == WState.Held)
        {
            Quaternion r = Quaternion.Euler(throwTilt, 0f, 0f);
            Vector3 c = new Vector3(0f, 1f, 0f);
            visual.localRotation = r;
            visual.localPosition = c - r * c;
        }
        else
        {
            Quaternion r = Quaternion.Euler(-90f * lie + 35f * kneel + leanTilt, 0f, 0f);
            Vector3 p = new Vector3(0f, 0.22f * lie - 0.5f * kneel, 0f);
            float k = 1f - Mathf.Exp(-dt * 16f);
            visual.localRotation = Quaternion.Slerp(visual.localRotation, r, k);
            visual.localPosition = Vector3.Lerp(visual.localPosition, p, k);
        }

        hitPop = Mathf.MoveTowards(hitPop, 0f, dt * 5f);
        visual.localScale = bodyScale * (1f + hitPop * 0.12f);

        float walk = State == WState.Moving ? Mathf.Sin(animTime * 11f) : 0f;
        float aL = walk * 35f, aR = -walk * 35f, lL = -walk * 32f, lR = walk * 32f;
        switch (State)
        {
            case WState.Idle: aL = aR = -30f + Mathf.Sin(animTime * 3f) * 5f; break;
            case WState.Attacking:
                if (attackKind == 1) { aR = -100f; aL = -30f; }
                else if (attackKind == 2) { lR = -85f; aL = aR = -20f; }
                else if (attackKind != 12) { aL = aR = -85f; }   // u48: bước bậc thép thì tay để tự nhiên
                break;
            case WState.Grappling:
            case WState.Grappled: aL = aR = -85f; break;
            case WState.Stunned: aL = aR = 30f; break;
            case WState.BeingThrown: aL = aR = 160f; lL = lR = 20f; break;
            case WState.Down:
            case WState.Pinned: aL = aR = 10f; lL = lR = 0f; break;
            case WState.Pinning: aL = aR = -70f; lL = lR = 80f; break;
            case WState.Victory: aL = aR = 165f + Mathf.Sin(animTime * 9f) * 12f; break;
        }

        float s = 1f - Mathf.Exp(-dt * 22f);
        armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(aL, 0f, -10f), s);
        armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(aR, 0f, 10f), s);
        legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.Euler(lL, 0f, 0f), s);
        legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.Euler(lR, 0f, 0f), s);
    }
}
