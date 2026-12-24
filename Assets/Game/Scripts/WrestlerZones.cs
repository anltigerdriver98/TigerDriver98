using System.Collections;
using UnityEngine;

// Nút Z "chuyển vị trí": dây <-> apron <-> sàn ngoài, lên / xuống cột.
// Cầm đối thủ đang nằm (S): khoá, lật sấp/ngửa, nhấc dậy. Quăng đối thủ ra apron khi vật sát dây.
public partial class Wrestler
{
    public const float FloorMin = 5.15f, FloorMax = 8.6f;    // vùng sàn ngoài đài (tới rào chắn)
    [System.NonSerialized] public bool onFloor, prone;
    int groundSide;            // 0 = cầm đầu, 1 = cầm chân
    float groundHoldT;
    bool aiGroundDecided;
    [System.NonSerialized] public int forcedZone = -1;      // đối thủ bị ném sang khu khác (0 trong đài, 1 apron, 2 sàn)
    float edgeT, edgeRec; bool edgeSafe;                      // nằm ở mép apron
    BakedMove grabBm;
    float grabFrame, grabWalk;
    // Động tác cơ bản bs_ (11/12): khung 0-14 vào thế cầm, 14-27 kéo lên, 27-43 vòng lặp giữ (khung 27 = khung 43)
    const float GrabIn = 14f, GrabHold = 27f, GrabPeriod = 16f;
    BakedMove groundFlipBm;    // đang lật đối thủ (BsHeadFlipTo... / BsLegFlipTo...)
    float groundFlipF;
    bool GroundBusy => groundFlipBm != null;

