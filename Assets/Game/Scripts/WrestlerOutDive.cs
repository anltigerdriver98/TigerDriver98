using System.Collections;
using UnityEngine;

// u53 (23/12/2026):
//   1. Bốn đòn CHẠY LAO RA NGOÀI ĐÀI (batch 51, Blender\Diving\out_*, xuất bằng export_new29.py -> Moves/Out*.txt). Phím: đang chạy + Z + A gần như cùng lúc.
//      P trong đài, Đ đứng ở sàn ngoài phía trước hướng chạy. P chạy tiếp tới đúng cự ly của clip rồi vào clip; đang gần hơn thì vào giữa đoạn chạy đà.
//      Gốc clip = dây đài (y Blender 0): lúc qua dây giữ đúng đường bay so với dây; chỉ chỉnh theo chỗ Đ đứng SAU khi đã qua dây.
//      Trúng: Đ nằm dọc lối đi, P tự đứng dậy. Hụt: P rơi xuống sàn, mất máu, nằm lâu. Cả hai tính là đang ở ngoài đài.
//   2. PlanTravel / ApplyTravel: đòn lăn đi xa (Rolling Suplex ~2 m, Rolling Pin ~1.5 m): dời / xoay cặp đấu để không lăn xuyên dây, không ra khỏi apron.
public partial class Wrestler
{
    [System.NonSerialized] public MoveDef outDiveMove;
    const float OutDY = 1.42f;               // chỗ Đ đứng trong clip (cách dây)
    const float HandspringShortF = 25f;      // Handspring thiếu đà: vào từ khung này (đang quay lưng, chống tay ngược)
    const float HandspringNearF = 38f;       //   ... sát dây quá thì bỏ luôn đoạn chống tay: quay lưng, nhún rồi moonsault
    Transform outPAnchor, outVAnchor;
    BakedMove outBm;
    bool outDiving, outRun;

    // Tìm người + cạnh đài để lao ra. ai = true: không cần đang chạy / đúng hướng (tự quay)
    bool OutDiveTarget(bool ai, out Wrestler v, out Vector3 n)
    {
        v = null; n = Vector3.forward;
        if (MatchOver || !IsFree || onApron || onFloor || onTop || onTable != null || heldProp != null || baked == null) return false;
        if (!ai && !running) return false;
        if (Cage.Type == Cage.Steel) return false;                       // lồng thép chắn ngay mép đài
        Vector3 dir = new Vector3(moveInput.x, 0f, moveInput.y);
        dir = dir.sqrMagnitude > 0.09f ? dir.normalized : Flat(transform.forward).normalized;
        var mm = MatchManager.Instance;
        if (noTarget && mm != null)
        {
            // mục tiêu trống: người ở ngoài gần hướng chạy nhất
            float best = 0.5f;
            foreach (var f in mm.Fighters)
            {
                if (f == this || !OutDiveOk(f) || IsAlly(f)) continue;
                float dt = Vector3.Dot(dir, Flat(f.transform.position - transform.position).normalized);
                if (dt > best) { best = dt; v = f; }
            }
        }
        else if (OutDiveOk(opponent)) v = opponent;
        if (v == null) return false;
        Vector3 vp = Flat(v.transform.position), p = Flat(transform.position);
        float bd = ai ? -2f : 0.5f; bool any = false;
        for (int i = 0; i < 4; i++)
        {
            Vector3 c = i == 0 ? Vector3.right : i == 1 ? Vector3.left : i == 2 ? Vector3.forward : Vector3.back;
            float r = Vector3.Dot(vp, c);
            if (r < FloorMin - 0.15f || r > RopeR + Tune.OutDiveMaxOut) continue;
            if (Cage.Type == Cage.Hiac && r > Cage.HiacE - 0.1f) continue;   // Đ ở ngoài vách Hell in a Cell
            float d = Vector3.Dot(ai ? (vp - p).normalized : dir, c);
            if (d > bd) { bd = d; n = c; any = true; }
        }
        if (!any) return false;
        return ai || Vector3.Angle(dir, vp - p) <= 60f;
    }

