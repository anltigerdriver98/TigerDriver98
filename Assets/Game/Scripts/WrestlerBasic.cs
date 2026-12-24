using System.Collections;
using UnityEngine;

// Động tác cơ bản làm trong Blender (bs_*): tư thế giữ trước mặt / sau lưng (lặp), vòng ra sau / ra trước.
// Cầm đầu / chân, lật, nhấc dậy: xem WrestlerZones.cs.
public partial class Wrestler
{
    BakedMove grabLoopBm;          // đang phát vòng lặp giữ (BsFrontGrab / BsRearGrab)
    Wrestler grabLoopVictim;
    bool grabLoopRear;
    float grabLoopF;
    [System.NonSerialized] public bool basicSwitching;   // đang chạy BsGrabSwitch
    float heldSince = -99f;          // lúc bắt đầu bị vật / bị giữ (Tune.GrabEscapeLock)
    WState lastHoldState;
    bool EscapeLocked { get { TickHoldTimer(); return Time.time - heldSince < Tune.GrabEscapeLock; } }

    void TickHoldTimer()
    {
        if (State == lastHoldState) return;
        if (State == WState.Grappled || State == WState.Held)
            if (lastHoldState != WState.Grappled && lastHoldState != WState.Held) heldSince = Time.time;
        lastHoldState = State;
    }
    BakedMove switchBm;
    Wrestler switchVictim;
    float switchF;
    bool switchForward;

    // ----- Đợt 2: động tác di chuyển 1 người (bước qua dây, xuống / lên sàn, leo cột) -----
    // Mốc hoạt ảnh đặt sao cho khung đầu khớp chỗ đứng hiện tại; độ lệch còn lại so với điểm đến được kéo dần trong lúc phát.
    // R: hướng +Y của Blender trong game. startFloorZ / endFloorZ: độ cao mặt sàn dưới chân ở khung đầu / cuối (đơn vị Blender).
    Transform soloAnchor;
    IEnumerator SoloBaked(BakedMove bm, Quaternion R, float startFloorZ, float endFloorZ, Vector3 target, Quaternion endRot)
    {
        if (soloAnchor == null) soloAnchor = new GameObject(name + "_SoloAnchor").transform;
        float sc = baked.Scale;
        float last = bm.frames - 1;
        Vector3 p0 = bm.SamplePelvis(0, 0f), pe = bm.SamplePelvis(0, last);
        Vector3 cur = transform.position;
        Vector3 anchor = cur - R * new Vector3(p0.x * sc, startFloorZ * sc, p0.z * sc);
        Vector3 endGround = anchor + R * new Vector3(pe.x * sc, endFloorZ * sc, pe.z * sc);
        soloAnchor.position = anchor;
        soloAnchor.rotation = R;
        baked.Play(bm, 0, soloAnchor, 0.12f);
        baked.correction = target - endGround;
        baked.correctionIn = true;
        baked.correctionStart = 0f;
        baked.correctionEnd = last;
        soloBm = bm;
        for (float f = 0f; f < last; f += Time.deltaTime * bm.fps)
        {
            soloT = Time.time;   // u58: bị cắt ngang thì TickSolo tắt hoạt ảnh
            baked.frame = f;
            Vector3 pw = baked.BakedPelvisWorld();
            transform.position = new Vector3(pw.x, Mathf.Lerp(cur.y, target.y, f / last), pw.z);   // camera đi theo
            yield return null;
        }
        soloBm = null;
        baked.frame = last;
        baked.correction = Vector3.zero;
        transform.position = target;
        transform.rotation = endRot;
        baked.Stop(0.15f);
    }

    // ----- Đòn TEAM (nút V trên HUD): làm ở đợt 3. Hiện chưa có điều kiện nào -> nút luôn mờ -----
    public bool TeamReady => false;
    public float TeamCooldownPct => 0f;   // 0..1: phần hồi chiêu còn lại (vòng quanh nút V)
    public void PressTeam() { }

