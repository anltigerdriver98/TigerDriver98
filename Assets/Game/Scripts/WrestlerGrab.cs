using System.Collections;
using UnityEngine;

// u49 (22/12/2026): GRAB mới (batch46, Blender\Fx\basic_grab_v1 + basic_grab_miss_v1, xuất bằng export_new26.py -> Moves/BsGrab, BsGrabMiss).
//   BsGrab: khung 0-7 hạ người vươn 2 tay · 10 BẮT (tay phải vòng gáy, tay trái chộp bắp tay Đ) · 12-18 kéo Đ về · 19-67 vòng lặp GIỮ (idle).
//   BsGrabMiss: khung 0-7 giống hệt BsGrab (game rẽ nhánh ở khung 7) · chộp hụt, chúi người, đứng thủ ở khung 33.
// u52: ôm SAU LƯNG (rear waist lock) dùng BsRearGrab2, cùng mốc khung với BsGrab. Thiếu file thì dùng cách cũ.
// Khi giữ: mũi tên = đi cùng Đ và XOAY cả hai theo hướng đi (đẩy tới / kéo lùi); trên ramp / cầu thang cũng đi được.
// P đứng trên apron grab Đ trong đài: kéo Đ ra apron rồi giữ thế trên apron (đòn ra sau đó tính là đòn trên apron).
public partial class Wrestler
{
    const float GrabCatchF = 10f, GrabBranchF = 7f, GrabPullEndF = 19f, GrabLoopEndF = 67f;
    BakedMove grabReachBm;
    [System.NonSerialized] public bool grabNewLoop;   // vòng lặp giữ đang dùng BsGrab (19-67) thay BsFrontGrab

    // TryGrapple gọi: true = đã bắt đầu grab mới (có hoạt ảnh vươn tay)
    bool TryAnimatedGrab()
    {
        if (baked == null || opponent == null) return false;
        Vector3 d = Flat(opponent.transform.position - transform.position);
        bool rear = d.sqrMagnitude > 0.0001f && Vector3.Angle(opponent.transform.forward, -d) > 110f;
        var bm = BakedMove.Load(rear ? "BsRearGrab2" : "BsGrab");
        if (bm == null) return false;
        StartCoroutine(GrabReachRoutine(bm));
        return true;
    }

    // Grab hụt (không ai trong tầm): vẫn vươn tay rồi chúi người
    bool TryAnimatedWhiff()
    {
        if (baked == null) return false;
        var miss = BakedMove.Load("BsGrabMiss");
        if (miss == null) return false;
        StartCoroutine(GrabMissRoutine(miss, 0f));
        return true;
    }

    Transform grabAnchor;
    void PlaceGrabAnchor(BakedMove bm, float f, Quaternion R)
    {
        if (grabAnchor == null) grabAnchor = new GameObject(name + "_GrabAnchor").transform;
        float sc = baked.Scale;
        Vector3 p = bm.SamplePelvis(0, f);
        Vector3 a = transform.position - R * new Vector3(p.x * sc, 0f, p.z * sc);
        a.y = transform.position.y;
        grabAnchor.SetPositionAndRotation(a, R);
    }

    IEnumerator GrabReachRoutine(BakedMove bm)
    {
        var v = opponent;
        State = WState.Attacking;
        attackKind = 11;
        animSerial++;
        scripted = true;
        running = false;
        Vector3 d = Flat(v.transform.position - transform.position);
        Quaternion R = Quaternion.LookRotation(d.sqrMagnitude > 0.0001f ? d.normalized : Flat(transform.forward).normalized);
        transform.rotation = R;
        PlaceGrabAnchor(bm, 0f, R);
        baked.Play(bm, 0, grabAnchor, 0.1f);
        grabReachBm = bm;
        Sfx.Whoosh();
        float f = 0f, spd = bm.fps / Mathf.Max(0.6f, TimeMult);
        while (f < GrabBranchF)
        {
            f += Time.deltaTime * spd;
            baked.frame = Mathf.Min(f, GrabBranchF);
            FollowPelvis();
            yield return null;
        }
        // rẽ nhánh: Đ còn trong tầm, trước mặt, bắt được không?
        Vector3 rel = Flat(v.transform.position - transform.position);
        bool ok = v.Alive && v.CanBeGrappled && !CellSeparates(v) && rel.magnitude < Tune.GrabCatchRange && Vector3.Angle(transform.forward, rel) < 70f && v.onFloor == onFloor && !MatchOver;
        if (!ok)
        {
            var miss = BakedMove.Load("BsGrabMiss");
            if (miss != null) { yield return GrabMissRoutine(miss, GrabBranchF); yield break; }
            baked.Stop(0.2f); grabReachBm = null; scripted = false; attackKind = 0; State = WState.Idle;
            yield break;
        }
        while (f < GrabCatchF)
        {
            f += Time.deltaTime * spd;
            baked.frame = Mathf.Min(f, GrabCatchF);
            FollowPelvis();
            yield return null;
        }
        // BẮT: Đ vào thế bị giữ
        if (!v.Alive || !v.CanBeGrappled) { baked.Stop(0.2f); grabReachBm = null; scripted = false; attackKind = 0; State = WState.Idle; yield break; }
        Vector3 me = Flat(baked.BakedPelvisWorld()); me.y = transform.position.y;
        transform.position = me;
        bool pullToApron = onApron && !v.onApron && !v.onFloor;   // P trên apron, Đ trong đài: kéo Đ ra apron
        scripted = false;
        attackKind = 0;
        BeginGrapple();   // State Grappling / Đ Grappled (StopAllCoroutines: ngắt luôn routine này sau khi xong khung này)
        if (pullToApron) PullOntoApron(v);
        grabNewLoop = true;
        grabPullF = GrabCatchF;   // vòng lặp giữ chạy tiếp từ khung bắt: kéo Đ về (10-18) rồi lặp 19-67
        grabReachBm = null;
        Debug.Log("[Grab] " + displayName + " bắt được " + v.displayName + (pullToApron ? " (kéo ra apron)" : ""));
    }
    float grabPullF = -1f;
    bool tableDoneAtHit;   // u49: đòn đã tính bàn lúc chạm (WrestlerMoves.RunBakedMove) -> FinishBaked không tính lại