    // Đ hợp lệ: đang đứng ở sàn ngoài (không ở apron / trong đài / nằm / trên bàn / đang bị người khác giữ)
    static bool OutDiveOk(Wrestler f)
    {
        return f != null && f.Alive && f.onFloor && !f.onRoof && !f.onApron && !f.onTop && f.onTable == null && !f.scripted && f.CanBeHit && f.State != WState.OnTop;
    }

    public bool OutDiveReady() { return OutDiveTarget(false, out _, out _); }

    public bool TryOutDive(bool ai = false)
    {
        if (!OutDiveTarget(ai, out var v, out var n)) return false;
        var m = outDiveMove ?? MoveDef.OdSuicideDive;
        var bm = BakedMove.Load(m.baked);
        if (bm == null) { Debug.LogWarning("[Lao ra ngoài] Thiếu Resources/Moves/" + m.baked + ".txt"); return false; }
        if (v != opponent) opponent = v;
        StartCoroutine(OutDiveRoutine(m, bm, v, n));
        return true;
    }

    // AI: thỉnh thoảng, khi có đủ đà
    public bool AiOutDive()
    {
        if (!OutDiveTarget(true, out var v, out var n)) return false;
        float dist = RopeR - Vector3.Dot(Flat(transform.position), n);
        if (dist < 1.6f || Mathf.Abs(OutLat(v.transform.position, n) - OutLat(transform.position, n)) > dist) return false;
        return TryOutDive(true);
    }

    static Vector3 OutAlong(Vector3 n) => Mathf.Abs(n.x) > 0.5f ? Vector3.forward : Vector3.right;
    static float OutLat(Vector3 p, Vector3 n) => Vector3.Dot(p, OutAlong(n));

    IEnumerator OutDiveRoutine(MoveDef m, BakedMove bm, Wrestler v, Vector3 n)
    {
        State = WState.Attacking;
        attackKind = 8;
        animSerial++;
        running = false;
        knockVel = Vector3.zero;
        leanTilt = 0f;
        outDiving = true;
        outBm = bm;
        Vector3 al = OutAlong(n);
        float sc = baked.Scale > 0.1f ? baked.Scale : 1f;
        float Need(float f) => -bm.SamplePelvis(0, f).z * sc;      // hông P cách dây bao xa ở khung f
        float Dist() => RopeR - Vector3.Dot(transform.position, n);
        float dist0 = Dist();

        // 1. Chạy tiếp tới đúng cự ly
        bool hand = m.takeoff > 30f;                               // Handspring Moonsault: đoạn chạy đà dài
        bool shortRun = hand && dist0 < Need(0f) - 0.1f;
        bool near = shortRun && dist0 < 1.3f;
        float need = Need(near ? HandspringNearF : shortRun ? HandspringShortF : 0f);
        outRun = true;
        for (float t = 0f; t < 3f && Dist() > need; t += Time.deltaTime)
        {
            if (!OutDiveOk(v))
            {
                Debug.Log("[Lao ra ngoài] " + displayName + ": " + m.name + " - huỷ, " + v.displayName + " không còn đứng ở sàn ngoài");
                outRun = false; outDiving = false; attackKind = 0; State = WState.Idle;
                yield break;
            }
            float left = Dist() - need, lat = OutLat(transform.position, n);
            float want = Mathf.Clamp(Mathf.Clamp(OutLat(v.transform.position, n), -3.3f, 3.3f), lat - left * 0.8f, lat + left * 0.8f);
            Vector3 to = n * left + al * (want - lat);
            if (to.sqrMagnitude < 0.0001f) break;
            to.Normalize();
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 720f * Time.deltaTime);
            transform.position += to * Mathf.Min(moveSpeed * 2.2f * Time.deltaTime, left / Mathf.Max(0.3f, Vector3.Dot(to, n)));
            yield return null;
        }
        outRun = false;
        if (MatchOver) { outDiving = false; attackKind = 0; yield break; }

