using System.Collections;
using UnityEngine;

// u46 (22/12/2026): HIỆU ỨNG ĐỢT 2 (batch 44, Blender\Fx) + THẾ PIN MỚI (pin_cover_v1). Xuất bằng Blender\export_new23.py.
//   FxStaggerFront / FxStaggerRear : Big strike trúng mà còn Thăng bằng -> loạng choạng (trúng trước = lùi, trúng sau lưng = chúi tới)
//   FxOverRopeToApron              : trong đài sát dây hết Thăng bằng vì Big / Running strike -> lộn qua dây 3, ĐỨNG lại trên apron
//   FxApronBackflip / FxApronFall  : trên apron hết Thăng bằng: Big / Running strike = lộn ngược xuống sàn (nằm sấp); đòn thường = ngã ngửa xuống sàn
//   FxCrawl                         : nằm sàn, Thăng bằng từ 30% tới chưa đầy: mũi tên = bò (lặp khung 14-38)
//   PinCover                        : X đè người nằm ngửa = nhào nằm đè ngang ngực + móc chân (giữ khung 12-46 lúc đếm, thoát thì buông 46-60)
// Toạ độ Fx trong Blender: ring phía +Y, dây y -2.7, mép apron y -3.6 (z 0), sàn ngoài z -1.05.
public partial class Wrestler
{
    // ---------- Loạng choạng ----------
    public bool TryStaggerFx(bool fromBehind, Quaternion attackR)
    {
        if (baked == null || onApron) return false;
        var bm = BakedMove.Load(fromBehind ? "FxStaggerRear" : "FxStaggerFront");
        if (bm == null) return false;
        // Blender: người choáng nhìn +Y. Trúng trước mặt: nhìn về người đánh, lùi về -Y. Trúng sau lưng: nhìn theo hướng đòn, chúi tới +Y.
        Quaternion R = fromBehind ? attackR : attackR * Quaternion.Euler(0f, 180f, 0f);
        StartCoroutine(StaggerFxRoutine(bm, R));
        Debug.Log("[Fx] " + displayName + " loạng choạng (" + (fromBehind ? "sau lưng" : "trước mặt") + ")");
        return true;
    }

    IEnumerator StaggerFxRoutine(BakedMove bm, Quaternion R)
    {
        int z = onFloor ? 2 : 0;
        State = WState.Stunned;
        stateTimer = 99f;
        scripted = true;
        knockVel = Vector3.zero;
        transform.rotation = R;
        float last = bm.frames - 1, sc = baked.Scale;
        Vector3 d = bm.SamplePelvis(0, last) - bm.SamplePelvis(0, 3f); d.y = 0f;
        Vector3 tgt = PlaceInZone(transform.position + R * (d * sc), z);
        tgt.y = transform.position.y;
        yield return FxPlay(bm, R, 0f, 0f, true, tgt, 3f, last, 1f, f => State != WState.Stunned, true);
        if (fxAborted) yield break;
        scripted = false;
        stateTimer = 0f;
        if (State == WState.Stunned) State = WState.Idle;
    }

    // ---------- Trên apron hết Thăng bằng: rơi xuống sàn ngoài ----------
    public bool TryApronFallFx(bool backflip)
    {
        if (!onApron || baked == null || MatchOver || Cage.SteelBlocks(transform.position)) return false;   // u47: lồng thép chặn
        var bm = BakedMove.Load(backflip ? "FxApronBackflip" : "FxApronFall");
        if (bm == null) return false;
        StartCoroutine(ApronFallRoutine(bm, backflip));
        return true;
    }

    IEnumerator ApronFallRoutine(BakedMove bm, bool backflip)
    {
        State = WState.Held;
        scripted = true;
        edgeSafe = true;
        pendingPushOut = false;
        knockVel = Vector3.zero;
        Vector3 p = Flat(transform.position);
        float along;
        Vector3 n = EdgeNormal(p, out along);
        Quaternion R = Quaternion.LookRotation(-n);   // Blender: đứng trên apron nhìn vào đài (+Y)
        float last = bm.frames - 1, sc = baked.Scale;
        float outD = (bm.SamplePelvis(0, 3f).z - bm.SamplePelvis(0, last).z) * sc;   // đi ra ngoài bao xa (z Unity = y Blender)
        float r = Mathf.Abs(n.x) > 0.5f ? Mathf.Abs(p.x) : Mathf.Abs(p.z);
        float r2 = Mathf.Clamp(r + outD, FloorMin + 0.2f, LaneMax - 0.2f);
        Vector3 tgt = Side(n, r2, along); tgt.y = 0f;
        Say(backflip ? displayName + " lộn ngược xuống sàn!" : displayName + " ngã khỏi apron!");
        Debug.Log("[Fx] " + displayName + (backflip ? " lộn ngược từ apron xuống sàn" : " ngã từ apron xuống sàn"));
        yield return FxPlay(bm, R, 0f, -1.05f, true, tgt, 3f, last, 1f, null, false);
        onApron = false;
        onFloor = true;
        transform.position = tgt;
        // nằm: đầu = -forward. Backflip: nằm sấp, đầu hướng vào đài. Ngã thường: nằm ngửa, đầu hướng ra ngoài.
        transform.rotation = Quaternion.LookRotation(backflip ? n : -n);
        prone = backflip;
        lie = 1f;
        landedFromThrow = true;
        scripted = false;
        AnchorHips(tgt);
        GoDown(1.4f);
        Sfx.Slam();
        CameraRig.Shake(0.35f);
        if (baked.Current == bm) { baked.correction = Vector3.zero; baked.Stop(0.3f); }
    }