    // Đặt một điểm vào đúng khu vực (0 trong đài, 1 apron, 2 sàn ngoài)
    public Vector3 PlaceInZone(Vector3 p, int zone)
    {
        p.y = GroundY;
        if (zone == 2 && onRoof) return Cage.OutOfHole(ClampRoof(p));   // u56
        if (zone == 2) { p = ArenaLayout.ClampFloor(p, onFloor && outCell); p.y = ArenaLayout.GroundAt(p); return p; }   // u47
        if (zone == 0) { p.x = Mathf.Clamp(p.x, -RingHalf, RingHalf); p.z = Mathf.Clamp(p.z, -RingHalf, RingHalf); }
        else if (zone == 1)
        {
            if (Mathf.Abs(p.x) >= Mathf.Abs(p.z)) { p.x = Mathf.Sign(p.x) * ApronD; p.z = Mathf.Clamp(p.z, -ApronD, ApronD); }
            else { p.z = Mathf.Sign(p.z) * ApronD; p.x = Mathf.Clamp(p.x, -ApronD, ApronD); }
        }
        else
        {
            p.x = Mathf.Clamp(p.x, -FloorMax, FloorMax); p.z = Mathf.Clamp(p.z, -FloorMax, FloorMax);
            if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < FloorMin)
            {
                if (Mathf.Abs(p.x) >= Mathf.Abs(p.z)) p.x = Mathf.Sign(p.x == 0f ? 1f : p.x) * FloorMin;
                else p.z = Mathf.Sign(p.z == 0f ? 1f : p.z) * FloorMin;
            }
        }
        return p;
    }

    // Lúc quật: sát dây + Đ rơi về phía ngoài = ném ra apron / sàn; trên apron: rơi ra ngoài = xuống sàn, rơi vào trong = vào đài
    int PrepareThrowOut(MoveDef m, Wrestler v)
    {
        if (onFloor || v.baked == null) return -1;
        Vector3 p = Flat(transform.position);
        bool xs = Mathf.Abs(p.x) >= Mathf.Abs(p.z);
        Vector3 n = xs ? new Vector3(Mathf.Sign(p.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(p.z));
        float along = xs ? p.z : p.x;
        // u51: xét theo hướng Đ THẬT SỰ rơi, không theo hướng mặt P (German / suplex quật ra sau lưng, trước đây bị tính ngược)
        Vector3 fall = Flat(transform.rotation * bm0(m).SamplePelvis(1, m.bakedImpact) * v.baked.Scale);
        Vector3 fallDir = fall.magnitude > 0.3f ? fall.normalized : Flat(transform.forward).normalized;
        float face = Vector3.Dot(fallDir, n);
        int zone = -1; Vector3 target = Vector3.zero;
        if (!onApron && Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > RingHalf - 0.9f && face > 0.6f)
        {
            if (Random.value < 0.5f) { zone = 1; target = Side(n, ApronD, along); }      // 50%: rơi trên apron
            else { zone = 2; target = Side(n, FloorMin + 0.5f, along); }
        }
        else if (onApron && face > 0.6f) { zone = 2; target = Side(n, FloorMin + 0.5f, along); }
        else if (onApron && face < -0.6f) { zone = 0; target = Side(n, RingHalf - 1.0f, along); }
        if (zone == 2 && Cage.SteelBlocks(target))   // u47: lồng thép: không ném ra sàn ngoài được
        {
            if (!onApron) { zone = 1; target = Side(n, ApronD, along); }
            else zone = -1;
        }
        if (zone < 0) return -1;
        // u41: rơi ra sàn ngoài mà gần đó có bàn còn nguyên -> rơi thẳng lên bàn, bàn vỡ (TableImpact)
        if (zone == 2)
        {
            Prop tb = null; float bd = Tune.ThrowOutTableRange;
            foreach (var o in PropManager.All)
            {
                if (o == null || !o.Standing || o.zone != 2) continue;
                float dd = Flat(o.transform.position - target).magnitude;
                if (dd < bd) { bd = dd; tb = o; }
            }
            if (tb != null)
            {
                target = new Vector3(tb.transform.position.x, target.y, tb.transform.position.z);
                throwTable = tb;
                Debug.Log("[Bàn] " + displayName + " ném " + v.displayName + " ra ngoài trúng bàn (cách chỗ rơi " + bd.ToString("0.0") + " m)");
            }
        }
        // dời dần điểm tiếp đất của đối thủ trong khoảng 12 khung trước lúc chạm
        float imp = m.bakedImpact;
        Vector3 land = transform.position + transform.rotation * (bm0(m).SamplePelvis(1, imp) * v.baked.Scale);
        Vector3 d = target - land;
        d.y = (zone == 2 ? 0f : GroundY) - FloorY;
        v.baked.correction = d;
        v.baked.correctionIn = true;
        v.baked.correctionStart = Mathf.Max(0f, imp - 12f);
        v.baked.correctionEnd = imp;
        v.forcedZone = zone;
        Say(throwTable != null ? "NÉM RA NGOÀI - XUYÊN QUA BÀN!" : zone == 2 ? "NÉM RA NGOÀI ĐÀI!" : zone == 1 ? "RƠI XUỐNG APRON!" : "QUẬT VÀO TRONG ĐÀI!");
        Crowd.Excite();
        return zone;
    }
    static BakedMove bm0(MoveDef m) => BakedMove.Load(m.baked);

    // Nằm ở mép apron: thanh hồi phục phải đầy trong ~3 giây, không thì lăn xuống sàn
    // Đợt 1 (A5): CŨ = nằm trên apron quá 3 giây mà thanh "mép apron" chưa đầy thì tự lăn xuống sàn.
    // MỚI = chỉ lăn xuống khi bị đẩy (đòn đánh hướng ra ngoài đài) hoặc trúng đòn có cờ pushOut; ngã bình thường thì nằm tại chỗ.
    [System.NonSerialized] public bool pendingPushOut;
    void UpdateApronEdge(float dt)
    {
        if (edgeSafe) return;
        if (pendingPushOut && Cage.SteelBlocks(transform.position)) pendingPushOut = false;   // u47: lồng thép chặn, nằm lại trên apron
        if (pendingPushOut) { pendingPushOut = false; StartCoroutine(RollOffRoutine()); return; }
        edgeSafe = true;   // nằm tại chỗ, đứng dậy bình thường
        edgeRec = 100f;
    }

    // u33: bị đánh ngã trên apron (tức là đã hết Thăng bằng) thì lăn xuống sàn, hướng nào cũng vậy
    void CheckApronPush(Vector3 dir)
    {
        if (onApron) pendingPushOut = true;
    }

    // Hướng ra ngoài đài gần nhất từ một điểm (pháp tuyến mép đài) + vị trí dọc mép
    static Vector3 EdgeNormal(Vector3 p, out float along)
    {
        bool xs = Mathf.Abs(p.x) >= Mathf.Abs(p.z);
        along = xs ? p.z : p.x;
        return xs ? new Vector3(Mathf.Sign(p.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(p.z));
    }

    // u33: Big / Running strike làm đối thủ (trong đài, sát dây) hết Thăng bằng mà hướng đòn ra ngoài: bay qua dây xuống apron
    bool PrepareStrikeOut(MoveDef m, Wrestler v, BakedMove bm, Quaternion R)
    {
        if (v.onApron || v.onFloor || v.baked == null) return false;
        Vector3 p = Flat(v.transform.position);
        if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < RingHalf - Tune.RopeEdgeDist) return false;
        float along;
        Vector3 n = EdgeNormal(p, out along);
        if (Vector3.Dot(R * Vector3.forward, n) < Tune.ApronPushDot) return false;
        float end = Mathf.Min(m.bakedEnd, bm.frames - 1);
        Vector3 land = transform.position + transform.rotation * (bm.SamplePelvis(1, end) * v.baked.Scale);
        Vector3 d = Side(n, ApronD, along) - land;
        d.y = GroundY - FloorY;
        v.baked.correction = d;
        v.baked.correctionIn = true;
        v.baked.correctionStart = m.bakedImpact;
        v.baked.correctionEnd = Mathf.Min(m.bakedImpact + 12f, end);
        v.forcedZone = 1;
        Say("BAY RA APRON!");
        Crowd.Excite();
        return true;
    }

    IEnumerator RollOffRoutine()
    {
        edgeSafe = true;
        scripted = true;
        Vector3 p = Flat(transform.position);
        bool xs = Mathf.Abs(p.x) >= Mathf.Abs(p.z);
        Vector3 n = xs ? new Vector3(Mathf.Sign(p.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(p.z));
        Vector3 a = transform.position, b = Side(n, FloorMin + 0.3f, xs ? p.z : p.x);
        b.y = 0f;
        Say(displayName + " lăn khỏi đài!");
        // u34: hoạt ảnh lăn khỏi apron (FxRollApronToFloor): +Y Blender = hướng vào đài, đầu nằm theo +X Blender
        var fxOff = baked != null ? BakedMove.Load("FxRollApronToFloor") : null;
        if (fxOff != null)
        {
            Quaternion R = Quaternion.LookRotation(-n);
            yield return FxPlay(fxOff, R, 0f, -1.05f, true, b, 0f, fxOff.frames - 1, Tune.RollOffSpeed, null, true);
            transform.rotation = Quaternion.LookRotation(-(R * Vector3.right));
            prone = false;
            AnchorHips(b);
        }
        else
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                Vector3 q = Vector3.Lerp(a, b, t);
                q.y = Mathf.Lerp(a.y, 0f, t * t);
                transform.position = q;
                yield return null;
            }
        }
        transform.position = b;
        onApron = false;
        onFloor = true;
        scripted = false;
        pendingPushOut = false;
        stateTimer = Mathf.Max(stateTimer, 1.2f);
        Sfx.Slam();
    }

    bool SameLevel => opponent != null && opponent.onFloor == onFloor && !CellSeparates(opponent);

    // ---------- Z: chuyển vị trí ----------
    public bool TryTransition() => TryTransition(new Vector3(moveInput.x, 0f, moveInput.y));

    public bool TryTransition(Vector3 dir)
    {
        if (MatchOver || DiveTurning) return false;
        if (State == WState.OnTop && onTable != null) { StartCoroutine(TableJumpDownRoutine(dir)); return true; }   // u36: xuống khỏi bàn
        if (State == WState.OnTop)
        {
            bool outward = dir.sqrMagnitude > 0.3f && Vector3.Dot(dir.normalized, Flat(topCorner).normalized) > 0.5f;
            StartCoroutine(ClimbDownRoutine(outward));
            return true;
        }
        if (!IsFree) return false;
        Vector3 p = Flat(transform.position);
        float ax = Mathf.Abs(p.x), az = Mathf.Abs(p.z);
        bool xSide = ax >= az;
        Vector3 n = xSide ? new Vector3(Mathf.Sign(p.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(p.z));   // hướng ra ngoài
        float along = xSide ? p.z : p.x;

        // u36: khiêng bàn thì không leo / chuyển khu được; cầm ghế không leo cột / lên bàn
        if (HoldingTable)
        {
            // u37: sát mép đài / sát dây + quay mặt qua dây = ném bàn
            float gap = onFloor ? Mathf.Max(ax, az) - FloorMin : RingHalf - Mathf.Max(ax, az);
            if (TryThrowTable(n, gap)) return true;
            HintProp(onFloor ? "Ném bàn vào đài: lại sát mép đài, quay mặt vào đài rồi bấm Z" : !onApron ? "Ném bàn ra ngoài: lại sát dây, quay mặt ra ngoài rồi bấm Z" : "Đặt bàn xuống trước (X+Z)");
            return true;
        }
        if (onFloor && TryRoofTransition(p, n, along)) return true;   // u56: mái Hell in a Cell
        if (onFloor)
        {
            // u36: Z = leo lên cái gần hơn (bàn hay mép đài)
            if (TryClimbTable(p, Mathf.Max(ax, az) - (FloorMin - 0.28f))) return true;
            if (Mathf.Max(ax, az) > FloorMin + 0.6f) { if (isPlayer) Say("Lại gần mép đài để leo lên"); return false; }
            if (Cage.SteelBlocks(p)) { if (isPlayer) Say(Cage.NearDoor(p) ? "Cửa lồng đang khoá" : "Lồng thép: chỉ vào được qua cửa đã phá"); return false; }   // u47
            StartCoroutine(TransitRoutine(Side(n, ApronD, along), 1, "leo lên apron"));
            return true;
        }
        // sát cột góc (trong đài hoặc trên apron) -> leo lên
        Vector3 cp = new Vector3(Mathf.Sign(p.x) * CornerD, 0f, Mathf.Sign(p.z) * CornerD);
        if ((cp - p).magnitude < 1.1f)
        {
            if (heldProp != null) { HintProp("Thả đồ xuống trước (X+Z)"); return true; }   // u36
            StartCoroutine(ClimbRoutine(cp)); return true;
        }
        if (onApron)
        {
            bool outward = dir.sqrMagnitude > 0.3f && Vector3.Dot(dir.normalized, n) > 0.5f;
            if (outward && Cage.SteelBlocks(p))   // u47: lồng thép: leo qua đỉnh (cửa khoá thì phải phá)
            {
                if (Cage.NearDoor(p)) { if (isPlayer) Say("Cửa lồng khoá: đánh (A) vào cửa để phá, hoặc đứng chỗ khác rồi Z để leo"); return true; }
                if (!StartCageHang(n, along, false)) StartCoroutine(CageClimbRoutine(n, along));   // u58: bám vách, leo bằng mũi tên
                return true;
            }
            if (outward) StartCoroutine(TransitRoutine(Side(n, FloorMin + 0.25f, along), 2, "nhảy xuống sàn"));
            else StartCoroutine(TransitRoutine(Side(n, RingHalf - 0.25f, along), 0, "vào trong đài"));
            return true;
        }
        // u37: trong đài: Z = leo lên bàn nếu bàn gần hơn dây
        if (!onApron && TryClimbTable(p, RingHalf - Mathf.Max(ax, az))) return true;
        if (Mathf.Max(ax, az) >= RingHalf - 0.45f)
        {
            StartCoroutine(TransitRoutine(Side(n, ApronD, along), 1, "ra apron"));
            return true;
        }

        return false;
    }

    // u46: KHÔNG cần bấm Z nữa: đi thẳng vào mặt thấp của bậc thép = tự bước lên; trên apron đi ra phía có bậc = tự bước xuống.
    float stepsCheckT;
    void TickSteps()
    {
        if (!IsFree || scripted || MatchOver || heldProp != null || onRoof || Time.time < stepsCheckT) return;
        Vector3 mv = new Vector3(moveInput.x, 0f, moveInput.y);
        if (mv.sqrMagnitude < 0.36f) return;
        mv.Normalize();
        Vector3 p = transform.position;
        foreach (var st in PropManager.All)
        {
            if (st == null || st.kind != PropKind.Steps || st.holder != null || st.zone != 2) continue;
            Vector3 l = st.transform.InverseTransformPoint(p);          // +Z cục bộ = phía cao (áp vào apron)
            Vector3 up = Flat(st.transform.forward).normalized;
            if (Mathf.Abs(l.x) > st.HalfLen - 0.05f) continue;
            if (Cage.SteelBlocks(st.transform.position)) continue;   // u47: lồng thép (cửa chưa phá)
            if (onFloor && l.z < -st.HalfWid - 0.05f && l.z > -st.HalfWid - Tune.StepsUseRange && Vector3.Dot(mv, up) > 0.6f)
            {
                stepsCheckT = Time.time + 0.5f;
                StartCoroutine(StepsUpRoutine(st));
                return;
            }
            if (onApron && Vector3.Dot(mv, -up) > 0.6f && l.z < st.HalfWid + 0.9f)
            {
                stepsCheckT = Time.time + 0.5f;
                StartCoroutine(StepsDownRoutine(st));
                return;
            }
        }
    }

    // Từ apron đi xuống 4 bậc thép ra sàn ngoài (ngược với StepsUpRoutine). Tạm chưa có hoạt ảnh riêng.
    IEnumerator StepsDownRoutine(Prop st)
    {
        State = WState.Attacking;
        attackKind = 12;   // u48: dáng đi bộ bình thường (không đẩy tay). u50: 10 -> 12 (10 là nhặt / đặt đồ)
        animSerial++;
        scripted = true;
        running = false;
        Vector3 fw = -Flat(st.transform.forward).normalized;
        transform.rotation = Quaternion.LookRotation(fw);
        Debug.Log("[Đồ vật] " + displayName + " bước xuống bậc thép");
        Vector3 a = transform.position;
        Vector3 top = st.transform.TransformPoint(new Vector3(0f, 0f, st.HalfWid - 0.1f)); top.y = 0.52f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f) { transform.position = Vector3.Lerp(a, top, t); yield return null; }
        for (int i = 3; i >= 0; i--)
        {
            Vector3 from = transform.position;
            Vector3 to = i > 0 ? st.transform.TransformPoint(new Vector3(0f, 0f, -st.HalfWid + 0.1f + 0.2f * (i - 1))) : st.transform.TransformPoint(new Vector3(0f, 0f, -st.HalfWid - 0.3f));
            to.y = 0.13f * i;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Tune.StepsStepTime)
            {
                Vector3 q = Vector3.Lerp(from, to, t);
                q.y = Mathf.Lerp(from.y, to.y, Mathf.Clamp01(t * 2f - 1f)) + Mathf.Sin(t * Mathf.PI) * 0.04f;
                transform.position = q;
                yield return null;
            }
            transform.position = to;
        }
        transform.position = PlaceInZone(transform.position, 2);
        onApron = false;
        onFloor = true;
        scripted = false;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // u42: bước lên bậc thép (4 bậc, mỗi bậc cao 0.13) rồi lên apron. Tạm chưa có hoạt ảnh riêng: người trượt lên từng bậc.
    IEnumerator StepsUpRoutine(Prop st)
    {
        State = WState.Attacking;
        attackKind = 12;   // u48: dáng đi bộ bình thường (không đẩy tay). u50: 10 -> 12 (10 là nhặt / đặt đồ)
        animSerial++;
        scripted = true;
        running = false;
        Vector3 fw = Flat(st.transform.forward).normalized;   // mặt cao của bậc quay vào đài
        transform.rotation = Quaternion.LookRotation(fw);
        if (isPlayer) Say(displayName + " bước lên bậc thép");
        Debug.Log("[Đồ vật] " + displayName + " bước lên bậc thép");
        Vector3 a = transform.position;
        Vector3 s0 = st.transform.TransformPoint(new Vector3(0f, 0f, -st.HalfWid - 0.25f)); s0.y = 0f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f) { transform.position = Vector3.Lerp(a, s0, t); yield return null; }
        for (int i = 1; i <= 4; i++)
        {
            Vector3 from = transform.position;
            Vector3 to = st.transform.TransformPoint(new Vector3(0f, 0f, -st.HalfWid + 0.1f + 0.2f * (i - 1)));
            to.y = 0.13f * i;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Tune.StepsStepTime)
            {
                Vector3 q = Vector3.Lerp(from, to, t);
                q.y = Mathf.Lerp(from.y, to.y, Mathf.Clamp01(t * 2f)) + Mathf.Sin(t * Mathf.PI) * 0.04f;
                transform.position = q;
                yield return null;
            }
            transform.position = to;
        }
        Vector3 p = Flat(transform.position);
        bool xs = Mathf.Abs(p.x) >= Mathf.Abs(p.z);
        Vector3 n = xs ? new Vector3(Mathf.Sign(p.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(p.z));
        Vector3 ap = Side(n, ApronD, xs ? p.z : p.x); ap.y = GroundY;
        Vector3 b0 = transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f) { transform.position = Vector3.Lerp(b0, ap, t); yield return null; }
        transform.position = ap;
        onApron = true;
        onFloor = false;
        scripted = false;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // u48: GIỮ mũi tên ra ngoài / vào trong ở mép (dây, apron, mép đài) ~0.4 giây = tự chuyển vị trí như bấm Z (Z vẫn dùng được).
    // Chỉ khi đang đi bộ (không chạy), tay không cầm đồ, không vừa bị đánh. Chạy vào dây vẫn bật dây như cũ.
    float edgeHoldT;
    void TickEdgeHold(float dt)
    {
        if (!isPlayer || !IsFree || running || scripted || HoldingProp || onTable != null || MatchOver
            || Time.time - lastBalanceHitT < Tune.EdgeHoldHitGrace || moveInput.sqrMagnitude < 0.5f) { edgeHoldT = 0f; return; }
        Vector3 dir = new Vector3(moveInput.x, 0f, moveInput.y).normalized;
        Vector3 p = Flat(transform.position);
        float ax = Mathf.Abs(p.x), az = Mathf.Abs(p.z);
        bool xs = ax >= az;
        Vector3 n = xs ? new Vector3(Mathf.Sign(p.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(p.z));
        float r = xs ? ax : az, dn = Vector3.Dot(dir, n);
        bool want;
        if (onRoof) want = r > RoofLim - 0.1f && dn > 0.7f;                              // u56: mép mái, hướng ra ngoài -> leo xuống
        else if (onApron) want = dn > 0.7f || dn < -0.7f;                                   // apron: ra sàn / vào đài
        else if (onFloor) want = r < FloorMin + 0.45f && dn < -0.7f;                   // sàn: sát mép đài, hướng vào đài -> leo lên apron
        else want = r > RingHalf - 0.45f && dn > 0.7f;                                 // trong đài: sát dây, hướng ra ngoài -> ra apron
        if (!want) { edgeHoldT = 0f; return; }
        edgeHoldT += dt;
        if (edgeHoldT < Tune.EdgeHoldTime) return;
        edgeHoldT = 0f;
        TryTransition(dir);
    }

    static Vector3 Side(Vector3 n, float d, float along)
    {
        float a = Mathf.Clamp(along, -d + 0.3f, d - 0.3f);
        return n.x != 0f ? new Vector3(n.x * d, 0f, a) : new Vector3(a, 0f, n.z * d);
    }

    // zone: 0 = trong đài, 1 = apron, 2 = sàn ngoài
    IEnumerator TransitRoutine(Vector3 target, int zone, string what)
    {
        State = WState.Attacking;
        attackKind = 0;
        animSerial++;
        scripted = true;
        running = false;
        Vector3 a = transform.position;
        float y1 = zone == 2 ? 0f : GroundY;
        target.y = y1;
        Vector3 d = Flat(target - a);
        if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
        if (isPlayer) Say(displayName + " " + what);
        // Đợt 2: có hoạt ảnh Blender cho 4 kiểu chuyển: trong đài <-> apron (bước qua dây), apron <-> sàn
        int fromZone = onFloor ? 2 : onApron ? 1 : 0;
        string clip = null; bool facesTravel = true; float z0 = 0f, z1 = 0f;
        if (fromZone == 0 && zone == 1) { clip = "BsApronOut"; facesTravel = false; }
        else if (fromZone == 1 && zone == 0) { clip = "BsApronIn"; }
        else if (fromZone == 1 && zone == 2) { clip = "BsFloorDown"; facesTravel = false; z1 = -1.05f; }
        else if (fromZone == 2 && zone == 1) { clip = "BsFloorUp"; z0 = -1.05f; }
        var cb = clip != null && baked != null && d.sqrMagnitude > 0.001f ? BakedMove.Load(clip) : null;
        if (cb != null)
        {
            // trong hoạt ảnh: Apron In / Floor Up nhìn theo +Y (hướng đi); Apron Out / Floor Down xoay 180 (nhìn -Y, đi về -Y)
            Quaternion R = Quaternion.LookRotation(facesTravel ? d.normalized : -d.normalized);
            if (fromZone <= 1 && zone <= 1) { ropeOn = true; ropeBack = a; ropeBack.y = GroundY; ropeDir = d.normalized; }   // u58: đang chui dây
            yield return SoloBaked(cb, R, z0, z1, target, Quaternion.LookRotation(d.normalized));
            ropeOn = false;
            onApron = zone == 1;
            onFloor = zone == 2;
            if (zone == 2) selfOutT = Time.time;   // u39: tự bước ra sàn ngoài (luật Eliminate không tính)
            scripted = false;
            if (State == WState.Attacking) State = WState.Idle;
            yield break;
        }
        float dur = zone == 2 || onFloor ? 0.6f : 0.5f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
        {
            Vector3 q = Vector3.Lerp(a, target, Mathf.SmoothStep(0f, 1f, t));
            q.y = Mathf.Lerp(a.y, y1, t) + Mathf.Sin(t * Mathf.PI) * 0.25f;
            transform.position = q;
            yield return null;
        }
        transform.position = target;
        onApron = zone == 1;
        onFloor = zone == 2;
        if (zone == 2) selfOutT = Time.time;
        scripted = false;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // ---------- Vật sát dây + bấm đúp hướng ra dây: quăng đối thủ ra apron ----------
    bool TryThrowToApron(Vector3 d)
    {
        var v = opponent;
        if (v == null || onApron || onFloor) return false;
        Vector3 p = Flat(v.transform.position);
        bool x = Mathf.Abs(d.x) >= Mathf.Abs(d.z);
        float c = x ? p.x : p.z, dd = x ? d.x : d.z;
        if (Mathf.Abs(c) < RingHalf - 0.9f || dd * Mathf.Sign(c) < 0.7f) return false;
        Vector3 n = x ? new Vector3(Mathf.Sign(c), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(c));
        if (TryThrowApronClip(n, x ? p.z : p.x)) return true;   // u52
        StartCoroutine(ThrowToApronRoutine(Side(n, ApronD, x ? p.z : p.x)));
        return true;
    }

    IEnumerator ThrowToApronRoutine(Vector3 target)
    {
        var v = opponent;
        State = WState.Attacking;
        attackKind = 5;
        animSerial++;
        v.StopAllCoroutines();
        v.State = WState.BeingThrown;
        v.scripted = true;
        AutoFace();
        Say("QUĂNG RA APRON!");
        Sfx.Whoosh();
        Vector3 a = v.transform.position;
        target.y = GroundY;
        v.transform.rotation = Quaternion.LookRotation(Flat(a - target).sqrMagnitude > 0.01f ? Flat(a - target) : transform.forward);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.55f)
        {
            Vector3 q = Vector3.Lerp(a, target, t);
            q.y = GroundY + Mathf.Sin(t * Mathf.PI) * 0.6f;
            v.transform.position = q;
            v.throwTilt = Mathf.Lerp(0f, -70f, t);
            yield return null;
        }
        v.transform.position = target;
        v.throwTilt = 0f;
        Vector3 nrm = Mathf.Abs(target.x) >= Mathf.Abs(target.z) ? new Vector3(Mathf.Sign(target.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(target.z));
        v.transform.rotation = Quaternion.LookRotation(Vector3.Cross(nrm, Vector3.up));   // nằm dọc mép đài
        v.onApron = true;
        v.scripted = false;
        v.landedFromThrow = true;
        v.Damage(5f * DamageMult);
        v.GoDown(1.6f);
        Sfx.Slam();
        CameraRig.Shake(0.15f);
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // ---------- S cạnh đối thủ đang nằm: cầm đầu / cầm chân ----------
    bool TryGroundGrab()
    {
        var v = opponent;
        if (v == null || v.State != WState.Down || !SameLevel || v.onTable != null) return false;   // u36: người nằm trên bàn
        // dò xương thật: đứng gần đầu hay gần chân
        Vector3 head = v.LyingHeadDir();
        Vector3 pel = v.LyingPelvis();
        Vector3 me = Flat(transform.position);
        float dh = (Flat(pel + head * 0.7f) - me).magnitude, df = (Flat(v.LyingFeet()) - me).magnitude;
        if (Mathf.Min(dh, df) > 1.6f) return false;
        groundSide = dh <= df ? 0 : 1;
        StartCoroutine(GroundGrabRoutine(head.normalized));
        return true;
    }

    static string GrabFile(bool head, bool prone) => head ? (prone ? "BsHeadProne" : "BsHeadSupine") : (prone ? "BsLegProne" : "BsLegSupine");
    static string FlipFile(bool head, bool toProne) => head ? (toProne ? "BsHeadFlipToProne" : "BsHeadFlipToSupine") : (toProne ? "BsLegFlipToProne" : "BsLegFlipToSupine");

    IEnumerator GroundGrabRoutine(Vector3 head)
    {
        var v = opponent;
        v.StopAllCoroutines();
        v.State = WState.GroundHeld; v.opponent = this;
        v.scripted = true;
        v.escapeMeter = 0f;
        State = WState.GroundGrab;
        animSerial++;
        groundHoldT = 0f;
        aiGroundDecided = false;
        grabFrame = 0f; grabWalk = 0f;
        if (isPlayer)
            Say((groundSide == 0 ? "Cầm đầu" : "Cầm chân") + (v.prone ? " (úp)" : " (ngửa)") + " · A/Z/X: khoá · S+mũi tên: lật · mũi tên: kéo · đúp: nhấc dậy");
        Vector3 pelNow = v.LyingPelvis();
        grabBm = baked != null && v.baked != null ? BakedMove.Load(GrabFile(groundSide == 0, v.prone)) : null;
        if (grabBm != null)
        {
            // bs_: cầm đầu = đầu Đ hướng về phía P (ngược hướng nhìn của P); cầm chân = chân Đ hướng về P
            Quaternion R = Quaternion.LookRotation(groundSide == 0 ? -head : head);
            baked.Play(grabBm, 0, transform, 0.2f);
            v.baked.Play(grabBm, 1, transform, 0.25f);
            Vector3 myP = baked.SnapPelvis;
            Vector3 vp0 = grabBm.SamplePelvis(1, 0f) * v.baked.Scale;
            Vector3 anchor = pelNow - R * new Vector3(vp0.x, 0f, vp0.z);
            anchor.y = FloorY;
            transform.position = anchor;
            transform.rotation = R;
            v.transform.position = anchor;
            v.transform.rotation = R * Quaternion.Euler(0f, 180f, 0f);
            baked.correction = myP - baked.BakedPelvisWorld();
            baked.correctionEnd = GrabIn;
            yield break;
        }
        // không có hoạt ảnh: đứng quỳ cạnh đầu / chân
        Vector3 a = transform.position;
        Vector3 spot = v.transform.position + head * (groundSide == 0 ? 0.95f : -1.05f);
        spot.y = FloorY;
        for (float t = 0f; t < 1f && State == WState.GroundGrab; t += Time.deltaTime / 0.25f)
        {
            transform.position = Vector3.Lerp(a, spot, t);
            Vector3 f = Flat(v.transform.position - transform.position);
            if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(f);
            yield return null;
        }
    }

    bool InBounds(Vector3 p)
    {
        float m = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z));
        if (onRoof) return m <= RoofLim;   // u56
        if (onFloor) { Vector3 c = ArenaLayout.ClampFloor(p, outCell); return Flat(c - p).sqrMagnitude < 0.0025f; }   // u49: cả ramp / cầu thang / ban công
        if (onApron) return m >= RingHalf + 0.3f && m <= 4.87f - 0.05f;   // u49: giữ thế đi dọc apron
        return m <= RingHalf + 0.05f;
    }

    void UpdateGroundGrab(float dt)
    {
        var v = opponent;
        if (v == null || v.State != WState.GroundHeld) { State = WState.Idle; return; }
        groundHoldT += dt;
        v.escapeMeter = Mathf.Max(0f, v.escapeMeter - dt * 10f);
        if (groundFlipBm != null)
        {
            // đang lật: chạy hết hoạt ảnh lật rồi vào vòng lặp giữ của thế mới
            groundFlipF += dt * groundFlipBm.fps;
            float last = groundFlipBm.frames - 1;
            SetBakedFrame(v, Mathf.Min(groundFlipF, last));
            if (groundFlipF >= last)
            {
                groundFlipBm = null;
                var nb = BakedMove.Load(GrabFile(groundSide == 0, v.prone));
                if (nb != null)
                {
                    grabBm = nb;
                    baked.Play(nb, 0, transform, 0.15f);
                    v.baked.Play(nb, 1, transform, 0.15f);
                    grabFrame = GrabHold;
                    SetBakedFrame(v, grabFrame);
                }
            }
            return;
        }
        if (grabBm != null)
        {
            float fps = grabBm.fps;
            grabFrame = grabFrame < GrabHold ? grabFrame + dt * fps : GrabHold + ((grabFrame - GrabHold + dt * fps) % GrabPeriod);
            // mũi tên: kéo đối thủ đi (tới giới hạn thì dừng)
            Vector3 dir = new Vector3(moveInput.x, 0f, moveInput.y);
            float mag = Mathf.Clamp01(dir.magnitude);
            if (mag > 0.3f && groundHoldT > 0.3f && !onApron)
            {
                Vector3 step = dir.normalized * mag * moveSpeed * 0.45f * dt;
                transform.position += step;
                if (!InBounds(Flat(v.baked.BakedPelvisWorld()) + step) || !InBounds(Flat(baked.BakedPelvisWorld()) + step)) transform.position -= step;
                grabWalk += dt * 9f * mag;
                baked.walk = Mathf.MoveTowards(baked.walk, 1f, dt * 5f);
            }
            else baked.walk = Mathf.MoveTowards(baked.walk, 0f, dt * 5f);
            baked.walkPhase = grabWalk;
            SetBakedFrame(v, grabFrame);
        }
        else
        {
            Vector3 f = Flat(v.transform.position - transform.position);
            if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(f), dt * 8f);
        }
        if (v.escapeMeter >= 100f || groundHoldT > 7f)
        {
            if (v.escapeMeter >= 100f) Say(v.displayName + " giãy thoát!");
            ReleaseGround();
            return;
        }
        // máy: sau một lúc thì kéo / khoá / nhấc dậy
        if (!isPlayer && !aiGroundDecided && groundHoldT > 0.7f)
        {
            aiGroundDecided = true;
            float r = Random.value;
            if (r < 0.2f) { FlipGround(); aiGroundDecided = false; groundHoldT = 0.3f; }
            else if (r < 0.65f) GroundSubmission(Random.Range(0, 3));
            else StartCoroutine(GroundLiftRoutine());
        }
    }

    // Đưa gốc của cả hai về đúng chỗ đang hiển thị (trước khi buông / khoá / nhấc)
    void SyncGrabRoots(bool stopBaked)
    {
        var v = opponent;
        if (grabBm == null || v == null) return;
        int z = onFloor ? 2 : onApron ? 1 : 0;
        v.transform.position = PlaceInZone(v.baked.BakedPelvisWorld(), z);
        Vector3 ap = PlaceInZone(baked.BakedPelvisWorld(), z);
        transform.position = ap;
        Vector3 f = Flat(v.transform.position - ap);
        if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(f);
        baked.walk = 0f;
        baked.correction = Vector3.zero;
        if (stopBaked) { baked.Stop(0.3f); v.baked.Stop(0.3f); }
        grabBm = null;
    }

    void ReleaseGround()
    {
        groundFlipBm = null;
        var v = opponent;
        SyncGrabRoots(true);
        State = WState.Idle;
        if (v != null && v.State == WState.GroundHeld)
        {
            v.scripted = false;
            v.lie = 1f;
            v.State = WState.Down;
            v.stateTimer = 0.6f;
        }
    }

    void FlipGround()
    {
        var v = opponent;
        if (v == null || GroundBusy) return;
        v.prone = !v.prone;
        Sfx.Whoosh();
        Say(v.prone ? "Lật úp!" : "Lật ngửa!");
        groundHoldT = Mathf.Min(groundHoldT, 4f);
        if (grabBm != null)
        {
            // có hoạt ảnh lật: chạy nó trước (UpdateGroundGrab), xong mới vào thế mới
            var fb = BakedMove.Load(FlipFile(groundSide == 0, v.prone));
            if (fb != null)
            {
                groundFlipBm = fb;
                groundFlipF = 0f;
                baked.Play(fb, 0, transform, 0.15f);
                v.baked.Play(fb, 1, transform, 0.15f);
                SetBakedFrame(v, 0f);
                return;
            }
            var nb = BakedMove.Load(GrabFile(groundSide == 0, v.prone));
            if (nb != null)
            {
                grabBm = nb;
                baked.Play(nb, 0, transform, 0.3f);
                v.baked.Play(nb, 1, transform, 0.35f);
                grabFrame = GrabHold;
                SetBakedFrame(v, grabFrame);
            }
        }
    }

    // S khi đang cầm: có mũi tên = lật sấp / ngửa, không = buông
    void GroundGrabS()
    {
        if (opponent == null || GroundBusy) return;
        if (DirIndex() != 0) FlipGround();
        else ReleaseGround();
    }

    // A / Z / X khi đang cầm: khoá theo (phía, sấp/ngửa, nút)
    void GroundSubmission(int button)
    {
        var v = opponent;
        if (v == null || baked == null || v.baked == null || GroundBusy) return;
        int row = groundSide * 2 + (v.prone ? 1 : 0);
        var m = MoveDef.Pick(MoveDef.AllGround, groundIdx ?? MoveDef.DefaultGround(), row * 3 + button);
        if (m.groundPos != row)
        {
            // mỗi đòn khoá chỉ dùng ở đúng một thế
            m = null;
            foreach (var g in MoveDef.AllGround) if (g.groundPos == row) { m = g; break; }
            if (m == null) { if (isPlayer) Say("Chưa có đòn khoá ở thế này"); return; }
        }
        SyncGrabRoots(false);
        var bm = BakedMove.Load(m.baked);
        if (bm == null) return;
        StartCoroutine(SubmissionRoutine(m, bm));
    }

    // Bấm đúp mũi tên khi đang cầm: nhấc dậy. Đầu+ngửa / chân+úp = ôm sau lưng; đầu+úp / chân+ngửa = trước mặt
    IEnumerator GroundLiftRoutine()
    {
        var v = opponent;
        if (v == null || GroundBusy) yield break;
        bool rear = (groundSide == 0 && !v.prone) || (groundSide == 1 && v.prone);
        // bs_up_*: nhấc dậy thẳng vào thế ôm (đầu+úp / chân+ngửa = trước mặt; đầu+ngửa / chân+úp = sau lưng)
        string upFile = groundSide == 0 ? (v.prone ? "BsUpHeadProneFront" : "BsUpHeadSupineRear") : (v.prone ? "BsUpLegProneRear" : "BsUpLegSupineFront");
        var ub = grabBm != null && baked != null && v.baked != null ? BakedMove.Load(upFile) : null;
        if (ub != null)
        {
            int zone = onFloor ? 2 : onApron ? 1 : 0;
            grabBm = null;
            baked.walk = 0f;
            baked.correction = Vector3.zero;
            State = WState.Attacking;
            attackKind = 0;
            animSerial++;
            Say(rear ? "Nhấc dậy, ôm sau lưng!" : "Nhấc dậy!");
            baked.Play(ub, 0, transform, 0.15f);
            v.baked.Play(ub, 1, transform, 0.15f);
            float last = ub.frames - 1;
            for (float fr = 0f; fr < last; fr += Time.deltaTime * ub.fps / Mathf.Lerp(1f, TimeMult, 0.5f))
            {
                if (v.State != WState.GroundHeld) { baked.Stop(0.2f); v.baked.Stop(0.2f); State = WState.Idle; yield break; }
                SetBakedFrame(v, fr);
                yield return null;
            }
            SetBakedFrame(v, last);
            // đặt gốc của Đ về chỗ đang hiển thị, quay mặt đúng thế ôm
            v.transform.position = PlaceInZone(v.baked.BakedPelvisWorld(), zone);
            v.transform.rotation = rear ? transform.rotation : transform.rotation * Quaternion.Euler(0f, 180f, 0f);
            v.prone = false;
            v.lie = 0f;
            v.scripted = false;
            v.State = WState.Idle;
            State = WState.Idle;
            BeginGrapple();   // vòng lặp giữ (BsFrontGrab / BsRearGrab) nối tiếp ngay
            grappleRear = rear;
            yield break;
        }
        SyncGrabRoots(true);
        State = WState.Attacking;
        attackKind = 3;
        animSerial++;
        Say("Nhấc dậy!");
        v.prone = false;
        v.scripted = false;
        v.StopAllCoroutines();
        v.StartCoroutine(v.GetUp());
        float t = 0f;
        while (t < 1.3f && v.State == WState.GettingUp) { t += Time.deltaTime; yield return null; }
        attackKind = 0;
        State = WState.Idle;
        if (v.State != WState.Idle || FlatDistance() > 2.2f) yield break;
        Vector3 d = Flat(v.transform.position - transform.position);
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
        v.transform.rotation = Quaternion.LookRotation(rear ? transform.forward : -transform.forward);
        BeginGrapple();
        grappleRear = rear;
        if (rear) Say("Ôm sau lưng!");
    }
}
