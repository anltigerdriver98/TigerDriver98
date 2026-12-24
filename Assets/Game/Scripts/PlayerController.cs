using UnityEngine;
using UnityEngine.InputSystem;

// Điều khiển người chơi: mũi tên (bấm đúp + giữ = chạy). A: Đánh · S: Vật · Z: Leo / chuyển vị trí · X: Khiêu khích / Đè · X+Z: nhặt / thả đồ (u36) · chạy + Z+A: lao ra ngoài đài (u53).
// Chạy + A hoặc S + A (cùng lúc) = Big Attack.
public class PlayerController : MonoBehaviour
{
    Wrestler w;
    readonly float[] lastTap = { -1f, -1f, -1f, -1f };
    bool running, keyRun;
    float lastA = -1f, lastS = -1f;
    bool pendingGrab;
    float lastZ = -1f, lastX = -1f;   // u36: X + Z = nhặt / thả đồ
    bool pendingZ, pendingX, pendingA;   // pendingA: u53, chỉ khi đang chạy mà đòn lao ra ngoài đài có thể ra

    void Awake() { w = GetComponent<Wrestler>(); }

    void Update()
    {
        var mm = MatchManager.Instance;
        if (mm != null && (mm.Paused || mm.Intermission)) { w.SetMove(Vector2.zero); return; }
        var kb = Keyboard.current;
        var gp = Gamepad.current;

        Vector2 mv = Vector2.zero;
        Vector2 tapDir = Vector2.zero;
        bool doubleTap = false;
        if (kb != null)
        {
            var keys = new[] { kb.upArrowKey, kb.downArrowKey, kb.leftArrowKey, kb.rightArrowKey };
            var dirs = new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
            for (int i = 0; i < 4; i++)
            {
                if (keys[i].isPressed) mv += dirs[i];
                if (keys[i].wasPressedThisFrame)
                {
                    if (Time.time - lastTap[i] < 0.3f) { doubleTap = true; tapDir = dirs[i]; }
                    lastTap[i] = Time.time;
                }
            }
        }
        if (gp != null) mv += gp.leftStick.ReadValue();
        mv += TouchControls.Move;
        if (TouchControls.ConsumeDoubleFlick(out var flick)) { doubleTap = true; tapDir = flick; }

        if (doubleTap)
        {
            if (w.State == WState.Grappling || w.State == WState.GroundGrab || w.State == WState.Setup) w.DoubleTap(tapDir);
            else running = true;
        }
        // Phím 0 (hàng số hoặc bàn phím số): giữ để chạy, giống bấm đúp mũi tên
        bool runKey = kb != null && (kb.digit0Key.isPressed || kb.numpad0Key.isPressed);
        if (runKey) { running = true; keyRun = true; }
        else if (keyRun) { running = false; keyRun = false; }
        // u49: giữ 0 mà không bấm mũi tên = chạy tới đối thủ đang nhắm; mục tiêu trống = chạy thẳng theo hướng đang quay mặt.
        // Có bấm mũi tên thì chạy theo mũi tên (giống bấm đúp mũi tên).
        if (runKey && mv.sqrMagnitude < 0.05f && w.IsFree) mv = w.RunKeyDir();
        // Shift: đổi mục tiêu sang đối thủ kế tiếp (từng người một)
        if (kb != null && (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame) && mm != null) mm.CycleTarget();
        if (mv.sqrMagnitude < 0.05f) running = false;
        w.running = running;
        w.SetMove(Vector2.ClampMagnitude(mv, 1f));

        // g = Vật (S), s = Đánh (A), p = Kéo dậy (Z), t = Khiêu khích / Đè (X)
        bool g = TouchControls.Consume(0), s = TouchControls.Consume(1), p = TouchControls.Consume(2), t = TouchControls.Consume(3);
        if (kb != null)
        {
            g |= kb.sKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            s |= kb.aKey.wasPressedThisFrame;
            p |= kb.zKey.wasPressedThisFrame;
            t |= kb.xKey.wasPressedThisFrame;
        }
        if (gp != null)
        {
            g |= gp.buttonSouth.wasPressedThisFrame;
            s |= gp.buttonWest.wasPressedThisFrame;
            p |= gp.buttonEast.wasPressedThisFrame;
            t |= gp.buttonNorth.wasPressedThisFrame;
        }

        // S + A cùng lúc (cách nhau < 0.15s) khi đang tự do = Big Attack.
        // Khi tự do, nút Vật được giữ lại 0.12s để chờ xem có bấm A kèm không.
        float now = Time.time;
        if (s) lastA = now;
        if (g) lastS = now;
        // u53: đang chạy + Z + A gần như cùng lúc (thứ tự nào cũng được) = lao ra ngoài đài vào người đứng ở sàn ngoài.
        // A chỉ bị giữ lại 0.12s khi đòn này có thể ra (Đ đứng ngoài, phía trước); còn lại A ăn ngay như cũ.
        if (p) lastZ = now;
        if ((s || p) && w.running && w.IsFree && Mathf.Abs(lastA - lastZ) < 0.15f && w.TryOutDive())
        {
            lastA = lastZ = -1f; pendingZ = pendingA = false;
            return;
        }
        if ((s || g) && w.IsFree && Mathf.Abs(lastA - lastS) < 0.15f && (w.TrySpecial(2) || w.TryBigAttack(w.running)))   // u58: đang bật Finisher = Special
            { lastA = lastS = -1f; pendingGrab = false; pendingA = false; return; }
        if (s && w.running && w.OutDiveReady()) { pendingA = true; s = false; }
        if (pendingA && now - lastA >= 0.12f) { pendingA = false; s = true; }
        // u36: X + Z cùng lúc (Interact + Climb) = nhặt / thả đồ vật.
        // Khi đang rảnh, X và Z được giữ lại 0.12s để chờ xem có bấm nút kia kèm không.
        if (t) lastX = now;
        if ((p || t) && w.IsFree && Mathf.Abs(lastZ - lastX) < 0.15f)
        {
            lastZ = lastX = -1f; pendingZ = pendingX = false;
            w.PressInteract();
            return;
        }
        if (p && w.IsFree) { pendingZ = true; p = false; }
        if (t && w.IsFree) { pendingX = true; t = false; }
        if (pendingZ && now - lastZ >= 0.12f) { pendingZ = false; p = true; }
        if (pendingX && now - lastX >= 0.12f) { pendingX = false; t = true; }
        if (g && w.IsFree) { pendingGrab = true; g = false; }
        if (pendingGrab && now - lastS >= 0.12f) { pendingGrab = false; g = true; }

        if ((kb != null && kb.dKey.wasPressedThisFrame) || (gp != null && gp.rightShoulder.wasPressedThisFrame)) w.StartFinMode();   // u58
        if (g) w.PressG();
        if (s) w.PressS();
        if (p) w.PressP();
        if (t) w.PressT();
    }
}