    // ---------- u49: trên apron, bị Big / Running strike từ NGOÀI (hướng đòn vào đài) đến hết Thăng bằng: lộn qua dây VÀO đài ----------
    // Dùng FxStrikeOverRope chạy theo chiều ngược lại (trong Blender: từ đài qua dây ra apron; ở đây xoay 180° nên từ apron qua dây vào đài).
    public bool TryApronIntoRingFx(Quaternion attackR)
    {
        if (!onApron || baked == null || MatchOver) return false;
        Vector3 p = Flat(transform.position);
        float along;
        Vector3 n = EdgeNormal(p, out along);
        if (Vector3.Dot(attackR * Vector3.forward, -n) < 0.5f) return false;   // đòn không hướng vào đài
        var bm = BakedMove.Load("FxStrikeOverRope");
        if (bm == null) return false;
        StartCoroutine(ApronIntoRingRoutine(bm, n, along));
        return true;
    }

    IEnumerator ApronIntoRingRoutine(BakedMove bm, Vector3 n, float along)
    {
        State = WState.Held;
        scripted = true;
        throwTilt = 0f;
        whipped = false;
        knockVel = Vector3.zero;
        pendingPushOut = false;
        Quaternion R = Quaternion.LookRotation(n);   // Blender -Y (hướng bay qua dây) = vào đài
        Vector3 tgt = Side(n, RingHalf - 1.0f, Mathf.Clamp(along, -(RingHalf - 0.6f), RingHalf - 0.6f));
        tgt.y = GroundY;
        Say(displayName + " bay vào đài!");
        Debug.Log("[Fx] " + displayName + " trên apron bị đánh bay qua dây vào đài");
        yield return FxPlay(bm, R, 0f, 0f, true, tgt, 5f, bm.frames - 1, 1f, null, false);
        onApron = false;
        onFloor = false;
        transform.position = tgt;
        transform.rotation = Quaternion.LookRotation(R * Vector3.right);
        prone = true;
        lie = 1f;
        landedFromThrow = true;
        scripted = false;
        AnchorHips(tgt);
        GoDown(1.6f);
        if (baked.Current == bm) { baked.correction = Vector3.zero; baked.Stop(0.3f); }
    }

    // ---------- Bò ----------
    [System.NonSerialized] public bool crawling;
    public bool TryCrawl(Vector3 dir)
    {
        if (crawling || baked == null || State != WState.Down || onTable != null || (onApron && !edgeSafe)) return false;
        var bm = BakedMove.Load("FxCrawl");
        if (bm == null) return false;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return false;
        StartCoroutine(CrawlRoutine(bm, dir.normalized));
        return true;
    }

    IEnumerator CrawlRoutine(BakedMove bm, Vector3 dir)
    {
        crawling = true;
        scripted = true;
        int z = onFloor ? 2 : onApron ? 1 : 0;
        Quaternion R = Quaternion.LookRotation(dir);   // Blender: bò về +Y (đầu đi trước)
        if (isPlayer) Debug.Log("[Fx] " + displayName + " bò");
        bool Stop(float f)
        {
            if (State != WState.Down) return true;
            if (isPlayer && moveInput.sqrMagnitude < 0.2f && f >= 13f) return true;
            if (Tune.RollEnabled && balance >= MaxBalance - 0.5f) return true;   // u58: tắt lăn thì đầy Thăng bằng vẫn bò tiếp được
            Vector3 q = transform.position;
            return (PlaceInZone(q, z) - q).sqrMagnitude > 0.0004f;   // tới mép khu (dây / mép apron / rào): dừng
        }
        yield return FxPlay(bm, R, 0f, 0f, false, Vector3.zero, 0f, 13f, 1f, Stop, false);
        while (!fxAborted && State == WState.Down)
        {
            if (isPlayer && moveInput.sqrMagnitude > 0.3f)
            {
                Vector3 nd = new Vector3(moveInput.x, 0f, moveInput.y).normalized;
                if (Vector3.Angle(nd, R * Vector3.forward) > 60f) break;   // đổi hướng hẳn: dừng bò
            }
            yield return FxPlay(bm, R, 0f, 0f, false, Vector3.zero, 13f, 37f, 1f, Stop, false);
        }
        if (State == WState.Down)
        {
            Vector3 pos = PlaceInZone(baked.BakedPelvisWorld(), z);
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(-(R * Vector3.forward));   // nằm sấp, đầu theo hướng bò
            prone = true;
            lie = 1f;
            landedFromThrow = true;
            AnchorHips(pos);
            if (baked.Current == bm) { baked.correction = Vector3.zero; baked.Stop(0.3f); }
        }
        scripted = false;
        crawling = false;
    }