    void TickBasicAnims(float dt)
    {
        var v = opponent;
        bool want = State == WState.Grappling && v != null && v.State == WState.Grappled && baked != null && v.baked != null;
        if (!want)
        {
            if (switchBm != null)
            {
                if (baked != null && baked.Current == switchBm) baked.Stop(0.2f);
                if (switchVictim != null && switchVictim.baked != null && switchVictim.baked.Current == switchBm) switchVictim.baked.Stop(0.2f);
            }
            basicSwitching = false;
            switchBm = null;
            StopGrabLoop();
            return;
        }

        // ----- Vòng ra sau lưng / ra trước mặt (BsGrabSwitch: Đ xoay 180°, chạy ngược khi ra trước) -----
        if (basicSwitching && switchBm != null)
        {
            float last = switchBm.frames - 1;
            switchF += dt * switchBm.fps / Mathf.Lerp(1f, TimeMult, 0.5f);
            float fr = switchForward ? switchF : last - switchF;
            baked.frame = Mathf.Clamp(fr, 0f, last);
            v.baked.frame = baked.frame;
            if (switchF >= last)
            {
                basicSwitching = false;
                switchBm = null;
                switchVictim = null;
                grappleRear = !grappleRear;
                stateTimer = 3f;
                grabLoopBm = null;   // vòng lặp mới (trước / sau) bắt đầu ở khung sau
                Say(grappleRear ? "Vòng ra sau lưng" : "Vòng ra trước mặt");
            }
            return;
        }

        // ----- Vòng lặp giữ -----
        if (TickNewGrabLoop(v, dt)) return;   // u49: grab trước mặt mới (BsGrab: kéo về rồi lặp 19-67)
        if (grabLoopBm == null || grabLoopRear != grappleRear || grabLoopVictim != v)
        {
            var bm = BakedMove.Load(grappleRear ? "BsRearGrab" : "BsFrontGrab");
            if (bm == null) return;   // chưa có file: dùng hoạt ảnh cũ
            baked.Play(bm, 0, transform, 0.2f);
            v.baked.Play(bm, 1, transform, 0.2f);
            grabLoopBm = bm; grabLoopVictim = v; grabLoopRear = grappleRear; grabLoopF = 0f;
        }
        float period = Mathf.Max(1f, grabLoopBm.frames - 1);
        grabLoopF = (grabLoopF + dt * grabLoopBm.fps) % period;
        baked.frame = grabLoopF;
        v.baked.frame = grabLoopF;
        // đi cùng đối thủ: vung chân như lúc giữ thế
        baked.walk = Mathf.MoveTowards(baked.walk, grappleWalk ? 1f : 0f, dt * 5f);
        if (grappleWalk) baked.walkPhase += dt * 9f;
    }

    // Dừng vòng lặp giữ (chỉ khi chưa có đòn khác thay chỗ)
    void StopGrabLoop()
    {
        if (grabLoopBm == null) return;
        if (baked != null && baked.Current == grabLoopBm) { baked.walk = 0f; baked.Stop(0.2f); }
        if (grabLoopVictim != null && grabLoopVictim.baked != null && grabLoopVictim.baked.Current == grabLoopBm) grabLoopVictim.baked.Stop(0.2f);
        grabLoopBm = null;
        grabLoopVictim = null;
    }

    // Bắt đầu vòng ra sau / ra trước bằng hoạt ảnh. false = không có file (dùng cách cũ)
    bool TryBasicSwitch()
    {
        var v = opponent;
        if (basicSwitching || baked == null || v == null || v.baked == null) return basicSwitching;
        var bm = BakedMove.Load("BsGrabSwitch2") ?? BakedMove.Load("BsGrabSwitch");   // u52
        if (bm == null) return false;
        basicSwitching = true;
        switchBm = bm;
        switchVictim = v;
        switchF = 0f;
        switchForward = !grappleRear;   // trước → sau: chạy xuôi; sau → trước: chạy ngược
        baked.Play(bm, 0, transform, 0.15f);
        v.baked.Play(bm, 1, transform, 0.15f);
        float last = bm.frames - 1;
        baked.frame = v.baked.frame = switchForward ? 0f : last;
        grabLoopBm = null;
        stateTimer = 3f;
        return true;
    }
}