    IEnumerator GrabMissRoutine(BakedMove miss, float from)
    {
        State = WState.Attacking;
        attackKind = 11;
        scripted = true;
        if (from <= 0f)
        {
            animSerial++;
            running = false;
            Quaternion R0 = Quaternion.LookRotation(Flat(transform.forward).normalized);
            PlaceGrabAnchor(miss, 0f, R0);
            Sfx.Whoosh();
        }
        // giữ nguyên mốc (khung đầu giống hệt BsGrab nên chuyển file không giật)
        baked.Play(miss, 0, grabAnchor, from > 0f ? 0.05f : 0.1f);
        baked.frame = from;
        grabReachBm = miss;
        float last = miss.frames - 1, f = from, spd = miss.fps / Mathf.Max(0.6f, TimeMult);
        int z = onFloor ? 2 : onApron ? 1 : 0;
        while (f < last)
        {
            f += Time.deltaTime * spd;
            baked.frame = Mathf.Min(f, last);
            FollowPelvis();
            yield return null;
        }
        transform.position = PlaceInZone(transform.position, z);
        baked.Stop(0.2f);
        grabReachBm = null;
        scripted = false;
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
        if (isPlayer) Debug.Log("[Grab] " + displayName + " chộp hụt");
    }

    void FollowPelvis()
    {
        Vector3 pw = baked.BakedPelvisWorld();
        int z = onFloor ? 2 : onApron ? 1 : 0;
        Vector3 q = PlaceInZone(new Vector3(pw.x, transform.position.y, pw.z), z);
        q.y = transform.position.y;
        transform.position = q;
    }

    // Đ đang trong đài sát dây, P trên apron: đưa Đ ra apron cạnh P, P quay ngang theo apron để giữ thế
    void PullOntoApron(Wrestler v)
    {
        Vector3 p = Flat(transform.position);
        float along;
        Vector3 n = EdgeNormal(p, out along);
        float lim = RingHalf - 0.6f;
        float s = along >= 0f ? -1f : 1f;   // kéo Đ về phía giữa cạnh (còn chỗ)
        float a2 = Mathf.Clamp(along + s * 0.85f, -lim, lim);
        Vector3 tp = Side(n, ApronD, a2);
        Vector3 fw = Flat(tp - p);
        fw = fw.sqrMagnitude > 0.0001f ? fw.normalized : new Vector3(-n.z, 0f, n.x);
        transform.rotation = Quaternion.LookRotation(fw);
        v.onApron = true; v.onFloor = false; v.onTop = false;
        Vector3 vp = transform.position + fw * 0.85f; vp.y = GroundY;
        v.transform.position = vp;
        v.transform.rotation = Quaternion.LookRotation(-fw);
        Say("Kéo ra apron!");
    }

    // Thay vòng lặp giữ: gọi từ TickBasicAnims khi grab trước mặt dùng BsGrab. true = đã xử lý
    bool TickNewGrabLoop(Wrestler v, float dt)
    {
        if (!grabNewLoop) return false;
        var bm = BakedMove.Load(grappleRear ? "BsRearGrab2" : "BsGrab");
        if (bm == null) return false;
        if (grabLoopBm != bm || grabLoopVictim != v)
        {
            baked.Play(bm, 0, transform, 0.15f);
            v.baked.Play(bm, 1, transform, 0.2f);
            grabLoopBm = bm; grabLoopVictim = v; grabLoopRear = grappleRear;
            grabLoopF = grabPullF >= 0f ? grabPullF : GrabPullEndF;
            grabPullF = -1f;
        }
        grabLoopF += dt * bm.fps;
        if (grabLoopF > GrabLoopEndF) grabLoopF = GrabPullEndF + (grabLoopF - GrabLoopEndF);
        baked.frame = grabLoopF;
        v.baked.frame = grabLoopF;
        baked.walk = Mathf.MoveTowards(baked.walk, grappleWalk ? 1f : 0f, dt * 5f);
        if (grappleWalk) baked.walkPhase += dt * 9f;
        return true;
    }

    // An toàn: grab bị ngắt (bị đánh...) mà hoạt ảnh vươn tay còn chạy thì thả
    void TickGrabReach()
    {
        if (grabReachBm == null || baked == null) return;
        if (State == WState.Attacking && attackKind == 11) return;
        if (baked.Current == grabReachBm) baked.Stop(0.2f);
        grabReachBm = null;
    }
}