    // ---------- Thế PIN mới ----------
    Transform pinAnchor;
    bool pinCoverEnding;
    BakedMove pinCoverBm;
    bool TryPinCover()
    {
        var v = opponent;
        if (v == null || baked == null || v.baked == null || v.prone) return false;
        var bm = BakedMove.Load("PinCover");
        if (bm == null) return false;
        pinCoverBm = bm;
        StartCoroutine(PinCoverRoutine(bm, v));
        return true;
    }

    IEnumerator PinCoverRoutine(BakedMove bm, Wrestler v)
    {
        if (pinAnchor == null) pinAnchor = new GameObject(name + "_PinAnchor").transform;
        Vector3 head = v.LyingHeadDir(); head.y = 0f;
        if (head.sqrMagnitude < 0.01f) head = -v.transform.forward;
        Quaternion R = Quaternion.LookRotation(head.normalized);   // Blender: Đ nằm ngửa đầu +Y, P ở phía -X
        float sc = v.baked.Scale;
        Vector3 vp0 = bm.SamplePelvis(1, 0f);
        Vector3 vpos = v.transform.position;
        Vector3 anchor = vpos - R * new Vector3(vp0.x * sc, 0f, vp0.z * sc);
        anchor.y = vpos.y;
        pinAnchor.SetPositionAndRotation(anchor, R);
        baked.Play(bm, 0, pinAnchor, 0.15f);
        v.baked.Play(bm, 1, pinAnchor, 0.2f);
        scripted = true;
        pinCoverEnding = false;
        float f = 0f, fps = bm.fps;
        const float pinF = 11f, loopEnd = 45f, outEnd = 59f;
        while (State == WState.Pinning && v.State == WState.Pinned)
        {
            f += Time.deltaTime * fps;
            if (f > loopEnd) f = pinF + (f - loopEnd);   // giữ thế: lặp khung 12-46 (nhịp thở nhẹ)
            baked.frame = f;
            v.baked.frame = f < pinF ? f : Mathf.Clamp(f + v.KickShake, pinF, loopEnd);   // u58: giật người khi gượng
            Vector3 pw = baked.BakedPelvisWorld();
            transform.position = new Vector3(pw.x, anchor.y, pw.z);
            yield return null;
        }
        if (MatchOver) yield break;
        // Đ thoát: Đ nằm lại tại chỗ; P buông ra, chống gối, đứng dậy (khung 46-60)
        if (v.baked.Current == bm)
        {
            Vector3 vr = PlaceInZone(v.baked.BakedPelvisWorld(), v.onFloor ? 2 : v.onApron ? 1 : 0);
            v.lie = 1f;
            v.landedFromThrow = true;
            v.AnchorHips(vr);
            v.baked.Stop(0.3f);
        }
        if (baked.Current == bm)
        {
            pinCoverEnding = true;
            knockVel = Vector3.zero;
            for (f = Mathf.Max(f, loopEnd); f < outEnd; f += Time.deltaTime * fps * 1.3f)
            {
                baked.frame = f;
                Vector3 pw = baked.BakedPelvisWorld();
                transform.position = new Vector3(pw.x, anchor.y, pw.z);
                yield return null;
            }
            transform.position = PlaceInZone(transform.position, onFloor ? 2 : onApron ? 1 : 0);
            baked.Stop(0.2f);
            pinCoverEnding = false;
            if (State == WState.Stunned) { State = WState.Idle; stateTimer = 0f; }
        }
        scripted = false;
    }

    // An toàn: bị cắt ngang (người thứ 3 đánh, hết trận...) mà hoạt ảnh pin vẫn chạy thì thả ra
    void TickPinCover()
    {
        if (baked == null || pinCoverBm == null || baked.Current != pinCoverBm) return;
        if (State == WState.Pinning || State == WState.Pinned || pinCoverEnding || MatchOver) return;
        baked.Stop(0.3f);
        if (State != WState.Down) scripted = false;
    }
}