        // 2. Khung vào clip
        float dist = Dist(), f0;
        if (shortRun)
        {
            // quay lưng thật nhanh rồi chống tay lộn ngược
            f0 = near ? HandspringNearF : HandspringShortF;
            Quaternion q0 = transform.rotation, q1 = Quaternion.LookRotation(-n);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.14f)
            {
                transform.rotation = Quaternion.Slerp(q0, q1, t);
                yield return null;
            }
            transform.rotation = q1;
        }
        else
        {
            f0 = 0f;
            while (f0 < m.takeoff - 5f && Need(f0) > dist + 0.05f) f0 += 1f;   // đang gần dây hơn: vào giữa đoạn chạy đà
        }

        var pa = DiveAnchor(ref outPAnchor, name + "_OutP");
        var va = DiveAnchor(ref outVAnchor, name + "_OutV");
        Quaternion R = Quaternion.LookRotation(n);
        float x0 = bm.SamplePelvis(0, f0).x * sc;                  // +X của clip = bên phải khi nhìn ra ngoài
        float lat0 = Mathf.Clamp(OutLat(transform.position - R * Vector3.right * x0, n), -3.5f, 3.5f);
        Vector3 base0 = n * RopeR + al * lat0;                     // gốc clip = chân dây, độ cao sàn nhà thi đấu
        // đứng gần dây hơn chỗ của clip: chờ tại chỗ (chạy đà ngắn) cho tới khi clip đuổi kịp, không bao giờ giật lùi
        float zStart = -dist;
        float Wait(float f) => f >= m.ropeFrame - 1f ? 0f : Mathf.Max(0f, zStart - bm.SamplePelvis(0, f).z * sc);
        pa.SetPositionAndRotation(base0 + n * Wait(f0), R);
        attackKind = 4;
        animSerial++;
        scripted = true;
        float frame = f0, fps = bm.fps;
        baked.Play(bm, 0, pa, 0.12f);
        baked.frame = f0;
        baked.correction = baked.SnapPelvis - baked.BakedPelvisWorld();
        baked.correctionHold = f0;
        baked.correctionEnd = Mathf.Max(f0 + 3f, m.ropeFrame - 2f);   // hết lệch TRƯỚC khi qua dây
        float outV = Vector3.Dot(v.transform.position, n) - RopeR;

        // 3. Bay
        bool launched = false, hit = false, missed = false;
        Vector3 shift = Vector3.zero, slide = Vector3.zero;
        float resid = 0f, drop = 0f;
        while (frame < m.bakedEnd)
        {
            aimedFlightT = Time.time;
            frame += Time.deltaTime * fps;
            if (!launched && frame >= m.takeoff) { launched = true; Sfx.Whoosh(); Crowd.Excite(); }
            // chỉ nhắm theo Đ sau khi đã qua dây
            if (!hit && !missed && frame > m.ropeFrame + 1f)
            {
                Vector3 off = Flat(v.transform.position) - (base0 + n * (OutDY * sc));
                Vector3 want = n * Mathf.Clamp(Vector3.Dot(off, n), -0.25f, 0.35f) + al * Mathf.Clamp(Vector3.Dot(off, al), -Tune.OutDiveSteer, Tune.OutDiveSteer);
                float u = Mathf.Clamp01((frame - m.ropeFrame - 1f) / Mathf.Max(1f, m.bakedImpact - m.ropeFrame - 1f));
                shift = want * (u * u * (3f - 2f * u));
                resid = (off - want).magnitude;
            }
            if (!onFloor && Vector3.Dot(baked.BakedPelvisWorld(), n) > MatEdgeR) { onApron = false; onFloor = true; selfOutT = Time.time; }
            if (!hit && !missed && frame >= m.bakedImpact)
            {
                if (OutDiveOk(v) && resid <= Tune.OutDiveHitRadius)
                {
                    hit = true;
                    v.StopAllCoroutines();
                    v.whipped = false;
                    v.knockVel = Vector3.zero;
                    v.State = WState.Held; v.opponent = this;
                    v.scripted = true;
                    v.escapeMeter = 0f;
                    v.throwTilt = 0f;
                    va.SetPositionAndRotation(base0 + shift, R);
                    v.baked.Play(bm, 1, va, 0.08f);
                    v.baked.frame = frame;
                    // Đ đang đứng lệch chỗ trong clip một chút: bị húc đẩy dần về đúng chỗ
                    v.baked.correction = Flat(v.transform.position) - Flat(v.baked.BakedPelvisWorld());
                    v.baked.correctionHold = frame;
                    v.baked.correctionEnd = frame + 8f;
                    v.Damage(m.damage * DamageMult);
                    v.hitPop = 1f;
                    Sfx.Hit(); Sfx.Slam();
                    CameraRig.Shake(m.shake);
                    Crowd.Excite();
                    Say(m.name.ToUpper() + "!");
                    TableImpact(m, v, 2, v.baked.BakedPelvisWorld(), baked.BakedPelvisWorld());
                    slide = al * OutLaneSlide(n, lat0 + OutLat(shift, n));
                    // Đ nằm không chạm rào, P đứng dậy không lún vào thành đài
                    float rs = RopeR + Vector3.Dot(shift, n), rd = rs + bm.SamplePelvis(1, m.bakedEnd).z * sc, rp = rs + bm.SamplePelvis(0, m.bakedEnd).z * sc;
                    slide += n * (rd > LaneMax - 0.03f ? LaneMax - 0.03f - rd : Mathf.Max(0f, FloorMin + 0.05f - rp));
                }
                else
                {
                    missed = true;
                    drop = Mathf.Max(0f, bm.SamplePelvis(0, m.landFrame).y * sc - 0.14f);   // clip nằm trên người Đ: không có Đ thì rơi hẳn xuống sàn
                    slide = al * OutLaneSlide(n, lat0 + OutLat(shift, n));
                    float r = RopeR + Vector3.Dot(shift, n) + bm.SamplePelvis(0, m.landFrame).z * sc;
                    slide += n * (Mathf.Clamp(r, FloorMin + 0.2f, LaneMax - 0.1f) - r);
                }
                Debug.Log("[Lao ra ngoài] " + displayName + ": " + m.name + " - bấm lúc cách dây " + dist0.ToString("0.00") + " m, vào khung " + f0.ToString("0") + (shortRun ? " (thiếu đà)" : "")
                    + ", " + v.displayName + " cách dây " + outV.ToString("0.00") + " m -> " + (hit ? "TRÚNG" : "HỤT") + " (lệch " + resid.ToString("0.00") + " m)");
            }
            float s = hit || missed ? Mathf.Clamp01((frame - m.bakedImpact) / Mathf.Max(1f, m.landFrame - m.bakedImpact)) : 0f;
            s = s * (2f - s);
            pa.position = base0 + n * Wait(frame) + shift + slide * s + Vector3.down * (drop * s);
            baked.frame = frame;
            if (hit)
            {
                va.position = base0 + shift + slide * s;
                v.baked.frame = frame;
                Vector3 vq = v.baked.BakedPelvisWorld();
                v.transform.position = new Vector3(vq.x, v.FloorY, vq.z);
            }
            Vector3 pel = baked.BakedPelvisWorld();
            transform.position = new Vector3(pel.x, onFloor ? 0f : GroundY, pel.z);
            if (missed && frame >= m.landFrame) { OutDiveMissed(m); yield break; }
            yield return null;
        }

        // 4. Xong: P đứng ở lối đi nhìn Đ, Đ nằm dọc lối đi
        onApron = false; onFloor = true;
        if (hit && v.State == WState.Held && v.opponent == this)
        {
            Vector3 vr = PlaceInZone(v.baked.BakedPelvisWorld(), 2);
            Vector3 hd = v.baked.HeadDirFlat();
            v.transform.position = vr;
            if (hd.sqrMagnitude > 0.01f) v.transform.rotation = Quaternion.LookRotation(-hd);
            v.scripted = false;
            v.throwTilt = 0f;
            v.prone = false;
            v.lie = 1f;
            v.landedFromThrow = true;
            v.AnchorHips(vr);
            v.GoDown(m.downTime);
            v.baked.Stop(0.3f);
        }
        transform.position = PlaceInZone(baked.BakedPelvisWorld(), 2);
        transform.rotation = R;
        EndOutDive(0.2f);
        if (State == WState.Attacking) State = WState.Idle;
    }

    // Cần trượt dọc lối đi bao nhiêu để hai người nằm (dài ~1.8 m) không xuyên bậc thép / bàn đang đặt, không chạm góc rào
    float OutLaneSlide(Vector3 n, float lat)
    {
        const float body = 0.95f;
        Vector3 al = OutAlong(n);
        float x = lat;
        foreach (var o in PropManager.All)
        {
            if (o == null || !o.Blocking || o.zone != 2) continue;
            float r = Vector3.Dot(o.transform.position, n);
            if (r < RopeR || r > LaneMax + 0.4f) continue;
            float half = Mathf.Abs(Vector3.Dot(o.transform.right, al)) * o.HalfLen + Mathf.Abs(Vector3.Dot(o.transform.forward, al)) * o.HalfWid;
            float c = OutLat(o.transform.position, n), gap = half + body;
            if (Mathf.Abs(x - c) >= gap) continue;
            x = c + (x >= c ? gap : -gap);
        }
        x = Mathf.Clamp(x, -4.9f, 4.9f);
        return Mathf.Clamp(x - lat, -Tune.OutDiveMaxSlide, Tune.OutDiveMaxSlide);
    }

    void OutDiveMissed(MoveDef m)
    {
        onApron = false; onFloor = true;
        Vector3 hd = baked.HeadDirFlat();
        Vector3 p = PlaceInZone(baked.BakedPelvisWorld(), 2);
        transform.position = p;
        if (hd.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(-hd);
        prone = m.diveProne;
        landedFromThrow = true;
        AnchorHips(p);
        EndOutDive(0.25f);
        Sfx.Slam();
        CameraRig.Shake(0.35f);
        HP = Mathf.Max(0f, HP - Tune.OutDiveMissDmg);
        balance = Mathf.Max(0f, balance - Tune.TopMissBalance);
        lie = 1f;
        GoDown(Tune.OutDiveMissDown);
        Say(displayName + " LAO HỤT RA NGOÀI!");
    }

    void EndOutDive(float fade)
    {
        outDiving = false; outRun = false; outBm = null;
        scripted = false;
        attackKind = 0;
        baked.correction = Vector3.zero;
        baked.Stop(fade);
    }

    // An toàn: đang chạy đà / đang bay mà bị ngắt (bị đánh, hết fall)
    void TickOutDive()
    {
        if (!outDiving || State == WState.Attacking) return;
        outDiving = false; outRun = false;
        if (baked != null && outBm != null && baked.Current == outBm)
        {
            transform.position = PlaceInZone(baked.BakedPelvisWorld(), onFloor ? 2 : 0);
            baked.correction = Vector3.zero;
            baked.Stop(0.25f);
            if (State != WState.Held && State != WState.BeingThrown && State != WState.Pinned) scripted = false;
        }
        outBm = null;
    }

    // ---------- Đòn lăn đi xa (MoveDef.travels) ----------
    bool travelOn;
    Vector3 travelP0, travelShift;
    Quaternion travelR0;
    float travelYaw, travelF0;

    // Tính trước đường lăn của cả hai từ khung f0 tới hết đòn; ra khỏi vùng cho phép thì dời (trong đài) hoặc xoay dọc apron / lối đi + dời
    void PlanTravel(MoveDef m, BakedMove bm, float f0, Wrestler v)
    {
        travelOn = false;
        if (!m.travels) return;
        travelP0 = transform.position; travelR0 = transform.rotation; travelF0 = f0;
        Vector3 n = EdgeNormal(Flat(travelP0), out _);
        Vector3 al = OutAlong(n);
        bool corridor = onFloor && (ArenaLayout.CorridorSide(travelP0) != 0 || ArenaLayout.InFront(travelP0));
        float bestCost = 1e9f; travelYaw = 0f; travelShift = Vector3.zero;
        bool ring = !onApron && !onFloor;
        for (int k = 0; k <= 24; k++)
        {
            float yaw = (k % 2 == 0 ? 1f : -1f) * ((k + 1) / 2) * 15f;
            Quaternion R = travelR0 * Quaternion.Euler(0f, yaw, 0f);
            float ln = 1e9f, hn = -1e9f, la = 1e9f, ha = -1e9f, dev = 0f;
            for (float f = f0; f <= m.bakedEnd; f += 4f)
                for (int c = 0; c < 2; c++)
                {
                    Vector3 s = bm.SamplePelvis(c, f) * (c == 0 ? baked.Scale : v.baked.Scale);
                    Vector3 q = Flat(travelP0) + R * new Vector3(s.x, 0f, s.z);
                    float a = Vector3.Dot(q, n), b = Vector3.Dot(q, al);
                    ln = Mathf.Min(ln, a); hn = Mathf.Max(hn, a); la = Mathf.Min(la, b); ha = Mathf.Max(ha, b);
                    if (corridor) dev = Mathf.Max(dev, Flat(ArenaLayout.ClampFloor(q, outCell) - q).magnitude);
                }
            float sn, sa, over;
            if (ring)
            {
                const float L = RingHalf - 0.4f;
                sn = Fit(ln, hn, -L, L, out float o1); sa = Fit(la, ha, -L, L, out float o2); over = o1 + o2;
            }
            else if (corridor) { sn = sa = 0f; over = dev; }
            else
            {
                float r0 = onApron ? RopeR + 0.05f : LaneMin, r1 = onApron ? MatEdgeR - 0.05f : LaneMax, L = onApron ? 4.5f : LaneMax - 0.6f;
                sn = Fit(ln, hn, r0, r1, out float o1); sa = Fit(la, ha, -L, L, out float o2); over = o1 + o2;
            }
            float cost = over * 10f + Mathf.Abs(yaw) / 180f + (Mathf.Abs(sn) + Mathf.Abs(sa)) * 0.1f;
            if (cost < bestCost - 0.001f) { bestCost = cost; travelYaw = yaw; travelShift = n * sn + al * sa; }
            if (k == 0 && over < 0.01f && travelShift.sqrMagnitude < 0.0001f) return;   // đủ chỗ: giữ nguyên
            if (ring) break;                                                             // trong đài rộng: chỉ cần dời
        }
        travelOn = Mathf.Abs(travelYaw) > 0.5f || travelShift.sqrMagnitude > 0.0001f;
        if (travelOn) Debug.Log("[Đòn lăn] " + displayName + " " + m.name + ": sát mép, dời " + travelShift.magnitude.ToString("0.0") + " m, xoay " + Mathf.RoundToInt(travelYaw) + " độ cho khỏi lăn ra ngoài");
    }

    // dời bao nhiêu để đoạn [lo, hi] nằm trong [a, b]; over = phần vẫn thừa ra
    static float Fit(float lo, float hi, float a, float b, out float over)
    {
        over = Mathf.Max(0f, (hi - lo) - (b - a));
        if (over > 0f) return (a + b) * 0.5f - (lo + hi) * 0.5f;
        return lo < a ? a - lo : hi > b ? b - hi : 0f;
    }

    void ApplyTravel(float frame, Wrestler v)
    {
        if (!travelOn) return;
        float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((frame - travelF0) / 12f));
        transform.SetPositionAndRotation(travelP0 + travelShift * u, travelR0 * Quaternion.Euler(0f, travelYaw * u, 0f));
        PlaceBakedVictim(v);
    }
}
