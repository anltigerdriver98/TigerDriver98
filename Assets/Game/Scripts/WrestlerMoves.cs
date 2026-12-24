using System.Collections;
using UnityEngine;

// Hệ thống đòn mới: Grab → (Setup giữ thế) → Execute. Mỗi đòn là dữ liệu khung hình chính.
public enum MoveKind { Instant, Full }

public struct PoseKey
{
    // t: thời điểm 0-1 · f: tâm người bị quật trước(+)/sau(-) người ra đòn · h: độ cao tâm
    // pitch: độ lộn của người bị quật · lean: độ ngả của người ra đòn (âm = ngả ra sau)
    public float t, f, h, pitch, lean;
    public PoseKey(float t, float f, float h, float pitch, float lean) { this.t = t; this.f = f; this.h = h; this.pitch = pitch; this.lean = lean; }
}

public class MoveDef
{
    public string name;
    public string family;            // họ đòn (thế nhấc / stall) = tag cho MOVE_COUNTER
    public bool rearOnly;            // đợt 2: vẫn nằm trong All (giữ chỉ số đã lưu) nhưng chỉ dùng ở nhóm SAU LƯNG
    public string desc = "";         // mô tả đòn (từ MoveSettings.txt)
    public float counterEase = 1f;   // A: độ dễ bị counter (1 = bình thường, 0 = không bị counter, 2 = dễ gấp đôi)
    public string[] counters;        // tên các đòn dùng để counter đòn này (từ MoveSettings.txt); null = dùng bảng họ mặc định
    public MoveKind kind;
    public PoseKey[] lift;   // từ thế vật lên thế giữ (Full) hoặc cả đòn (Instant)
    public PoseKey[] exec;   // từ thế giữ tới lúc chạm sàn (Full)
    public float liftTime = 0.45f, execTime = 0.8f;
    public float damage = 12f, downTime = 1.8f, shake = 0.4f;
    public bool attackerFalls;
    public bool travels;             // u53: đòn lăn đi xa (Rolling Suplex / Rolling Pin): tự dời / xoay để không lăn qua dây, ra khỏi apron (WrestlerOutDive.cs)
    public float thud = -1f;         // u53: khung chạm sàn phụ (chỉ tiếng + rung, không trừ máu)
    public float takeoff, ropeFrame, landFrame;   // u53: đòn lao ra ngoài đài: khung bật nhảy, khung qua dây, khung nằm hẳn xuống sàn
    public bool dive, diveBack, diveProne;   // u50: đòn nhảy từ cột (WrestlerDive.cs)
    // Đòn làm sẵn trong Blender (Resources/Moves/<baked>.txt). Khung tính từ 0.
    public string baked;
    public bool submission;          // đòn khoá nằm sàn: lặp đoạn [bakedHold, bakedEnd)
    public bool standLock;           // u56: khoá ĐỨNG (chọn trong bộ đòn vật, diễn bằng WrestlerLock.cs)
    // u57
    public bool topStand;            // đòn từ trên cao lên Đ ĐỨNG (WrestlerTop.cs)
    public float grabFrame;          //   khung chạm / chộp được Đ (trước khung này Đ còn tự do)
    public bool faceVictimAway;      //   trong clip Đ quay LƯNG về phía P (Bulldog)
    public bool drop;                // đòn nhảy từ MẶT SÀN lên Đ nằm (diễn bằng DiveRoutine); takeoff = khung bật
    public float runMax;             //   đòn drop có chạy đà: được vào giữa đoạn chạy tới khung này
    public bool faceEnd;             // hết đòn P giữ đúng hướng trong clip
    public bool selfProne;           // hết đòn P nằm úp
    public string clipFam;           // họ dùng để tìm clip counter Ctr_<họ>_... (null = family)
    public float pinLoop;            // đang ghim: lặp đoạn [pinFrame, pinFrame + pinLoop]
    public bool strikeHit;           // u58: lúc trừ máu là tiếng ĐÁNH (Ripcord), tiếng đập sàn ở khung thud
    public bool pinOut;              // Đ thoát ghim: diễn tiếp tới bakedEnd (P tự đứng dậy)
    public bool endProne;            // u56: hết khoá Đ nằm ÚP
    public float outFade = 0.3f;     // u56: thời gian chuyển mềm khi buông (Đ đang ở trên cao thì dài hơn)
    public bool big;                 // big attack (chạy tới)
    public bool throwOut;            // quay mặt ra dây lúc quật = ném đối thủ ra ngoài / vào trong
    public bool pushOut;             // cờ "đẩy ra": trúng đối thủ đứng trên apron thì họ lăn xuống sàn (Big Attack)
    public bool noDangle;            // u52: lúc giữ thế Đ vẫn đứng dưới sàn, không đung đưa
    public bool dangleArms;          // lúc giữ thế: Đ đung đưa tay (không thì đung đưa chân)
    public int groundPos = -1;       // khoá nằm sàn: 0 đầu·ngửa, 1 đầu·úp, 2 chân·ngửa, 3 chân·úp
    public float bakedHold = 7f, bakedImpact = 39f, bakedEnd = 49f, bakedSway = 4.2f;
    public float pinFrame = -1f;     // u34: đòn pin tức thì - tới khung này thì dừng hoạt ảnh và đếm đè luôn (luật không có Pin: chạy hết, đối thủ chỉ nằm)
    public float[] hitFrames;        // u34: đòn nhiều cú (đòn góc đài): các khung trúng, sát thương chia đều

    static readonly PoseKey Grip = new PoseKey(0f, 0.85f, 1f, 0f, 0f);

    // ----- Thế giữ -----
    static PoseKey[] Lift(PoseKey hold) => new[] { Grip, new PoseKey(1f, hold.f, hold.h, hold.pitch, hold.lean) };
    static readonly PoseKey SuplexHold = new PoseKey(0f, 0.15f, 2.4f, 180f, 0f);
    static readonly PoseKey PowerbombHold = new PoseKey(0f, 0.3f, 2.3f, -15f, 0f);
    static readonly PoseKey FiremanHold = new PoseKey(0f, 0.05f, 2.05f, 90f, 0f);
    static readonly PoseKey ScoopHold = new PoseKey(0f, 0.45f, 1.8f, 160f, 0f);
    static readonly PoseKey FacelockHold = new PoseKey(0f, 0.55f, 0.85f, 75f, 0f);

    static MoveDef Full(string n, PoseKey hold, float dmg, bool falls, float execTime, params PoseKey[] exec)
    {
        var e = new PoseKey[exec.Length + 1];
        e[0] = new PoseKey(0f, hold.f, hold.h, hold.pitch, hold.lean);
        for (int i = 0; i < exec.Length; i++) e[i + 1] = exec[i];
        return new MoveDef { name = n, kind = MoveKind.Full, lift = Lift(hold), exec = e, damage = dmg, attackerFalls = falls, execTime = execTime };
    }

    static MoveDef Instant(string n, float dmg, bool falls, float time, params PoseKey[] keys)
    {
        var e = new PoseKey[keys.Length + 1];
        e[0] = Grip;
        for (int i = 0; i < keys.Length; i++) e[i + 1] = keys[i];
        return new MoveDef { name = n, kind = MoveKind.Instant, lift = e, damage = dmg, attackerFalls = falls, liftTime = time, downTime = 1.4f, shake = 0.3f };
    }

    // ----- Đòn -----
    public static readonly MoveDef VerticalSuplex = Baked(Full("Suplex - Vertical", SuplexHold, 15f, true, 0.7f,
        new PoseKey(0.45f, -0.9f, 0.7f, 245f, -60f), new PoseKey(1f, -1.25f, 0.25f, 270f, -85f)), "VerticalSuplex", 15f, 39f, 49f, -12f);

    // Gắn đòn làm sẵn trong Blender: khung giữ thế, khung chạm sàn, khung kết thúc, độ lắc khi giữ (tính từ 0)
    static MoveDef Baked(MoveDef m, string file, float hold, float impact, float end, float sway)
    {
        m.baked = file; m.bakedHold = hold; m.bakedImpact = impact; m.bakedEnd = end; m.bakedSway = sway;
        return m;
    }
    // (các đòn dưới đây gắn file làm sẵn trong Blender; khung tính từ 0 = khung 1 trong Blender)
    public static readonly MoveDef InvertedSuplex = Baked(Full("Suplex - Inverted", SuplexHold, 14f, false, 0.6f,
        new PoseKey(0.5f, 0.8f, 1.4f, 130f, 30f), new PoseKey(1f, 1.15f, 0.25f, 90f, 35f)), "InvertedSuplex", 15f, 35f, 59f, -12f);
    public static readonly MoveDef Brainbuster = Baked(Full("Suplex - Brainbuster", SuplexHold, 20f, true, 0.6f,
        new PoseKey(0.55f, -0.6f, 1.1f, 190f, -60f), new PoseKey(1f, -0.95f, 0.55f, 200f, -85f)), "Brainbuster", 15f, 37f, 54f, -12f);
    public static readonly MoveDef Powerbomb = Baked(Full("Powerbomb", PowerbombHold, 16f, false, 0.6f,
        new PoseKey(0.4f, 0.6f, 2.7f, -40f, -5f), new PoseKey(1f, 1.2f, 0.25f, -90f, 12f)), "PbPowerbomb", 33f, 45f, 67f, 1.5f);   // u43: hoạt ảnh mới powerbomb_v1
    public static readonly MoveDef SamoanDrop = Baked(Full("Fireman Carry - Falling Slam", FiremanHold, 15f, true, 0.7f,   // u43: thay Samoan Drop bằng firemancarry_fallingslam_v1
        new PoseKey(0.5f, -0.3f, 1.3f, 180f, -50f), new PoseKey(1f, -0.7f, 0.25f, 270f, -85f)), "FcFallingSlam", 29f, 37f, 59f, 1.5f);
    public static readonly MoveDef BodySlam = Baked(Full("Body Slam", ScoopHold, 11f, false, 0.45f,
        new PoseKey(1f, 1.1f, 0.25f, 270f, 15f)), "BodySlam", 16f, 33f, 52f, 1.5f);
    public static readonly MoveDef Ddt = Baked(Full("Front Headlock - DDT", FacelockHold, 16f, false, 0.45f,
        new PoseKey(0.6f, 0.45f, 0.6f, 105f, -50f), new PoseKey(1f, 0.4f, 0.3f, 120f, -85f)), "Ddt", 7f, 23f, 75f, 3f);   // u58: bản mới fh_ddt_v2, tên cũ "Front facelock - Headdrop"
    public static readonly MoveDef SnapSuplex = Baked(Instant("Suplex - Snap", 11f, true, 0.85f,
        new PoseKey(0.35f, 0.1f, 2.3f, 170f, 0f), new PoseKey(0.65f, -0.8f, 0.9f, 240f, -60f), new PoseKey(1f, -1.2f, 0.25f, 270f, -85f)), "SnapSuplex", 0f, 19f, 29f, 0f);
    public static readonly MoveDef HipToss = Baked(Instant("Belly to belly - Throw", 9f, false, 0.6f,
        new PoseKey(0.5f, 0.4f, 1.8f, 150f, 0f), new PoseKey(1f, 1.3f, 0.25f, 270f, 0f)), "HipToss", 0f, 17f, 33f, 0f);

    // ----- 7 đòn mới làm trong Blender (khung tính từ 0) -----
    static readonly PoseKey[] SlamExec = { new PoseKey(1f, 1.1f, 0.25f, 270f, 15f) };
    static readonly PoseKey[] TossKeys = { new PoseKey(0.5f, 0.4f, 1.8f, 150f, 0f), new PoseKey(1f, 1.3f, 0.25f, 270f, 0f) };
    // họ Snapmare (làm lại 06/12): quay lưng, khoá đầu three-quarter facelock rồi ra đòn
    public static readonly MoveDef Cutter = Baked(Instant("Snapmare - Facebuster", 14f, true, 0.6f, TossKeys), "SnapmareFacebuster", 0f, 25f, 47f, 0f);   // u46
    public static readonly MoveDef SnapmareTakedown = Baked(Instant("Snapmare - Takedown", 8f, false, 0.6f, TossKeys), "SnapmareTakedown", 0f, 15f, 38f, 0f);
    public static readonly MoveDef SnapmareJawbreaker = Baked(Instant("Snapmare - Sitout Jawbreaker", 14f, true, 0.6f, TossKeys), "SnapmareJawbreaker", 0f, 20f, 52f, 0f);   // u46
    public static readonly MoveDef Hurricanrana = Baked(Instant("Hurricanrana", 12f, false, 0.7f, TossKeys), "Hurricanrana", 0f, 27f, 42f, 0f);
    public static readonly MoveDef PressSlam = Baked(Full("Press - Slam", ScoopHold, 15f, false, 0.5f, SlamExec), "PressSlam", 21f, 32f, 43f, 1.5f);
    // các đòn ném được ra ngoài / vào trong đài
    static readonly bool throwInit = MarkThrow(BodySlam, Powerbomb, PressSlam);
    static bool MarkDangleArms(params MoveDef[] ms) { foreach (var m in ms) m.dangleArms = true; return true; }
    static bool MarkThrow(params MoveDef[] ms) { foreach (var m in ms) m.throwOut = true; return true; }
    public static readonly MoveDef Spinebuster = Baked(Full("Belly to belly - Slam", ScoopHold, 15f, true, 0.5f, SlamExec), "Spinebuster", 13f, 23f, 34f, 1.5f);
    public static readonly MoveDef Piledriver = Baked(Full("Piledriver - Sitout Driver", PowerbombHold, 20f, true, 0.5f, SlamExec), "Piledriver", 22f, 29f, 45f, 1.5f);
    public static readonly MoveDef Tombstone = Baked(Full("Shoulder - Kneeling Driver", PowerbombHold, 22f, true, 0.5f, SlamExec), "Tombstone", 30f, 37f, 59f, 1.5f);   // u46: hoạt ảnh xuất lại
    public static readonly MoveDef SitoutPowerbomb = Baked(Full("Powerbomb - Sitout", PowerbombHold, 7.5f, true, 0.5f, SlamExec), "PbSitout", 33f, 45f, 61f, 1.5f);   // u43: hoạt ảnh mới powerbomb_sitout_v1

    // ----- Sau lưng -----
    public static readonly MoveDef GermanSuplex = Baked(Full("German Suplex", SuplexHold, 16f, true, 0.6f, SlamExec), "GermanSuplex", 14f, 22f, 37f, 1.5f);
    public static readonly MoveDef ElectricChair = Baked(Full("Electric Chair", PowerbombHold, 15f, true, 0.6f, SlamExec), "ElectricChair", 25f, 34f, 43f, 1.5f);
    // ----- Big attack (khung chạm = impact) -----
    static MoveDef Big(string n, string file, float dmg, bool falls, float impact, float end)
    {
        var m = Baked(Instant(n, dmg, falls, 0.6f, TossKeys), file, 0f, impact, end, 0f);
        m.big = true; m.downTime = 1.6f; m.shake = 0.35f;
        return m;
    }
    public static readonly MoveDef Clothesline = Big("Clothesline", "Clothesline", 12f, false, 9f, 25f);
    public static readonly MoveDef BigBoot = Big("Big Boot", "BigBoot", 13f, false, 10f, 25f);
    public static readonly MoveDef FrontDropkick = Big("Front Dropkick", "FrontDropkick", 12f, false, 14f, 53f);   // u48: bản mới (kick_frontdropkick_v2), P tự đứng dậy trong clip
    // ----- Khoá nằm sàn: hold = đầu đoạn lặp, end = cuối đoạn lặp -----
    static MoveDef Sub(string n, string file, float loopStart, float period)
    {
        var m = Baked(Instant(n, 0f, true, 0.6f, TossKeys), file, loopStart, loopStart, loopStart + period, 0f);
        m.submission = true; m.damage = 4f;   // máu mất mỗi giây
        return m;
    }
    public static readonly MoveDef Armbar = Sub("Armbar", "Armbar", 18f, 24f);
    public static readonly MoveDef AnkleLock = Sub("Ankle Lock", "AnkleLock", 13f, 24f);
    public static readonly MoveDef CamelClutch = Sub("Camel Clutch", "LkCamelClutch", 41f, 24f);

    // ----- Đập đối thủ nằm sàn (A) và đòn từ góc đài -----
    static MoveDef Aimed(string n, string file, float dmg, float impact, float end)
    {
        var m = Baked(Instant(n, dmg, true, 0.6f, TossKeys), file, 0f, impact, end, 0f);
        m.downTime = 1.8f; m.shake = 0.4f;
        return m;
    }
    public static readonly MoveDef ElbowDrop = Drop("Elbow Drop", "ElbowDrop", 9f, 26f, 65f);   // u57: bản mới
    public static readonly MoveDef Splash = Drop("Body Splash", "BodySplash", 10f, 24f, 60f, prone: true);
    // u50: Flying Elbow Drop / Big Splash cũ thay bằng Diving - Elbow Drop / Diving - Frog Splash (cùng vị trí 0, 1 trong AllTopDown)
    public static readonly MoveDef MissileDropkick = Top("Missile Dropkick", "MissileDropkick", 13f, 25f, 25f, 64f);   // u57: bản mới
    // ----- u57 (24/12/2026): batch 56 + 57 (export_new31.py). Khung = khung Blender - 1 -----
    // Đòn từ trên cao lên Đ ĐỨNG: grab = khung chạm / chộp, impact = khung trừ máu. prone: hụt thì nằm sấp
    static MoveDef Top(string n, string file, float dmg, float grab, float impact, float end, bool prone = true, bool back = false, bool endProne = false, float pin = -1f)
    {
        var m = Aimed("Diving - " + n, "Top" + file, dmg, impact, end);
        m.topStand = true; m.grabFrame = grab; m.diveBack = back; m.diveProne = prone; m.endProne = endProne;
        m.attackerFalls = pin > 0f; m.pinFrame = pin; m.travels = true; m.faceEnd = true; m.downTime = 1.6f;
        return m;
    }
    // Đòn nhảy từ mặt sàn lên Đ NẰM
    static MoveDef Drop(string n, string file, float dmg, float impact, float end, float take = 6f, float run = 0f, bool back = false, bool prone = false)
    {
        var m = Aimed(n, "Drop" + file, dmg, impact, end);
        m.dive = m.drop = true; m.takeoff = take; m.runMax = run; m.diveBack = back; m.diveProne = prone;
        m.attackerFalls = false; m.downTime = 1.4f; m.shake = 0.3f;
        return m;
    }

    // ----- 15 đòn mới (07/12) -----
    public static readonly MoveDef SitoutSlamPiledriver = Baked(Full("Body - Sitout Scoop Slam", ScoopHold, 19f, true, 0.5f, SlamExec), "SitoutSlamPiledriver", 15f, 34f, 46f, 1.5f);
    public static readonly MoveDef FallawaySlam = Baked(Full("Body - Fallaway Slam", ScoopHold, 16f, true, 0.5f, SlamExec), "FallawaySlam", 16f, 29f, 42f, 1.5f);
    public static readonly MoveDef FallingPowerslamBody = Baked(Full("Body - Falling Powerslam", ScoopHold, 17f, true, 0.5f, SlamExec), "FallingPowerslamBody", 16f, 27f, 40f, 1.5f);
    public static readonly MoveDef FallingPowerslamShoulder = Baked(Full("Shoulder - Falling Powerslam", PowerbombHold, 18f, true, 0.5f, SlamExec), "FallingPowerslamShoulder", 30f, 38f, 65f, 1.5f);   // u46
    public static readonly MoveDef SitoutSidePowerslam = Baked(Full("Shoulder - Sitout Side Powerslam", PowerbombHold, 17f, true, 0.5f, SlamExec), "SitoutSidePowerslam", 30f, 40f, 63f, 1.5f);   // u46
    public static readonly MoveDef ShoulderSitoutDriver = Baked(Full("Shoulder - Sitout Driver", PowerbombHold, 22f, true, 0.5f, SlamExec), "ShoulderSitoutDriver", 30f, 39f, 65f, 1.5f);   // u46
    public static readonly MoveDef BbOverhead = Baked(Full("Belly to belly - Overhead Suplex", SuplexHold, 17f, true, 0.6f, SlamExec), "BbOverhead", 15f, 24f, 38f, 1.5f);
    public static readonly MoveDef BbFlapjack = Baked(Full("Belly to belly - Flapjack", SuplexHold, 15f, true, 0.6f, SlamExec), "BbFlapjack", 15f, 24f, 38f, 1.5f);
    public static readonly MoveDef BbBridgeSuplex = Baked(Full("Belly to belly - Bridge Suplex", SuplexHold, 18f, true, 0.6f, SlamExec), "BbBridgeSuplex", 16f, 24f, 40f, 1.5f);
    public static readonly MoveDef CrossBody = Big("Cross Body", "CrossBody", 13f, true, 17f, 34f);
    public static readonly MoveDef FigureFour = Sub("Figure Four Leglock", "FigureFour", 56f, 24f);
    public static readonly MoveDef FrontFacelockGround = Sub("Front Facelock", "FrontFacelockGround", 13f, 24f);
    public static readonly MoveDef KneeDrop = Drop("Knee Drop", "KneeDrop", 9f, 25f, 61f);   // u57: bản mới, hiện lại
    public static readonly MoveDef SwantonBomb = Aimed("Swanton Bomb", "SwantonBomb", 20f, 19f, 38f);
    public static readonly MoveDef Moonsault = Aimed("Moonsault", "Moonsault", 18f, 24f, 40f);

    // ----- 6 đòn mới (08/12): Ripcord x2, Spear, Piledriver x3 -----
    // Ripcord: từ thế ôm (grapple), ra ngay như Hurricanrana. Độ dài thanh counter 15 → A = 1; Piledriver Kneeling 20 → A = 1.33
    public static readonly MoveDef RipcordClothesline = Baked(Instant("Ripcord Clothesline", 7.5f, false, 0.6f, TossKeys), "RipcordClothesline", 0f, 21f, 65f, 0f);
    public static readonly MoveDef RipcordKneeStrike = Baked(Instant("Ripcord Knee Strike", 7.5f, false, 0.6f, TossKeys), "RipcordKneeStrike", 0f, 22f, 61f, 0f);
    public static readonly MoveDef Spear = Big("Spear", "Spear", 13f, false, 10f, 43f);   // u48: DMG 7.5 -> 13. u53: P tự đứng dậy trong clip, không ngã lại
    public static readonly MoveDef PiledriverKneeling = Baked(Full("Piledriver - Kneeling Driver", PowerbombHold, 10f, false, 0.5f, SlamExec), "PiledriverKneeling", 25f, 29f, 55f, 1.5f);
    public static readonly MoveDef PiledriverFacebuster = Baked(Full("Piledriver - Facebuster", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "PiledriverFacebuster", 25f, 31f, 55f, 1.5f);
    public static readonly MoveDef PiledriverSitoutFacebuster = Baked(Full("Piledriver - Sitout Facebuster", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "PiledriverSitoutFacebuster", 25f, 31f, 55f, 1.5f);
    static readonly bool newFam2 = Fam("Ripcord", RipcordClothesline, RipcordKneeStrike) && Fam("Piledriver", PiledriverKneeling, PiledriverFacebuster, PiledriverSitoutFacebuster) && SetEase(PiledriverKneeling, 1.33f);
    static bool SetEase(MoveDef m, float a) { m.counterEase = a; return true; }
    // ----- 20 đòn mới (09/12): Back to belly / Backdrop / Headlock / Underhook (HlLock chỉ xuất file, chưa gắn) -----
    public static readonly MoveDef BtbKneelingDriver = Baked(Full("Back to belly - Kneeling Driver", PowerbombHold, 10f, false, 0.5f, SlamExec), "BtbKneelingDriver", 25f, 29f, 56f, 1.5f);
    public static readonly MoveDef BtbSitoutDriver = Baked(Full("Back to belly - Sitout Driver", PowerbombHold, 10f, false, 0.5f, SlamExec), "BtbSitoutDriver", 25f, 29f, 56f, 1.5f);
    public static readonly MoveDef BtbSlam = Baked(Full("Back to belly - Slam", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "BtbSlam", 25f, 34f, 54f, 1.5f);
    public static readonly MoveDef BtbSitoutSlam = Baked(Full("Back to belly - Sitout Slam", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "BtbSitoutSlam", 25f, 34f, 54f, 1.5f);
    public static readonly MoveDef BdSuplex = Baked(Full("Backdrop - Suplex", SuplexHold, 5f, true, 0.5f, SlamExec), "BdSuplex", 15f, 29f, 57f, -1f);
    public static readonly MoveDef BdDriver = Baked(Full("Backdrop - Driver", SuplexHold, 7.5f, true, 0.5f, SlamExec), "BdDriver", 15f, 29f, 59f, -1f);
    public static readonly MoveDef BdSpinoutPowerbomb = Baked(Full("Backdrop - Spinout Powerbomb", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "BdSpinoutPowerbomb", 15f, 47f, 70f, -1f);
    public static readonly MoveDef BdSpinoutSitoutPowerbomb = Baked(Full("Backdrop - Spinout Sitout Powerbomb", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "BdSpinoutSitoutPowerbomb", 15f, 47f, 70f, -1f);
    public static readonly MoveDef BdFacebuster = Baked(Full("Backdrop - Facebuster", SuplexHold, 5f, false, 0.5f, SlamExec), "BdFacebuster", 15f, 25f, 44f, -1f);
    public static readonly MoveDef BdSitoutFacebuster = Baked(Full("Backdrop - Sitout Facebuster", SuplexHold, 7.5f, false, 0.5f, SlamExec), "BdSitoutFacebuster", 15f, 25f, 48f, -1f);
    public static readonly MoveDef HlTakedown = Baked(Full("Headlock - Takedown", FacelockHold, 2.5f, false, 0.5f, SlamExec), "HlTakedown", 13f, 21f, 44f, 1.5f);
    public static readonly MoveDef HlBulldog = Baked(Full("Headlock - Bulldog", FacelockHold, 5f, false, 0.5f, SlamExec), "HlBulldog", 12f, 20f, 48f, 1.5f);
    public static readonly MoveDef HlDriver = Baked(Full("Headlock - Driver", FacelockHold, 7.5f, true, 0.5f, SlamExec), "HlDriver", 13f, 22f, 52f, 1.5f);
    // u52: thế giữ của họ Underhook = lúc đầu Đ trong háng P + ngoắc 2 tay (khung 0), chưa nhấc Đ lên
    static MoveDef Low(MoveDef m) { m.noDangle = true; return m; }
    public static readonly MoveDef UhSuplex = Low(Baked(Full("Underhook - Suplex", PowerbombHold, 2.5f, true, 0.5f, SlamExec), "UhSuplex", 0f, 27f, 52f, -1.5f));
    public static readonly MoveDef UhFacebuster = Low(Baked(Full("Underhook - Facebuster", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "UhFacebuster", 0f, 31f, 54f, -1.5f));
    public static readonly MoveDef UhSitoutFacebuster = Low(Baked(Full("Underhook - Sitout Facebuster", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "UhSitoutFacebuster", 0f, 31f, 54f, -1.5f));
    public static readonly MoveDef UhKneelingPiledriver = Low(Baked(Full("Underhook - Kneeling Piledriver", PowerbombHold, 10f, false, 0.5f, SlamExec), "UhKneelingPiledriver", 0f, 29f, 54f, -1.5f));
    public static readonly MoveDef UhSitoutPiledriver = Low(Baked(Full("Underhook - Sitout Piledriver", PowerbombHold, 10f, false, 0.5f, SlamExec), "UhSitoutPiledriver", 0f, 29f, 54f, -1.5f));
    public static readonly MoveDef UhPowerbomb = Low(Baked(Full("Underhook - Powerbomb", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "UhPowerbomb", 0f, 33f, 56f, -1.5f));
    public static readonly MoveDef UhSitoutPowerbomb = Low(Baked(Full("Underhook - Sitout Powerbomb", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "UhSitoutPowerbomb", 0f, 33f, 56f, -1.5f));
    static bool Ease3(float len, params MoveDef[] ms) { foreach (var m in ms) m.counterEase = len / 15f; return true; }   // độ dài thanh đỏ counter / 15 (đòn mặc định 15 = 1)
    static readonly bool newFam3 = Fam("Back to belly", BtbKneelingDriver, BtbSitoutDriver, BtbSlam, BtbSitoutSlam) && Fam("Backdrop", BdSuplex, BdDriver, BdSpinoutPowerbomb, BdSpinoutSitoutPowerbomb, BdFacebuster, BdSitoutFacebuster)
        && Fam("Headlock", HlTakedown, HlBulldog, HlDriver) && Fam("Underhook", UhSuplex, UhFacebuster, UhSitoutFacebuster, UhKneelingPiledriver, UhSitoutPiledriver, UhPowerbomb, UhSitoutPowerbomb)
        && Ease3(5f, HlTakedown, UhSuplex) && Ease3(10f, BdSuplex, BdFacebuster, HlBulldog) && Ease3(15f, BtbSlam, BtbSitoutSlam, BdDriver, BdSpinoutPowerbomb, BdSpinoutSitoutPowerbomb, BdSitoutFacebuster, HlDriver, UhFacebuster, UhSitoutFacebuster, UhPowerbomb, UhSitoutPowerbomb) && Ease3(20f, BtbKneelingDriver, BtbSitoutDriver, UhKneelingPiledriver, UhSitoutPiledriver);
    static readonly bool newFam = Fam("Body Slam", SitoutSlamPiledriver, FallawaySlam, FallingPowerslamBody) && Fam("Shoulder", FallingPowerslamShoulder, SitoutSidePowerslam, ShoulderSitoutDriver)
        && Fam("Belly to belly", BbOverhead, BbFlapjack, BbBridgeSuplex);

    // ----- 16 đòn mới (11/12): Side (trước mặt) · Rear Leap · Rear Facelock · Spinning Ripcord · Electric Chair (sau lưng) -----
    // Khung hold/impact/end tính từ script Blender (khung Blender - 1). Độ dài thanh đỏ: Ease3(len).
    public static readonly MoveDef SideFallingSlam = Baked(Full("Side - Falling Slam", ScoopHold, 7.5f, false, 0.5f, SlamExec), "SideFallingSlam", 18f, 49f, 78f, 1.5f);
    public static readonly MoveDef SideSlam = Baked(Full("Side - Slam", ScoopHold, 5f, false, 0.5f, SlamExec), "SideSlam", 18f, 46f, 76f, 1.5f);
    public static readonly MoveDef SideSitoutSlam = Baked(Full("Side - Sitout Slam", ScoopHold, 5f, false, 0.5f, SlamExec), "SideSitoutSlam", 18f, 50f, 80f, 1.5f);
    public static readonly MoveDef SideSuplex = Baked(Full("Side - Suplex", SuplexHold, 5f, false, 0.5f, SlamExec), "SideSuplex", 18f, 50f, 85f, 1.5f);
    public static readonly MoveDef SideMoonsaultSlam = Baked(Full("Side - Moonsault Slam", ScoopHold, 7.5f, false, 0.5f, SlamExec), "SideMoonsaultSlam", 18f, 55f, 84f, 1.5f);
    public static readonly MoveDef RlSeatedSenton = Baked(Instant("Rear Leap - Seated Senton", 5f, false, 0.6f, TossKeys), "RlSeatedSenton", 0f, 27f, 55f, 0f);
    public static readonly MoveDef RlReverseHurricanrana = Baked(Instant("Rear Leap - Reverse Hurricanrana", 7.5f, false, 0.6f, TossKeys), "RlReverseHurricanrana", 0f, 41f, 65f, 0f);
    public static readonly MoveDef RlFrontRollUp = Baked(Instant("Rear Leap - Front Roll Up", 5f, false, 0.6f, TossKeys), "RlFrontRollUp", 0f, 41f, 60f, 0f);
    public static readonly MoveDef RflSuplex = Baked(Full("Rear Facelock - Suplex", FacelockHold, 5f, true, 0.5f, SlamExec), "RflSuplex", 12f, 37f, 65f, 1.5f);
    public static readonly MoveDef RflFallingSlam = Baked(Full("Rear Facelock - Falling Slam", FacelockHold, 5f, false, 0.5f, SlamExec), "RflFallingSlam", 12f, 31f, 60f, 1.5f);
    public static readonly MoveDef RflSitoutSlam = Baked(Full("Rear Facelock - Sitout Slam", FacelockHold, 5f, false, 0.5f, SlamExec), "RflSitoutSlam", 12f, 33f, 60f, 1.5f);
    public static readonly MoveDef RflRollingFacebuster = Baked(Full("Rear Facelock - Rolling Facebuster", FacelockHold, 7.5f, false, 0.5f, SlamExec), "RflRollingFacebuster", 12f, 37f, 65f, 1.5f);
    public static readonly MoveDef RflInvertedDdt = Baked(Full("Rear Facelock - Inverted DDT", FacelockHold, 7.5f, true, 0.5f, SlamExec), "RflInvertedDdt", 12f, 31f, 60f, 1.5f);
    public static readonly MoveDef Rainmaker = Baked(Instant("Spinning Ripcord - Rainmaker", 5f, false, 0.6f, TossKeys), "Rainmaker", 0f, 37f, 87f, 0f);
    public static readonly MoveDef RainTrigger = Baked(Instant("Spinning Ripcord - Rain Trigger", 5f, false, 0.6f, TossKeys), "RainTrigger", 0f, 37f, 79f, 0f);
    public static readonly MoveDef OneWingedAngel = Baked(Full("Electric Chair - One-Winged Angel", PowerbombHold, 10f, true, 0.5f, SlamExec), "OneWingedAngel", 25f, 47f, 75f, 1.5f);
    static readonly bool newFam4 = Fam("Side", SideFallingSlam, SideSlam, SideSitoutSlam, SideSuplex, SideMoonsaultSlam)
        && Fam("Rear Leap", RlSeatedSenton, RlReverseHurricanrana, RlFrontRollUp)
        && Fam("Rear Facelock", RflSuplex, RflFallingSlam, RflSitoutSlam, RflRollingFacebuster, RflInvertedDdt)
        && Fam("Spinning Ripcord", Rainmaker, RainTrigger) && Fam("Electric Chair", ElectricChair, OneWingedAngel)
        && Ease3(10f, SideSlam, SideSitoutSlam, SideSuplex, RlSeatedSenton, RlFrontRollUp, RflSuplex, RflFallingSlam, RflSitoutSlam, Rainmaker, RainTrigger)
        && Ease3(15f, SideFallingSlam, SideMoonsaultSlam, RlReverseHurricanrana, RflRollingFacebuster, RflInvertedDdt)
        && Ease3(20f, OneWingedAngel);
    // ----- u34 (14/12): Gutwrench + Reverse Shoulder (trước mặt), đòn pin tức thì, đòn góc đài -----
    // Khung = khung Blender - 1. Gutwrench Suplex giữ ở thế ôm eo (khung 11); các đòn còn lại giữ lúc đã nhấc Đ lên (khung 26).
    public static readonly MoveDef GwSuplex = Baked(Full("Gutwrench - Suplex", SuplexHold, 5f, true, 0.5f, SlamExec), "GwSuplex", 11f, 32f, 61f, 1.5f);
    public static readonly MoveDef GwPowerbomb = Baked(Full("Gutwrench - Powerbomb", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "GwPowerbomb", 26f, 32f, 61f, 1.5f);
    public static readonly MoveDef GwSitoutPowerbomb = Baked(Full("Gutwrench - Sitout Powerbomb", PowerbombHold, 7.5f, true, 0.5f, SlamExec), "GwSitoutPowerbomb", 26f, 32f, 61f, 1.5f);
    public static readonly MoveDef GwPiledriver = Baked(Full("Gutwrench - Piledriver", PowerbombHold, 7.5f, true, 0.5f, SlamExec), "GwPiledriver", 26f, 33f, 61f, 1.5f);
    public static readonly MoveDef RsSitoutPiledriver = Baked(Full("Reverse Shoulder - Sitout Piledriver", ScoopHold, 10f, true, 0.5f, SlamExec), "RsSitoutPiledriver", 30f, 39f, 67f, 1.5f);
    public static readonly MoveDef RsKneelingPiledriver = Baked(Full("Reverse Shoulder - Kneeling Piledriver", ScoopHold, 10f, true, 0.5f, SlamExec), "RsKneelingPiledriver", 30f, 39f, 67f, 1.5f);
    public static readonly MoveDef RsSlam = Baked(Full("Reverse Shoulder - Slam", ScoopHold, 7.5f, false, 0.5f, SlamExec), "RsSlam", 30f, 39f, 63f, 1.5f);
    public static readonly MoveDef RsSitoutSlam = Baked(Full("Reverse Shoulder - Sitout Slam", ScoopHold, 7.5f, true, 0.5f, SlamExec), "RsSitoutSlam", 30f, 39f, 63f, 1.5f);
    // Pin tức thì: 0 sát thương; pinFrame = khung đang ghim chặt (giữ nguyên tư thế này trong lúc trọng tài đếm)
    static MoveDef Pin(string n, string file, float impact, float pin, float end)
    {
        var m = Baked(Instant(n, 0f, false, 0.6f, TossKeys), file, 0f, impact, end, 0f);
        m.pinFrame = pin;
        return m;
    }
    public static readonly MoveDef PinSmallPackage = Pin("Small Package", "PinSmallPackage", 31f, 42f, 64f);
    public static readonly MoveDef PinSchoolboy = Pin("Schoolboy Roll-up", "PinSchoolboy", 23f, 35f, 59f);
    public static readonly MoveDef PinCrucifix = Pin("Crucifix Pin", "PinCrucifix", 35f, 45f, 64f);
    public static readonly MoveDef PinCrucifixDriver = Pin("Crucifix Driver", "PinCrucifixDriver", 25f, 27f, 54f);
    // Đòn góc đài: Đ dựa lưng vào góc (sau khi bị ép vào góc). Sát thương tạm 8-15 (sửa trong MoveSettings.txt)
    static MoveDef Corner(string n, string file, float dmg, float end, params float[] hits)
    {
        var m = Baked(Instant(n, dmg, false, 0.6f, TossKeys), file, 0f, hits[hits.Length - 1], end, 0f);
        m.hitFrames = hits;
        m.downTime = 1.6f;
        return m;
    }
    public static readonly MoveDef CnMountedPunches = Corner("Mounted Punches", "CnMountedPunches", 14f, 123f, 37f, 45f, 52f, 58f, 63f, 68f, 84f);
    public static readonly MoveDef CnShoulderBarge = Corner("Shoulder Barge", "CnShoulderBarge", 10f, 79f, 12f, 26f, 46f);
    public static readonly MoveDef CnStingerSplash = RunIn(5f, Corner("Stinger Splash", "CnStingerSplash", 10f, 61f, 15f));
    public static readonly MoveDef CnHipAttack = RunIn(5f, Corner("Hip Attack", "CnHipAttack", 10f, 63f, 14f));
    public static readonly MoveDef CnCannonball = RunIn(11f, Corner("Cannonball", "CnCannonball", 15f, 81f, 28f));
    // u58: đoạn chạy trước khi bật (P đang đứng gần thì vào giữa đoạn này, không chạy lùi)
    static MoveDef RunIn(float maxF, MoveDef m) { m.runMax = maxF; return m; }
    static readonly bool newFam5 = Fam("Gutwrench", GwSuplex, GwPowerbomb, GwSitoutPowerbomb, GwPiledriver)
        && Fam("Reverse Shoulder", RsSitoutPiledriver, RsKneelingPiledriver, RsSlam, RsSitoutSlam)
        && Ease3(10f, GwSuplex) && Ease3(15f, GwPowerbomb, GwSitoutPowerbomb, GwPiledriver, RsSlam, RsSitoutSlam)
        && Ease3(20f, RsSitoutPiledriver, RsKneelingPiledriver)
        && MarkThrow(GwPowerbomb, RsSlam);
    // ----- u35 (15/12): đợt 4 - Jumping / Choke / Argentine / Full Nelson / Legsweep (khung = khung Blender - 1) -----
    // Jumping: KHÔNG stall (Instant). Choke: stall lúc nhấc Đ lên (17). Argentine: stall lúc Đ nằm trên vai (14, sau lưng).
    // Full Nelson: stall lúc khoá tay (8, sau lưng). Legsweep: stall lúc vừa vắt tay qua vai (8).
    static MoveDef Jump(string n, string file, float dmg, float impact, float end) => Baked(Instant(n, dmg, false, 0.6f, TossKeys), file, 0f, impact, end, 0f);
    public static readonly MoveDef JfDdt = Jump("Jumping - DDT", "JfDdt", 7.5f, 17f, 57f);
    public static readonly MoveDef JfDoubleKneeFacebreaker = Jump("Jumping - Double Knee Facebreaker", "JfDoubleKneeFacebreaker", 7.5f, 17f, 57f);
    public static readonly MoveDef JfSitoutFacebuster = Jump("Jumping - Sitout Facebuster", "JfSitoutFacebuster", 5f, 17f, 49f);
    public static readonly MoveDef JfFacebuster = Jump("Jumping - Facebuster", "JfFacebuster", 7.5f, 20f, 55f);
    public static readonly MoveDef ChSlam = Baked(Full("Choke - Slam", ScoopHold, 7.5f, false, 0.5f, SlamExec), "ChSlam", 17f, 25f, 51f, 1.5f);
    public static readonly MoveDef ChSitoutSlam = Baked(Full("Choke - Sitout Slam", ScoopHold, 7.5f, false, 0.5f, SlamExec), "ChSitoutSlam", 17f, 25f, 51f, 1.5f);
    public static readonly MoveDef ChPowerbomb = Baked(Full("Choke - Powerbomb", ScoopHold, 7.5f, false, 0.5f, SlamExec), "ChPowerbomb", 17f, 32f, 55f, 1.5f);
    public static readonly MoveDef ChSitoutPowerbomb = Baked(Full("Choke - Sitout Powerbomb", ScoopHold, 7.5f, false, 0.5f, SlamExec), "ChSitoutPowerbomb", 17f, 32f, 55f, 1.5f);
    public static readonly MoveDef ArPowerbomb = Baked(Full("Argentine - Powerbomb", ScoopHold, 7.5f, false, 0.5f, SlamExec), "ArPowerbomb", 14f, 32f, 57f, 1.5f);
    public static readonly MoveDef ArSitoutPowerbomb = Baked(Full("Argentine - Sitout Powerbomb", ScoopHold, 7.5f, false, 0.5f, SlamExec), "ArSitoutPowerbomb", 14f, 32f, 57f, 1.5f);
    public static readonly MoveDef ArPiledriver = Baked(Full("Argentine - Piledriver", ScoopHold, 10f, false, 0.5f, SlamExec), "ArPiledriver", 14f, 31f, 57f, 1.5f);
    public static readonly MoveDef ArDriver = Baked(Full("Argentine - Driver", ScoopHold, 10f, false, 0.5f, SlamExec), "ArDriver", 14f, 31f, 65f, 1.5f);
    public static readonly MoveDef ArSitoutFacebuster = Baked(Full("Argentine - Sitout Facebuster", ScoopHold, 7.5f, false, 0.5f, SlamExec), "ArSitoutFacebuster", 14f, 27f, 57f, 1.5f);
    public static readonly MoveDef ArFacebuster = Baked(Full("Argentine - Facebuster", ScoopHold, 5f, false, 0.5f, SlamExec), "ArFacebuster", 14f, 27f, 57f, 1.5f);
    public static readonly MoveDef ArWheelbarrowSitoutFacebuster = Baked(Full("Argentine - Wheelbarrow Sitout Facebuster", ScoopHold, 7.5f, false, 0.5f, SlamExec), "ArWheelbarrowSitoutFacebuster", 14f, 31f, 57f, 1.5f);
    public static readonly MoveDef FnSuplex = Baked(Full("Full Nelson - Suplex", FacelockHold, 10f, false, 0.5f, SlamExec), "FnSuplex", 8f, 25f, 55f, 1.5f);
    public static readonly MoveDef FnFacebuster = Baked(Full("Full Nelson - Facebuster", FacelockHold, 7.5f, false, 0.5f, SlamExec), "FnFacebuster", 8f, 21f, 51f, 1.5f);
    public static readonly MoveDef FnSitoutSlam = Baked(Full("Full Nelson - Sitout Slam", FacelockHold, 7.5f, false, 0.5f, SlamExec), "FnSitoutSlam", 8f, 26f, 55f, 1.5f);
    public static readonly MoveDef FnSlam = Baked(Full("Full Nelson - Slam", FacelockHold, 7.5f, false, 0.5f, SlamExec), "FnSlam", 8f, 25f, 53f, 1.5f);
    public static readonly MoveDef LsForward = Baked(Full("Legsweep - Forward", FacelockHold, 5f, false, 0.5f, SlamExec), "LsForward", 8f, 18f, 47f, 1.5f);
    public static readonly MoveDef LsFacebuster = Baked(Full("Legsweep - Facebuster", FacelockHold, 7.5f, false, 0.5f, SlamExec), "LsFacebuster", 8f, 18f, 47f, 1.5f);
    public static readonly MoveDef LsSwingingFacebuster = Baked(Full("Legsweep - Swinging Facebuster", FacelockHold, 10f, false, 0.5f, SlamExec), "LsSwingingFacebuster", 8f, 35f, 65f, 1.5f);
    static readonly bool newFam6 = Fam("Jumping", JfDdt, JfDoubleKneeFacebreaker, JfSitoutFacebuster, JfFacebuster)
        && Fam("Choke", ChSlam, ChSitoutSlam, ChPowerbomb, ChSitoutPowerbomb)
        && Fam("Argentine", ArPowerbomb, ArSitoutPowerbomb, ArPiledriver, ArDriver, ArSitoutFacebuster, ArFacebuster, ArWheelbarrowSitoutFacebuster)
        && Fam("Full Nelson", FnSuplex, FnFacebuster, FnSitoutSlam, FnSlam)
        && Fam("Legsweep", LsForward, LsFacebuster, LsSwingingFacebuster)
        && Ease3(10f, JfSitoutFacebuster, ArFacebuster, LsForward)
        && Ease3(15f, JfDdt, JfDoubleKneeFacebreaker, JfFacebuster, ChSlam, ChSitoutSlam, ChPowerbomb, ChSitoutPowerbomb,
                 ArPowerbomb, ArSitoutPowerbomb, ArSitoutFacebuster, ArWheelbarrowSitoutFacebuster, FnFacebuster, FnSitoutSlam, FnSlam, LsFacebuster)
        && Ease3(20f, ArPiledriver, ArDriver, FnSuplex, LsSwingingFacebuster)
        && MarkThrow(ChSlam, ChSitoutSlam, ChPowerbomb, ChSitoutPowerbomb, ArPowerbomb, ArFacebuster, FnSuplex, FnSlam);
    // ----- u43 (20/12): 6 đòn Fireman Carry + 4 đòn Powerbomb mới (đều STALL). Khung = khung Blender - 1.
    // Fireman Carry: giữ thế ở f30 (Đ nằm ngang vai P). Powerbomb: giữ thế ở mốc R của pbx_common (thường f34, nâng cao f44, crucifix f46).
    public static readonly MoveDef FcSittingSlam = Baked(Full("Fireman Carry - Sitting Slam", FiremanHold, 7.5f, true, 0.5f, SlamExec), "FcSittingSlam", 29f, 41f, 59f, 1.5f);
    public static readonly MoveDef FcThrow = Baked(Full("Fireman Carry - Throw", FiremanHold, 7.5f, false, 0.5f, SlamExec), "FcThrow", 29f, 48f, 61f, 1.5f);
    public static readonly MoveDef FcSpinningFacebuster = Baked(Full("Fireman Carry - Spinning Facebuster", FiremanHold, 7.5f, false, 0.5f, SlamExec), "FcSpinningFacebuster", 29f, 43f, 65f, 1.5f);
    public static readonly MoveDef FcFacebuster = Baked(Full("Fireman Carry - Facebuster", FiremanHold, 7.5f, true, 0.5f, SlamExec), "FcFacebuster", 29f, 43f, 63f, 1.5f);
    public static readonly MoveDef FcDriver = Baked(Full("Fireman Carry - Driver", FiremanHold, 7.5f, true, 0.5f, SlamExec), "FcDriver", 29f, 43f, 67f, 1.5f);
    public static readonly MoveDef FcKneeStrike = Baked(Full("Fireman Carry - Knee Strike", FiremanHold, 7.5f, false, 0.5f, SlamExec), "FcKneeStrike", 29f, 45f, 71f, 1.5f);
    public static readonly MoveDef PbElevated = Baked(Full("Powerbomb - Elevated", PowerbombHold, 10f, false, 0.5f, SlamExec), "PbElevated", 43f, 55f, 77f, 1.5f);
    public static readonly MoveDef PbElevatedSitout = Baked(Full("Powerbomb - Elevated Sitout", PowerbombHold, 10f, true, 0.5f, SlamExec), "PbElevatedSitout", 43f, 55f, 71f, 1.5f);
    public static readonly MoveDef PbCrucifix = Baked(Full("Powerbomb - Crucifix", PowerbombHold, 10f, false, 0.5f, SlamExec), "PbCrucifix", 45f, 57f, 79f, 1.5f);
    public static readonly MoveDef PbCrucifixSitout = Baked(Full("Powerbomb - Crucifix Sitout", PowerbombHold, 10f, true, 0.5f, SlamExec), "PbCrucifixSitout", 45f, 57f, 73f, 1.5f);
    static readonly bool newFam8 = Fam("Fireman Carry", FcSittingSlam, FcThrow, FcSpinningFacebuster, FcFacebuster, FcDriver, FcKneeStrike)
        && Fam("Powerbomb", PbElevated, PbElevatedSitout, PbCrucifix, PbCrucifixSitout)
        && Ease3(15f, SamoanDrop, FcSittingSlam, FcThrow, FcSpinningFacebuster, FcFacebuster, FcDriver, FcKneeStrike, Powerbomb, SitoutPowerbomb)
        && Ease3(20f, PbElevated, PbElevatedSitout, PbCrucifix, PbCrucifixSitout)
        && MarkThrow(FcThrow, FcSpinningFacebuster, Powerbomb, PbElevated, PbCrucifix);

    // ----- u37 (15/12): RUNNING GRAPPLE - đang chạy + S lên Đ đứng (đoạn chạy ~1 m f1-f11 nằm sẵn trong clip). Không stall (Instant).
    // Khung = khung Blender - 1. Sát thương tạm 7.5 (Sunset Flip = pin tức thì, 0), thanh đỏ 15 - sửa trong MoveSettings.txt.
    // Mỗi đòn một họ riêng để đặt counter riêng (bảng CounterTable / ForcedCounterFams).
    static MoveDef RunG(string n, string file, float dmg, float impact, float end) => Baked(Instant(n, dmg, false, 0.6f, TossKeys), file, 0f, impact, end, 0f);
    public static readonly MoveDef RgCrossBody = RunG("Running - Cross Body", "RgCrossBody", 5f, 19f, 47f);
    public static readonly MoveDef RgHurricanrana = RunG("Running - Hurricanrana", "RgHurricanrana", 5f, 29f, 53f);
    public static readonly MoveDef RgSlingblade = RunG("Running - Slingblade", "RgSlingblade", 5f, 31f, 53f);
    public static readonly MoveDef RgSunsetFlip = Rg2(Pinned(RunG("Running - Sunset Flip", "RgSunsetFlip2", 5f, 36f, 63f), 40f));   // u57: bản mới. File RgSunsetFlip cũ GIỮ cho clip nối khoá Gory Special
    static MoveDef Rg2(MoveDef m, bool endProne = false) { m.travels = true; m.faceEnd = true; m.endProne = endProne; return m; }
    public static readonly MoveDef RgJumpingStomp = RunG("Running - Jumping Stomp", "RgJumpingStomp", 5f, 18f, 39f);
    public static readonly MoveDef RgJumpingDoubleStomp = RunG("Running - Jumping Double Stomp", "RgJumpingDoubleStomp", 5f, 18f, 39f);
    public static readonly MoveDef RgJumpingDoubleKnee = RunG("Running - Jumping Double Knee", "RgJumpingDoubleKnee", 5f, 19f, 41f);
    public static readonly MoveDef RgTornadoDdt = Rg2(RunG("Running - Tornado DDT", "RgTornadoDdt", 7.5f, 26f, 67f), true);   // u57: bản mới
    public static readonly MoveDef RgCodeRed = Rg2(Pinned(RunG("Running - Code Red", "RgCodeRed", 7.5f, 23f, 54f), 34f));
    public static readonly MoveDef RgCanadianDestroyer = Rg2(RunG("Running - Canadian Destroyer", "RgCanadianDestroyer", 10f, 24f, 57f));
    public static readonly MoveDef RgBlockbuster = RunG("Running - Blockbuster", "RgBlockbuster", 5f, 20f, 51f);
    static MoveDef Pinned(MoveDef m, float pin) { m.pinFrame = pin; m.attackerFalls = true; return m; }   // không có luật Pin: P ngồi -> nằm rồi đứng dậy
    static readonly bool newFam7 = Fam("Running Cross Body", RgCrossBody) && Fam("Running Hurricanrana", RgHurricanrana) && Fam("Running Slingblade", RgSlingblade)
        && Fam("Running Sunset Flip", RgSunsetFlip) && Fam("Running Jumping", RgJumpingStomp, RgJumpingDoubleStomp, RgJumpingDoubleKnee)
        && Fam("Running Tornado DDT", RgTornadoDdt) && Fam("Running Blockbuster", RgBlockbuster)
        && Fam("Running Code Red", RgCodeRed) && Fam("Running Canadian Destroyer", RgCanadianDestroyer) && Ease3(20f, RgCanadianDestroyer);
    // ô "Running grapple (chạy + S)" - thêm đòn mới ở CUỐI
    public static readonly MoveDef[] AllRunGrab = { RgCrossBody, RgHurricanrana, RgSlingblade, RgSunsetFlip, RgJumpingStomp, RgJumpingDoubleStomp, RgJumpingDoubleKnee, RgTornadoDdt, RgBlockbuster, RgCodeRed, RgCanadianDestroyer };
    // ----- u58 (batch 58): CHẠY + S khi Đ đang QUAY LƯNG. Trong clip Đ quay lưng về P sẵn. touch = khung P chạm Đ (khung bắt đầu không quá touch - 2). Chưa có counter
    static MoveDef Rr(string n, string file, float dmg, float touch, float impact, float end, bool prone)
    {
        var m = Rg2(RunG("Rear Running - " + n, "Rr" + file, dmg, impact, end), prone);
        m.runMax = touch - 2f; m.faceVictimAway = true; m.downTime = 1.6f; m.shake = 0.4f;
        return m;
    }
    public static readonly MoveDef[] AllRunGrabRear = { Rr("Face Plant", "FacePlant", 10f, 12f, 19f, 71f, true), Rr("Leapfrog", "Leapfrog", 12f, 8f, 22f, 79f, true), Rr("Leg Bulldog", "LegBulldog", 12f, 12f, 19f, 79f, true),
        Rr("Reverse Cross Body", "ReverseCrossBody", 10f, 11f, 21f, 79f, true), Rr("Reverse Lariat", "ReverseLariat", 10f, 11f, 20f, 71f, true), Rr("Front Flip Facebuster", "FrontFlipFacebuster", 14f, 12f, 24f, 83f, true),
        Rr("TAW DDT", "TawDdt", 15f, 7f, 48f, 94f, true), Rr("TAW Takedown", "TawTakedown", 13f, 7f, 39f, 85f, false), Rr("TAW Hurricanrana", "TawHurricanrana", 14f, 7f, 38f, 83f, false),
        Rr("TAW Reverse DDT", "TawReverseDdt", 17f, 7f, 36f, 85f, false), Rr("TAW Falling Reverse DDT", "TawFallingReverseDdt", 15f, 7f, 36f, 87f, false) };   // thêm đòn mới ở CUỐI
    // MoveSettings.txt: đòn có cột counter (trước mặt + sau lưng + running grapple)
    public static System.Collections.Generic.HashSet<MoveDef> WithCounterCols()
    {
        var s = new System.Collections.Generic.HashSet<MoveDef>(CounterPool);
        foreach (var m in AllRunGrab) s.Add(m);
        return s;
    }
    // Đợt 2: nhóm Backdrop là đòn SAU LƯNG (ẩn khỏi danh sách trước mặt / đòn tủ, thêm vào cuối AllRear)
    static bool RearOnly(params MoveDef[] ms) { foreach (var m in ms) m.rearOnly = true; return true; }
    static readonly bool rearInit = RearOnly(BdSuplex, BdDriver, BdSpinoutPowerbomb, BdSpinoutSitoutPowerbomb, BdFacebuster, BdSitoutFacebuster);

    // ----- u53 (23/12/2026): batch 52 - 10 đòn mới (khung = khung Blender - 1). Độ dài thanh đỏ = sát thương x 2, riêng 2 đòn pin = 10.
    // Họ Rear Waistlock (sau lưng, + German Suplex): CHƯA có họ phản đòn (chờ người dùng chọn).
    static MoveDef Travel(MoveDef m, float thud) { m.travels = true; m.thud = thud; return m; }
    static MoveDef PinAt(MoveDef m, float f) { m.pinFrame = f; return m; }
    public static readonly MoveDef WlRollingSuplex = Travel(Baked(Full("Rear Waistlock - Rolling Suplex", SuplexHold, 10f, true, 0.6f, SlamExec), "WlRollingSuplex", 14f, 79f, 101f, 1.5f), 27f);
    public static readonly MoveDef WlRollingPin = PinAt(Travel(Baked(Full("Rear Waistlock - Rolling Pin", SuplexHold, 0f, false, 0.6f, SlamExec), "WlRollingPin", 14f, 47f, 99f, 1.5f), 27f), 67f);
    public static readonly MoveDef WlFacebuster = Baked(Full("Rear Waistlock - Facebuster", SuplexHold, 5f, false, 0.5f, SlamExec), "WlFacebuster", 14f, 27f, 45f, 1.5f);
    public static readonly MoveDef WlSitoutFacebuster = Baked(Full("Rear Waistlock - Sitout Facebuster", SuplexHold, 7.5f, false, 0.5f, SlamExec), "WlSitoutFacebuster", 14f, 27f, 51f, 1.5f);
    public static readonly MoveDef EcSitoutSlam = Baked(Full("Electric Chair - Sitout Slam", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "EcSitoutSlam", 25f, 37f, 59f, 1.5f);
    public static readonly MoveDef EcFacebuster = Baked(Full("Electric Chair - Facebuster", PowerbombHold, 5f, false, 0.5f, SlamExec), "EcFacebuster", 25f, 37f, 53f, 1.5f);
    public static readonly MoveDef EcSitoutFacebuster = Baked(Full("Electric Chair - Sitout Facebuster", PowerbombHold, 7.5f, false, 0.5f, SlamExec), "EcSitoutFacebuster", 25f, 37f, 59f, 1.5f);
    public static readonly MoveDef HrPin = Pin("Hurricanrana - Pin", "HrPin", 27f, 49f, 71f);
    public static readonly MoveDef HrDriver = Baked(Instant("Hurricanrana - Driver", 10f, false, 0.6f, TossKeys), "HrDriver", 0f, 29f, 63f, 0f);
    public static readonly MoveDef HrSeatedSenton = Baked(Instant("Hurricanrana - Seated Senton", 7.5f, false, 0.6f, TossKeys), "HrSeatedSenton", 0f, 25f, 57f, 0f);
    static readonly bool newFam9 = Fam("Rear Waistlock", GermanSuplex, WlRollingSuplex, WlRollingPin, WlFacebuster, WlSitoutFacebuster)
        && Fam("Electric Chair", EcSitoutSlam, EcFacebuster, EcSitoutFacebuster) && Fam("Hurricanrana", HrPin, HrDriver, HrSeatedSenton)
        && Ease3(20f, WlRollingSuplex, HrDriver) && Ease3(10f, WlRollingPin, HrPin, WlFacebuster, EcFacebuster)
        && Ease3(15f, WlSitoutFacebuster, EcSitoutSlam, EcSitoutFacebuster, HrSeatedSenton);
    // đứng dưới sàn khi giữ thế (không nhấc Đ lên): không đung đưa chân tay
    static bool NoDangle(params MoveDef[] ms) { foreach (var m in ms) m.noDangle = true; return true; }
    static readonly bool noDangleInit = NoDangle(VerticalSuplex, Brainbuster, InvertedSuplex, BdSuplex, BdDriver, BdSpinoutPowerbomb, BdSpinoutSitoutPowerbomb, BdFacebuster, BdSitoutFacebuster,
        BodySlam, SitoutSlamPiledriver, FallawaySlam, FallingPowerslamBody);

    // u57: thế giữ như họ Piledriver (đầu Đ kẹp trong háng P). Clip counter dùng của Underhook vì cùng thế giữ
    public static readonly MoveDef CodeRed = PinAt(Rg2(Baked(Full("Code Red", PowerbombHold, 7.5f, true, 0.5f, SlamExec), "CodeRed", 13f, 34f, 65f, 0f)), 45f);
    public static readonly MoveDef CanadianDestroyer = Rg2(Baked(Full("Canadian Destroyer", PowerbombHold, 10f, false, 0.5f, SlamExec), "CanadianDestroyer", 13f, 36f, 69f, 0f));
    static readonly bool newFam10 = Fam("Piledriver", CodeRed, CanadianDestroyer) && Ease3(20f, CanadianDestroyer) && NoDangle(CodeRed, CanadianDestroyer)
        && ClipFam("Underhook", CodeRed, CanadianDestroyer) && ClipFam("Full Nelson", GermanSuplex, WlRollingSuplex, WlRollingPin, WlFacebuster, WlSitoutFacebuster);
    static bool ClipFam(string f, params MoveDef[] ms) { foreach (var m in ms) m.clipFam = f; return true; }

    // u57: chỉ vào được qua clip nối khoá (WrestlerLockChain.cs), không hiện trong bộ đòn
    public static readonly MoveDef LkFigureFourRev = Rev();
    static MoveDef Rev() { var m = Lk("Reverse Figure Four", "LkFigureFourRev", 2, 0f, true, true); m.selfProne = true; return m; }
    static MoveDef LockPin(string n, string file, float pin, float loop, float end, bool falls, bool pinOut)
    {
        var m = Baked(Instant(n, 0f, falls, 0.6f, TossKeys), file, 0f, 0f, end, 0f);
        m.pinFrame = pin; m.pinLoop = loop; m.pinOut = pinOut; m.faceEnd = true; m.downTime = 0.4f;
        return m;
    }
    public static readonly MoveDef[] LockPins = { LockPin("Pin", "PinCover", 11f, 34f, 59f, false, true), LockPin("Backslide Pin", "PinBackslide", 0f, 24f, 55f, false, true),
        LockPin("Sunset Flip Pin", "RgSunsetFlip", 30f, 0f, 49f, true, false), LockPin("Rolling Pin", "WlRollingPin", 67f, 0f, 99f, false, false) };

    // u56: khoá đứng (máu mất mỗi giây như khoá nằm)
    public static readonly MoveDef LkBearHug = StLock("Lock - Bear Hug", "StBearHug", 21f, 0.4f), LkGuillotine = StLock("Front Headlock - Guillotine", "StGuillotine", 23f),
        LkChokeLift = StLock("Lock - Choke Lift", "StChokeLift", 21f, 0.4f), LkStKimura = StLock("Lock - Standing Kimura", "StKimura", 25f),
        LkSleeper = StLock("Lock - Sleeper Hold", "StSleeper", 19f), LkCobra = StLock("Lock - Cobra Clutch", "StCobraClutch", 21f), LkFullNelson = StLock("Lock - Full Nelson", "StFullNelson", 19f),
        LkTortureRack = StLock("Lock - Torture Rack", "StTortureRack", 21f, 0.5f), LkAbdominal = StLock("Lock - Abdominal Stretch", "StAbdominal", 27f), LkGory = StLock("Lock - Gory Special", "StGory", 35f, 0.5f);

    // ----- u58 (batch 58): họ Front Headlock (tên họ trong code vẫn là "Front facelock"): 4 đòn DDT mới, chưa có đòn phản -----
    static MoveDef Fh(string n, string file, float dmg, float impact, float end, bool prone)
    {
        var m = Baked(Full("Front Headlock - " + n, FacelockHold, dmg, false, 0.45f, SlamExec), file, 7f, impact, end, 3f);
        m.endProne = prone; m.faceEnd = true; m.noDangle = true; m.counters = new string[0];
        return m;
    }
    public static readonly MoveDef FhElevatedDdt = Fh("Elevated DDT", "FhElevatedDdt", 18f, 44f, 95f, false);
    public static readonly MoveDef FhUnderhookDdt = Fh("Underhook DDT", "FhUnderhookDdt", 16f, 32f, 83f, true);
    public static readonly MoveDef FhElevatedUnderhookDdt = Fh("Elevated Underhook DDT", "FhElevatedUnderhookDdt", 20f, 51f, 99f, false);
    public static readonly MoveDef FhFrontFlipDdt = Fh("Front Flip DDT", "FhFrontFlipDdt", 17f, 30f, 91f, true);
    static readonly bool newFam11 = Fam("Front facelock", FhElevatedDdt, FhUnderhookDdt, FhElevatedUnderhookDdt, FhFrontFlipDdt) && Goes(FhFrontFlipDdt) && FaceEnd(Ddt, SideFallingSlam, SideSlam, SideSitoutSlam, SideSuplex, SideMoonsaultSlam)
        && Struck(34f, RipcordClothesline) && Struck(36f, RipcordKneeStrike) && Struck(50f, Rainmaker) && Struck(51f, RainTrigger);
    static bool Goes(params MoveDef[] ms) { foreach (var m in ms) m.travels = true; return true; }
    static bool FaceEnd(params MoveDef[] ms) { foreach (var m in ms) m.faceEnd = true; return true; }
    static bool Struck(float floor, MoveDef m) { m.strikeHit = true; m.thud = floor; m.faceEnd = true; return true; }

    public static readonly MoveDef TopBulldog = Away(Top("Bulldog", "Bulldog", 10f, 25f, 30f, 59f, endProne: true));
    static MoveDef Away(MoveDef m) { m.faceVictimAway = true; return m; }
    public static readonly MoveDef TopCutter = Falls(Top("Cutter", "Cutter", 18f, 25f, 32f, 49f, endProne: true));   // hết clip P còn nằm ngửa
    static MoveDef Falls(MoveDef m) { m.attackerFalls = true; return m; }

    // Bộ đòn mặc định (vật trước mặt): [hướng 0=giữa 1=↑ 2=↓ 3=← 4=→][nút 0=S 1=P 2=T]
    public static readonly MoveDef[,] DefaultFront =
    {
        { BodySlam, SnapSuplex, HipToss },
        { VerticalSuplex, Brainbuster, InvertedSuplex },
        { Powerbomb, PressSlam, Ddt },
        { Cutter, Hurricanrana, Spinebuster },
        { Piledriver, Tombstone, SitoutPowerbomb },
    };

    // Tất cả đòn vật trước mặt (dùng cho màn chọn bộ đòn). Phải khai báo SAU các đòn ở trên.
    public static readonly MoveDef[] All = { BodySlam, SnapSuplex, HipToss, VerticalSuplex, Brainbuster, InvertedSuplex, Powerbomb, SamoanDrop, Ddt,
                                              Cutter, Hurricanrana, PressSlam, Spinebuster, Piledriver, Tombstone, SitoutPowerbomb,
                                              SnapmareTakedown, SnapmareJawbreaker,
                                              SitoutSlamPiledriver, FallawaySlam, FallingPowerslamBody, FallingPowerslamShoulder, SitoutSidePowerslam,
                                              ShoulderSitoutDriver, BbOverhead, BbFlapjack, BbBridgeSuplex,
                                              RipcordClothesline, RipcordKneeStrike, PiledriverKneeling, PiledriverFacebuster, PiledriverSitoutFacebuster,
                                              BtbKneelingDriver, BtbSitoutDriver, BtbSlam, BtbSitoutSlam, BdSuplex, BdDriver, BdSpinoutPowerbomb, BdSpinoutSitoutPowerbomb, BdFacebuster, BdSitoutFacebuster, HlTakedown, HlBulldog, HlDriver, UhSuplex, UhFacebuster, UhSitoutFacebuster, UhKneelingPiledriver, UhSitoutPiledriver, UhPowerbomb, UhSitoutPowerbomb,
                                              SideFallingSlam, SideSlam, SideSitoutSlam, SideSuplex, SideMoonsaultSlam,
                                              GwSuplex, GwPowerbomb, GwSitoutPowerbomb, GwPiledriver, RsSitoutPiledriver, RsKneelingPiledriver, RsSlam, RsSitoutSlam,
                                              PinSmallPackage,
                                              JfDdt, JfDoubleKneeFacebreaker, JfSitoutFacebuster, JfFacebuster, ChSlam, ChSitoutSlam, ChPowerbomb, ChSitoutPowerbomb,
                                              LsForward, LsFacebuster, LsSwingingFacebuster,
                                              FcSittingSlam, FcThrow, FcSpinningFacebuster, FcFacebuster, FcDriver, FcKneeStrike,
                                              PbElevated, PbElevatedSitout, PbCrucifix, PbCrucifixSitout,
                                              HrPin, HrDriver, HrSeatedSenton,
                                              LkBearHug, LkGuillotine, LkChokeLift, LkStKimura, CodeRed, CanadianDestroyer, FhElevatedDdt, FhUnderhookDdt, FhElevatedUnderhookDdt, FhFrontFlipDdt };   // u56: khoá đứng   // thêm đòn mới ở CUỐI để không lệch bộ đòn đã lưu
    public static readonly string[] DirNames = { "Không bấm", "Lên", "Xuống", "Trái", "Phải" };
    public static readonly string[] ButtonNames = { "A", "Z", "X" };

    public static int[] DefaultIndices()
    {
        var r = new int[15];
        for (int d = 0; d < 5; d++)
            for (int b = 0; b < 3; b++)
                r[d * 3 + b] = System.Array.IndexOf(All, DefaultFront[d, b]);
        return r;
    }

    public static MoveDef[,] FromIndices(int[] idx)
    {
        if (idx == null || idx.Length != 15) return DefaultFront;
        var m = new MoveDef[5, 3];
        for (int d = 0; d < 5; d++)
            for (int b = 0; b < 3; b++)
            {
                int i = idx[d * 3 + b];
                m[d, b] = i >= 0 && i < All.Length && !All[i].rearOnly ? All[i] : DefaultFront[d, b];
            }
        return m;
    }

    // ----- Họ đòn + bảng MOVE_COUNTER (đang bị họ X → phản bằng một đòn thuộc họ Y) -----
    static bool Fam(string f, params MoveDef[] ms) { foreach (var m in ms) m.family = f; return true; }
    static readonly bool famInit = Fam("Suplex", VerticalSuplex, Brainbuster, SnapSuplex, InvertedSuplex) && Fam("Body Slam", BodySlam)
        && Fam("Press", PressSlam) && Fam("Front Waistlock Lift", Spinebuster) && Fam("Fireman Carry", SamoanDrop)
        && Fam("Powerbomb", Powerbomb, SitoutPowerbomb) && Fam("Piledriver", Piledriver) && Fam("Shoulder", Tombstone)
        && Fam("Front facelock", Ddt) && Fam("Snapmare", Cutter, SnapmareTakedown, SnapmareJawbreaker) && Fam("Hurricanrana", Hurricanrana) && Fam("Belly to belly", HipToss);
    static readonly System.Collections.Generic.Dictionary<string, string[]> CounterTable = new System.Collections.Generic.Dictionary<string, string[]>
    {
        { "Suplex", new[] { "Suplex", "Front facelock" } },
        { "Front Waistlock Lift", new[] { "Front facelock" } },
        { "Fireman Carry", new[] { "Front facelock", "Rear Facelock", "Jumping" } },
        { "Powerbomb", new[] { "Hurricanrana", "Jumping" } },
        { "Shoulder", new[] { "Shoulder", "Rear Facelock" } },
        { "Front facelock", new[] { "Front Waistlock Lift" } },
        { "Belly to belly", new[] { "Belly to belly" } },
        { "Hurricanrana", new[] { "Powerbomb" } },
        { "Piledriver", new[] { "Back to belly" } },       // Back to belly phản Piledriver + Underhook
        { "Underhook", new[] { "Back to belly" } },
        { "Backdrop", new[] { "Headlock" } },              // Headlock phản Backdrop và ngược lại
        { "Headlock", new[] { "Backdrop" } },
        { "Side", new[] { "Side", "Ripcord", "Legsweep" } },                    // 11/12 (+15/12 Legsweep)
        { "Ripcord", new[] { "Side", "Spinning Ripcord", "Legsweep" } },
        { "Spinning Ripcord", new[] { "Ripcord", "Side", "Legsweep" } },
        { "Rear Leap", new[] { "Electric Chair" } },
        { "Electric Chair", new[] { "Rear Leap" } },
        { "Rear Facelock", new[] { "Snapmare" } },
        { "Rear Waistlock", new[] { "Snapmare" } },                  // u57 (họ German)
        { "Snapmare", new[] { "Rear Facelock", "Full Nelson" } },
        { "Gutwrench", new[] { "Gutwrench", "Reverse Shoulder" } },   // 14/12
        { "Reverse Shoulder", new[] { "Hurricanrana" } },
        { "Jumping", new[] { "Choke" } },                             // 15/12
        { "Choke", new[] { "Jumping" } },
        { "Argentine", new[] { "Rear Facelock" } },
        { "Full Nelson", new[] { "Snapmare" } },
        { "Legsweep", new[] { "Legsweep", "Ripcord", "Side" } },
        { "Running Cross Body", new[] { "Body Slam" } },                // 15/12 running grapple
        { "Running Hurricanrana", new[] { "Powerbomb" } },
        { "Running Slingblade", new[] { "Ripcord" } },
        { "Running Sunset Flip", new[] { "Back to belly" } },
        { "Running Jumping", new[] { "Choke" } },
        { "Running Tornado DDT", new[] { "Belly to belly" } },
        { "Running Code Red", new[] { "Back to belly" } }, { "Running Canadian Destroyer", new[] { "Back to belly" } },   // u57
        // Body Slam, Press, Snapmare, Piledriver: chưa có (tính sau)
    };
    // Họ đòn mới: luôn được phản bởi họ này (kể cả khi MoveSettings.txt cũ chưa có)
    static readonly System.Collections.Generic.Dictionary<string, string[]> ForcedCounterFams = new System.Collections.Generic.Dictionary<string, string[]>
    {
        { "Piledriver", new[] { "Back to belly" } }, { "Underhook", new[] { "Back to belly" } },
        { "Backdrop", new[] { "Headlock" } }, { "Headlock", new[] { "Backdrop" } },
        { "Side", new[] { "Side", "Ripcord", "Legsweep" } }, { "Ripcord", new[] { "Side", "Spinning Ripcord", "Legsweep" } }, { "Spinning Ripcord", new[] { "Ripcord", "Side", "Legsweep" } },
        { "Rear Leap", new[] { "Electric Chair" } }, { "Electric Chair", new[] { "Rear Leap" } },
        { "Rear Facelock", new[] { "Snapmare" } }, { "Snapmare", new[] { "Rear Facelock", "Full Nelson" } },
        { "Fireman Carry", new[] { "Front facelock", "Rear Facelock", "Jumping" } }, { "Shoulder", new[] { "Rear Facelock" } },   // u43: + Front facelock
        { "Gutwrench", new[] { "Gutwrench", "Reverse Shoulder" } }, { "Reverse Shoulder", new[] { "Hurricanrana" } },
        { "Powerbomb", new[] { "Hurricanrana", "Jumping" } }, { "Hurricanrana", new[] { "Powerbomb" } },   // 15/12; u43: Powerbomb <-> Hurricanrana
        { "Jumping", new[] { "Choke" } }, { "Choke", new[] { "Jumping" } }, { "Argentine", new[] { "Rear Facelock" } },
        { "Full Nelson", new[] { "Snapmare" } }, { "Legsweep", new[] { "Legsweep", "Ripcord", "Side" } },
        { "Running Cross Body", new[] { "Body Slam" } }, { "Running Hurricanrana", new[] { "Powerbomb" } }, { "Running Slingblade", new[] { "Ripcord" } },   // 15/12
        { "Running Sunset Flip", new[] { "Back to belly" } }, { "Running Jumping", new[] { "Choke" } }, { "Running Tornado DDT", new[] { "Belly to belly" } },
        { "Rear Waistlock", new[] { "Snapmare" } }, { "Running Code Red", new[] { "Back to belly" } }, { "Running Canadian Destroyer", new[] { "Back to belly" } },   // u57
    };
    // Các đòn (trong danh sách trước mặt) dùng để phản đòn m; null nếu không có.
    // Ưu tiên danh sách trong MoveSettings.txt (m.counters); chưa có thì dùng bảng họ đòn mặc định.
    public static MoveDef[] CounterMovesFor(MoveDef m)
    {
        if (m == null) return null;
        var names = m.counters != null ? m.counters : DefaultCounterNames(m);
        string[] forced;
        bool hasForced = m.family != null && ForcedCounterFams.TryGetValue(m.family, out forced);
        if ((names == null || names.Length == 0) && !hasForced) return null;
        if (names == null) names = new string[0];
        var list = new System.Collections.Generic.List<MoveDef>();
        foreach (var x in CounterPool)
            if (x.baked != null && (System.Array.IndexOf(names, x.name) >= 0 || (hasForced && x.family != null && System.Array.IndexOf(ForcedCounterFams[m.family], x.family) >= 0))) list.Add(x);
        return list.Count > 0 ? list.ToArray() : null;
    }

    // Danh sách mặc định theo họ đòn (dùng để tạo file MoveSettings.txt lần đầu)
    public static string[] DefaultCounterNames(MoveDef m)
    {
        if (m == null || m.family == null || !CounterTable.TryGetValue(m.family, out var fams)) return new string[0];
        var list = new System.Collections.Generic.List<string>();
        foreach (var x in CounterPool) if (x.family != null && System.Array.IndexOf(fams, x.family) >= 0 && x.baked != null) list.Add(x.name);
        return list.ToArray();
    }

    static readonly bool dangleInit = MarkDangleArms(PressSlam, ElectricChair, BodySlam);
    // ----- Danh sách cho màn chọn -----
    public static readonly MoveDef[] AllRear = { GermanSuplex, ElectricChair,
                                                  RlSeatedSenton, RlReverseHurricanrana, RlFrontRollUp, RflSuplex, RflFallingSlam, RflSitoutSlam, RflRollingFacebuster, RflInvertedDdt,
                                                  Rainmaker, RainTrigger, OneWingedAngel,
                                                  BdSuplex, BdDriver, BdSpinoutPowerbomb, BdSpinoutSitoutPowerbomb, BdFacebuster, BdSitoutFacebuster,
                                                  PinSchoolboy, PinCrucifix, PinCrucifixDriver,
                                                  ArPowerbomb, ArSitoutPowerbomb, ArPiledriver, ArDriver, ArSitoutFacebuster, ArFacebuster, ArWheelbarrowSitoutFacebuster,
                                                  FnSuplex, FnFacebuster, FnSitoutSlam, FnSlam,
                                                  WlRollingSuplex, WlRollingPin, WlFacebuster, WlSitoutFacebuster, EcSitoutSlam, EcFacebuster, EcSitoutFacebuster,
                                                  LkSleeper, LkCobra, LkFullNelson, LkTortureRack, LkAbdominal, LkGory };   // thêm đòn mới ở CUỐI
    // Đòn dùng được trong hệ thống counter: trước mặt + sau lưng
    static MoveDef[] counterPool;
    public static MoveDef[] CounterPool
    {
        get
        {
            if (counterPool == null)
            {
                var l = new System.Collections.Generic.List<MoveDef>(All);
                foreach (var m in AllRear) if (!l.Contains(m)) l.Add(m);   // Backdrop có ở cả hai danh sách
                counterPool = l.ToArray();
            }
            return counterPool;
        }
    }
    public static readonly MoveDef[] AllGround = { Armbar, AnkleLock, CamelClutch, FigureFour, FrontFacelockGround,
        Lk("Triangle Choke", "LkTriangle", 0, 37f, false, true), Lk("Rear Naked Choke (Supine)", "LkRncBack", 0, 41f, false, true), Lk("Kimura", "LkKimura", 1, 37f, true, false),
        Lk("Crossface", "LkCrossface", 1, 43f, true, true), Lk("Rear Naked Choke (Prone)", "LkRnc", 1, 41f, true, true), Lk("Sharpshooter", "LkSharpshooter", 2, 45f, true, false),
        Lk("Boston Crab", "LkBostonCrab", 2, 41f, true, false), Lk("STF", "LkStf", 3, 45f, true, true), Lk("Half Crab", "LkHalfCrab", 3, 39f, true, false),
        Lk("Anaconda Vise", "LkAnaconda", 0, 37f, false, true), Lk("Lying Dragon Sleeper", "LkLyingDragon", 0, 39f, false, true, 0.4f), Lk("Dragon Sleeper", "LkDragonSleeper", 0, 33f, false, false, 0.45f),
        Lk("Head Scissors", "LkHeadScissors", 0, 33f, false, true), Lk("Straitjacket Choke", "LkStraitjacket", 0, 33f, false, false, 0.45f), Lk("Mandible Claw", "LkMandibleClaw", 0, 27f, false, false),
        Lk("Rings of Saturn", "LkRingsOfSaturn", 1, 41f, true, true), Lk("Bow and Arrow", "LkBowAndArrow", 1, 43f, false, true, 0.5f), Lk("Fujiwara Armbar", "LkFujiwara", 1, 33f, true, true),
        Lk("Texas Cloverleaf", "LkCloverleaf", 2, 41f, true, false), Lk("Liontamer", "LkLiontamer", 2, 45f, true, false, 0.45f), Lk("Spinning Toe Hold", "LkToeHold", 2, 37f, false, false),
        Lk("Heel Hook", "LkHeelHook", 2, 33f, false, true), Lk("Kneebar", "LkKneebar", 2, 37f, false, true), Lk("Stump Puller", "LkStumpPuller", 2, 43f, false, false),
        Lk("Muta Lock", "LkMutaLock", 3, 43f, true, true), Lk("Romero Special (Surfboard)", "LkRomero", 3, 55f, false, true, 0.5f), Lk("Calf Crusher", "LkCalfCrusher", 3, 37f, true, true),
        Lk("Grapevine Ankle Lock", "LkGrapevine", 3, 37f, true, true), Lk("Cattle Mutilation", "LkCattle", 3, 49f, true, true),
        // u58: đòn QUẬT (không phải khoá): diễn 1 lần rồi trừ máu
        Gd("Curb Stomp", "GdCurbStomp", 1, 16f, 51f, 83f, true, false), Gd("Deadlift Powerbomb", "GdPowerbomb", 2, 18f, 79f, 103f, false, false), Gd("Deadlift Suplex", "GdSuplex", 1, 17f, 97f, 111f, false, true),
        Gd("Deadlift German", "GdGerman", 3, 18f, 80f, 103f, false, true), Gd("Catapult", "GdCatapult", 2, 12f, 41f, 87f, true, false), Gd("Spine Kick", "GdSpineKick", 0, 10f, 31f, 73f, false, false) };   // thêm đòn mới ở CUỐI
    static MoveDef Gd(string n, string file, int pos, float dmg, float impact, float end, bool prone, bool falls)
    {
        var m = Baked(Instant(n, dmg, falls, 0.6f, TossKeys), file, 0f, impact, end, 0f);
        m.groundPos = pos; m.endProne = prone; m.travels = true; m.faceEnd = true; m.downTime = 1.8f; m.shake = 0.4f;
        return m;
    }
    static readonly bool posInit = SetPos(Armbar, 0) && SetPos(AnkleLock, 3) && SetPos(CamelClutch, 1) && SetPos(FigureFour, 2) && SetPos(FrontFacelockGround, 1);
    // ----- u56 (24/12/2026): 29 đòn khoá nằm sàn mới + 10 khoá đứng (Blender\\Khoa, export_new30.py). Khung = khung Blender - 1, vòng siết 24 khung -----
    // pos: 0 Đầu·Ngửa, 1 Đầu·Úp, 2 Chân·Ngửa, 3 Chân·Úp. up: hết khoá Đ nằm úp. pFalls: P đang nằm / ngồi bệt (buông thì nằm rồi dậy). fade: chuyển mềm khi buông
    static MoveDef Lk(string n, string file, int pos, float loop, bool up, bool pFalls, float fade = 0.3f)
    {
        var m = Sub(n, file, loop, 24f);
        m.groundPos = pos; m.endProne = up; m.attackerFalls = pFalls; m.outFade = fade;
        return m;
    }
    static MoveDef StLock(string n, string file, float loop, float fade = 0.3f)
    {
        var m = Sub(n, file, loop, 24f);
        m.standLock = true; m.attackerFalls = false; m.outFade = fade;
        return m;
    }
    static bool SetPos(MoveDef m, int p) { m.groundPos = p; m.endProne = p == 1 || p == 3; return true; }   // u56: khoá cũ ở thế úp thì hết khoá vẫn nằm úp
    static readonly bool camelInit = CamelStand();
    static bool CamelStand() { CamelClutch.attackerFalls = false; return true; }
    // ----- Đ ngồi trên dây góc đài -----
    public static readonly MoveDef Superplex = Aimed("Superplex", "Superplex", 22f, 26f, 38f);
    public static readonly MoveDef Frankensteiner = AimedStand("Frankensteiner", "Frankensteiner", 20f, 25f, 40f);
    static MoveDef AimedStand(string n, string f, float d, float i, float e) { var m = Aimed(n, f, d, i, e); m.attackerFalls = false; return m; }
    // u52: 3 kiểu ném từ thế giữ (đúp mũi tên, WrestlerClips.cs) - không nằm trong bộ đòn
    static MoveDef Toss(string n, string f, float d, float i, float e, float down) { var m = AimedStand(n, f, d, i, e); m.downTime = down; m.shake = 0.15f; return m; }
    public static readonly MoveDef ThrowIntoRing = Toss("Ném vào đài", "BsThrowIntoRing", 5f, 47f, 59f, 1.4f);
    public static readonly MoveDef ThrowToApron = Toss("Ném ra apron", "BsThrowToApron", 5f, 40f, 59f, 1.6f);
    public static readonly MoveDef ThrowOnTable = Toss("Ném lên bàn", "BsThrowTable", 3f, 38f, 61f, 1.8f);
    // u58 (batch 58): P đứng ở cuối, Đ ngửa
    static MoveDef Super(string n, string f, float d, float i, float e, float pin = -1f) { var m = AimedStand(n, f, d, i, e); m.faceEnd = true; m.pinFrame = pin; return m; }
    public static readonly MoveDef SuperPowerbomb = Super("Super Powerbomb", "SuperPowerbomb", 24f, 65f, 91f);
    public static readonly MoveDef SuperCodeRed = Super("Super Code Red", "SuperCodeRed", 23f, 59f, 95f, 66f);
    public static readonly MoveDef SuperSpanishFly = Super("Super Spanish Fly", "SuperSpanishFly", 23f, 55f, 75f);
    public static readonly MoveDef MuscleBuster = Super("Muscle Buster", "SuperMuscleBuster", 22f, 67f, 103f);
    public static readonly MoveDef[] AllCornerTop = { Superplex, Frankensteiner, SuperPowerbomb, SuperCodeRed, SuperSpanishFly, MuscleBuster };   // thêm đòn mới ở CUỐI
    public static int[] DefaultCorner() => new[] { 0, 1, 0 };
    // u34: Đ dựa góc (sau khi bị ép vào góc): A khi đứng gần / chạy + A
    public static readonly MoveDef[] AllCornerStand = { CnMountedPunches, CnShoulderBarge };            // thêm đòn mới ở CUỐI
    public static readonly MoveDef[] AllCornerRun = { CnStingerSplash, CnHipAttack, CnCannonball };    // thêm đòn mới ở CUỐI
    // ----- u48 (22/12/2026): 30 đòn Big / Running strike mới (Blender\\Strike, export_new25.py). Dùng cho cả S+A và chạy+A. Khung = Blender - 1 -----
    public static readonly MoveDef StSuperkick = Big("Superkick", "Superkick", 14f, false, 16f, 53f);
    public static readonly MoveDef StRoundhouseKick = Big("Roundhouse Kick", "RoundhouseKick", 12f, false, 11f, 41f);
    public static readonly MoveDef StBicycleKick = Big("Bicycle Kick", "BicycleKick", 13f, false, 14f, 45f);
    public static readonly MoveDef StJumpingSideKick = Big("Jumping Side Kick", "JumpingSideKick", 12f, false, 13f, 45f);
    public static readonly MoveDef StSpinningBackKick = Big("Spinning Back Kick", "SpinningBackKick", 12f, false, 15f, 47f);
    public static readonly MoveDef StHeelKick = Big("Heel Kick", "HeelKick", 11f, false, 11f, 41f);
    public static readonly MoveDef StSpinningHeelKick = Big("Spinning Heel Kick", "SpinningHeelKick", 14f, false, 16f, 57f);
    public static readonly MoveDef StSpinningHookKick = Big("Spinning Hook Kick", "SpinningHookKick", 14f, false, 17f, 47f);
    public static readonly MoveDef StDropkick = Big("Dropkick", "Dropkick", 12f, false, 13f, 51f);
    public static readonly MoveDef StSingleLegDropkick = Big("Single Leg Dropkick", "SingleLegDropkick", 12f, false, 14f, 53f);
    public static readonly MoveDef StHeavyPunch = Big("Heavy Punch", "HeavyPunch", 11f, false, 13f, 43f);
    public static readonly MoveDef StSupermanPunch = Big("Superman Punch", "SupermanPunch", 13f, false, 13f, 43f);
    public static readonly MoveDef StDiscusPunch = Big("Discus Punch", "DiscusPunch", 12f, false, 17f, 47f);
    public static readonly MoveDef StBackElbow = Big("Back Elbow", "BackElbow", 10f, false, 10f, 41f);
    public static readonly MoveDef StFlyingBackElbow = Big("Flying Back Elbow", "FlyingBackElbow", 12f, false, 14f, 59f);
    public static readonly MoveDef StSpinningBackElbow = Big("Spinning Back Elbow", "SpinningBackElbow", 12f, false, 14f, 45f);
    public static readonly MoveDef StDiscusElbow = Big("Discus Elbow", "DiscusElbow", 12f, false, 17f, 47f);
    public static readonly MoveDef StFlyingElbow = Big("Flying Elbow", "FlyingElbow", 12f, false, 14f, 57f);
    public static readonly MoveDef StEuropeanUppercut = Big("European Uppercut", "EuropeanUppercut", 10f, false, 11f, 41f);
    public static readonly MoveDef StFlyingEuropeanUppercut = Big("Flying European Uppercut", "FlyingEuropeanUppercut", 12f, false, 14f, 59f);
    public static readonly MoveDef StHighKnee = Big("High Knee", "HighKnee", 11f, false, 11f, 41f);
    public static readonly MoveDef StBicycleKnee = Big("Bicycle Knee", "BicycleKnee", 13f, false, 14f, 45f);
    public static readonly MoveDef StFlyingKnee = Big("Flying Knee", "FlyingKnee", 14f, false, 15f, 59f);
    public static readonly MoveDef StFlyingClothesline = Big("Flying Clothesline", "FlyingClothesline", 12f, false, 14f, 57f);
    public static readonly MoveDef StDiscusClothesline = Big("Discus Clothesline", "DiscusClothesline", 14f, false, 17f, 51f);
    public static readonly MoveDef StHeadbutt = Big("Headbutt", "Headbutt", 10f, false, 11f, 43f);
    public static readonly MoveDef StFlyingHeadbutt = Big("Flying Headbutt", "FlyingHeadbutt", 12f, false, 14f, 57f);
    public static readonly MoveDef StShoulderTackle = Big("Shoulder Tackle", "ShoulderTackle", 10f, false, 11f, 41f);
    public static readonly MoveDef StFlyingShoulderTackle = Big("Flying Shoulder Tackle", "FlyingShoulderTackle", 12f, false, 14f, 71f);
    // Đợt 2 - H: hai loại riêng. Big strike = S + A (đứng tại chỗ). Running strike = chạy + A.
    public static readonly MoveDef[] AllBig = { BigBoot, FrontDropkick, Clothesline, StSuperkick, StRoundhouseKick, StBicycleKick, StJumpingSideKick, StSpinningBackKick, StHeelKick, StSpinningHeelKick, StSpinningHookKick, StDropkick, StSingleLegDropkick, StHeavyPunch, StSupermanPunch, StDiscusPunch, StBackElbow, StFlyingBackElbow, StSpinningBackElbow, StDiscusElbow, StFlyingElbow, StEuropeanUppercut, StFlyingEuropeanUppercut, StHighKnee, StBicycleKnee, StFlyingKnee, StFlyingClothesline, StDiscusClothesline, StHeadbutt, StFlyingHeadbutt, StShoulderTackle, StFlyingShoulderTackle };   // thêm đòn mới ở CUỐI
    public static readonly MoveDef[] AllRunning = { Spear, CrossBody, Clothesline, FrontDropkick, StSuperkick, StRoundhouseKick, StBicycleKick, StJumpingSideKick, StSpinningBackKick, StHeelKick, StSpinningHeelKick, StSpinningHookKick, StDropkick, StSingleLegDropkick, StHeavyPunch, StSupermanPunch, StDiscusPunch, StBackElbow, StFlyingBackElbow, StSpinningBackElbow, StDiscusElbow, StFlyingElbow, StEuropeanUppercut, StFlyingEuropeanUppercut, StHighKnee, StBicycleKnee, StFlyingKnee, StFlyingClothesline, StDiscusClothesline, StHeadbutt, StFlyingHeadbutt, StShoulderTackle, StFlyingShoulderTackle };    // thêm đòn mới ở CUỐI
    // Danh sách cũ (trước đợt 2) để chuyển hồ sơ cũ sang hai ô mới
    public static readonly MoveDef[] OldBigList = { Clothesline, BigBoot, FrontDropkick, CrossBody, Spear };
    public static bool IsBig(MoveDef m) => System.Array.IndexOf(AllBig, m) >= 0 || System.Array.IndexOf(AllRunning, m) >= 0;   // luôn có cờ đẩy ra (pushOut)
    public static readonly MoveDef[] AllCounter = { Spinebuster, SamoanDrop, HipToss, Powerbomb, BodySlam };
    public static readonly MoveDef[] AllGroundStrike = { ElbowDrop, Splash, KneeDrop, SwantonBomb, Moonsault,
        Drop("Forward Elbow Drop", "ForwardElbowDrop", 8f, 25f, 61f, prone: true), Drop("Double Knee Drop", "DoubleKneeDrop", 10f, 25f, 61f), Drop("Leg Drop", "LegDrop", 10f, 25f, 68f),
        Drop("Fist Drop", "FistDrop", 7f, 25f, 60f, prone: true), Drop("Headbutt Drop", "Headbutt", 8f, 26f, 70f, prone: true), Drop("Senton", "Senton", 10f, 24f, 66f, back: true),
        Drop("Jumping Double Stomp", "JumpingDoubleStomp", 11f, 26f, 63f), Drop("Standing Moonsault", "StandingMoonsault", 12f, 27f, 63f, back: true, prone: true),
        Drop("Standing Shooting Star", "StandingShootingStar", 14f, 29f, 65f, prone: true) };   // thêm đòn mới ở CUỐI
    // u57: chạy + A khi Đ đang NẰM phía trước (có đoạn chạy đà trong clip)
    public static readonly MoveDef[] AllRunDown = { Drop("Running Leg Drop", "RunningLegDrop", 12f, 35f, 78f, 16f, 14f), Drop("Rolling Senton", "RollingSenton", 13f, 53f, 95f, 36f, 9f) };
    // ----- u50 (23/12/2026): 24 đòn DIVING (Blender\\Diving, export_new27.py; diễn bằng WrestlerDive.cs). Khung = khung Blender - 1.
    // back = đứng quay lưng vào đài lúc nhảy; prone = tiếp đất ngực úp (nhảy hụt thì nằm sấp)
    static MoveDef Dive(string n, string file, float dmg, float impact, float end, bool back = false, bool prone = false)
    {
        var m = Aimed("Diving - " + n, "Dive" + file, dmg, impact, end);
        m.dive = true; m.diveBack = back; m.diveProne = prone; m.attackerFalls = false; m.downTime = 1.4f;
        return m;
    }
    public static readonly MoveDef DvElbowDrop = Dive("Elbow Drop", "ElbowDrop", 17f, 26f, 65f);
    public static readonly MoveDef DvFrogSplash = Dive("Frog Splash", "FrogSplash", 18f, 25f, 61f, prone: true);
    public static readonly MoveDef DvForwardElbowDrop = Dive("Forward Elbow Drop", "ForwardElbowDrop", 16f, 25f, 61f, prone: true);
    public static readonly MoveDef DvKneeDrop = Dive("Knee Drop", "KneeDrop", 16f, 25f, 61f);
    public static readonly MoveDef DvFistDrop = Dive("Fist Drop", "FistDrop", 13f, 25f, 60f, prone: true);
    public static readonly MoveDef DvForearm = Dive("Forearm", "Forearm", 13f, 25f, 60f, prone: true);
    public static readonly MoveDef DvHeadbutt = Dive("Headbutt", "Headbutt", 17f, 26f, 70f, prone: true);
    public static readonly MoveDef DvLegDrop = Dive("Leg Drop", "LegDrop", 17f, 25f, 68f);
    public static readonly MoveDef DvJumpingStomp = Dive("Jumping Stomp", "JumpingStomp", 15f, 24f, 59f);
    public static readonly MoveDef DvJumpingDoubleStomp = Dive("Jumping Double Stomp", "JumpingDoubleStomp", 18f, 26f, 63f);
    public static readonly MoveDef DvMoonsault = Dive("Moonsault", "Moonsault", 18f, 27f, 63f, back: true, prone: true);
    public static readonly MoveDef DvCorkscrewMoonsault = Dive("Corkscrew Moonsault", "CorkscrewMoonsault", 19f, 29f, 65f, back: true, prone: true);
    public static readonly MoveDef DvDoubleMoonsault = Dive("Double Rotation Moonsault", "DoubleMoonsault", 22f, 32f, 68f, back: true, prone: true);
    public static readonly MoveDef DvCorkscrewSplash = Dive("Corkscrew Splash", "CorkscrewSplash", 18f, 27f, 63f, prone: true);
    public static readonly MoveDef DvShootingStar = Dive("Shooting Star", "ShootingStar", 20f, 29f, 65f, prone: true);
    public static readonly MoveDef DvSplash450 = Dive("450 Splash", "Splash450", 20f, 30f, 66f, prone: true);
    public static readonly MoveDef DvCorkscrewShootingStar = Dive("Corkscrew Shooting Star", "CorkscrewShootingStar", 22f, 31f, 67f, prone: true);
    public static readonly MoveDef DvReverse450 = Dive("Reverse 450", "Reverse450", 20f, 30f, 66f, back: true, prone: true);
    public static readonly MoveDef DvPhoenixSplash = Dive("Phoenix Splash", "PhoenixSplash", 21f, 33f, 69f, back: true, prone: true);
    public static readonly MoveDef DvSwantonBomb = Dive("Swanton Bomb", "SwantonBomb", 18f, 27f, 69f);
    public static readonly MoveDef DvSenton630 = Dive("630 Senton", "Senton630", 22f, 32f, 74f);
    public static readonly MoveDef DvCorkscrewSenton = Dive("Corkscrew Senton", "CorkscrewSenton", 19f, 30f, 72f);
    public static readonly MoveDef DvCoffinDrop = Dive("Reverse Senton", "CoffinDrop", 17f, 24f, 66f, back: true);
    public static readonly MoveDef DvReverseDoubleSenton = Dive("Reverse Double Rotation Senton", "ReverseDoubleSenton", 21f, 31f, 73f, back: true);
    public static readonly MoveDef[] AllTopDown = { DvElbowDrop, DvFrogSplash, DvForwardElbowDrop, DvKneeDrop, DvFistDrop, DvForearm, DvHeadbutt, DvLegDrop, DvJumpingStomp, DvJumpingDoubleStomp, DvMoonsault, DvCorkscrewMoonsault, DvDoubleMoonsault, DvCorkscrewSplash, DvShootingStar, DvSplash450, DvCorkscrewShootingStar, DvReverse450, DvPhoenixSplash, DvSwantonBomb, DvSenton630, DvCorkscrewSenton, DvCoffinDrop, DvReverseDoubleSenton };   // thêm đòn mới ở CUỐI
    public static readonly MoveDef[] AllTopStand = { MissileDropkick,
        Top("Flying Clothesline", "FlyingClothesline", 13f, 25f, 25f, 68f), Top("Shoulder Tackle", "ShoulderTackle", 13f, 25f, 25f, 82f), Top("Spear", "Spear", 17f, 26f, 26f, 59f),
        Top("Flying Forearm", "FlyingForearm", 13f, 25f, 25f, 68f), Top("European Uppercut", "EuropeanUppercut", 13f, 25f, 25f, 70f), Top("Knee", "Knee", 17f, 25f, 25f, 69f),
        Top("Spinning Heel Kick", "SpinningHeelKick", 17f, 25f, 25f, 66f), Top("Flying Headbutt", "FlyingHeadbutt", 13f, 25f, 25f, 68f), Top("Moonsault (Standing)", "Moonsault", 18f, 27f, 27f, 86f, back: true),
        Top("Hurricanrana", "Hurricanrana", 13f, 25f, 42f, 66f), Top("Tornado DDT", "TornadoDdt", 18f, 26f, 40f, 81f, endProne: true), Top("Blockbuster", "Blockbuster", 17f, 25f, 31f, 62f),
        TopBulldog, TopCutter, Top("Double Knee Facebreaker", "DoubleKneeFacebreaker", 17f, 25f, 34f, 74f, endProne: true),
        Top("Seated Senton", "SeatedSenton", 10f, 25f, 35f, 68f), Top("Sunset Flip", "SunsetFlip", 5f, 25f, 48f, 75f, pin: 52f), Top("Code Red", "CodeRed", 17f, 25f, 36f, 67f, pin: 47f),
        Top("Canadian Destroyer", "CanadianDestroyer", 20f, 25f, 37f, 70f) };   // thêm đòn mới ở CUỐI
    // u58: ô "Diving / Standing" chia 2: ĐÁNH (nút A) lấy trong AllTopStand, VẬT (nút S) lấy ở danh sách này. AllTopStand vẫn giữ đủ 20 đòn để số thứ tự cũ không lệch (Hidden)
    public static readonly MoveDef[] AllTopGrab = System.Array.FindAll(AllTopStand, m => System.Array.IndexOf(new[] { "Hurricanrana", "Tornado DDT", "Blockbuster", "Bulldog", "Cutter", "Double Knee Facebreaker", "Seated Senton", "Sunset Flip", "Code Red", "Canadian Destroyer" }, m.name.Replace("Diving - ", "")) >= 0);   // thêm đòn mới ở CUỐI
    // u57: đòn strike SPECIAL (mỗi đô vật 1 đòn, tốn 1 lượt Finisher, sát thương x2): chọn từ mọi đòn strike dưới đất + trên cột. Hồ sơ lưu theo TÊN
    public static readonly MoveDef[] AllSpecial = BuildSpecial();
    static MoveDef[] BuildSpecial()
    {
        var l = new System.Collections.Generic.List<MoveDef>();
        foreach (var arr in new[] { AllBig, AllRunning, AllGroundStrike, AllRunDown, AllTopStand, AllTopGrab, AllTopDown })
            for (int i = 0; i < arr.Length; i++) if (!Hidden(arr, i) && !l.Contains(arr[i])) l.Add(arr[i]);
        return l.ToArray();
    }
    public static int SpecialIndex(string n) { for (int i = 0; i < AllSpecial.Length; i++) if (AllSpecial[i].name == n) return i; return -1; }
    // ----- u53 (batch 51): 4 đòn CHẠY LAO RA NGOÀI ĐÀI (chạy + Z + A, diễn bằng WrestlerOutDive.cs). Khung = khung Blender - 1.
    // take = khung bật nhảy, rope = khung hông qua dây, land = khung nằm hẳn xuống sàn (dùng khi hụt)
    static MoveDef OutDive(string n, string file, float dmg, float take, float rope, float impact, float land, float end, bool prone)
    {
        var m = Baked(Instant(n, dmg, false, 0.6f, TossKeys), file, 0f, impact, end, 0f);
        m.takeoff = take; m.ropeFrame = rope; m.landFrame = land; m.diveProne = prone; m.downTime = 1.8f; m.shake = 0.45f;
        return m;
    }
    public static readonly MoveDef OdSuicideDive = OutDive("Suicide Dive", "OutSuicideDive", 14f, 17f, 23f, 28f, 40f, 79f, true);
    public static readonly MoveDef OdPlancha = OutDive("Plancha", "OutPlancha", 13f, 18f, 22f, 31f, 43f, 89f, true);
    public static readonly MoveDef OdTopeConHilo = OutDive("Tope con Hilo", "OutTopeConHilo", 16f, 17f, 23f, 32f, 44f, 89f, false);
    public static readonly MoveDef OdHandspringMoonsault = OutDive("Handspring Moonsault", "OutHandspringMoonsault", 19f, 41f, 45f, 54f, 66f, 113f, true);
    public static readonly MoveDef[] AllOutDive = { OdSuicideDive, OdPlancha, OdTopeConHilo, OdHandspringMoonsault };   // thêm đòn mới ở CUỐI
    public static readonly string[] GroundSides = { "Đầu · Ngửa", "Đầu · Úp", "Chân · Ngửa", "Chân · Úp" };
    public static readonly string[] GroundSlots = { "Nút A", "Nút Z", "Nút X" };

    public static int[] DefaultRear() => new[] { 0, 1, 0,  0, 0, 1,  1, 1, 0,  0, 1, 0,  1, 0, 1 };
    // 4 hàng: Đầu·Ngửa, Đầu·Úp, Chân·Ngửa, Chân·Úp  x  3 nút A/Z/X
    public static int[] DefaultGround() => new[] { 0, 5, 6,  4, 2, 8,  3, 11, 10,  1, 12, 13 };   // u56: mỗi thế 3 đòn khác nhau

    // Bước sang đòn kế tiếp theo thứ tự A-Z (chỉ thay đổi cách duyệt, chỉ số lưu trong hồ sơ không đổi)
    // u40: đòn bị bỏ khỏi một ô chọn (vẫn giữ trong mảng để số thứ tự đã lưu không lệch)
    public static bool Hidden(MoveDef[] list, int i) => (list == AllRunning && list[i] == CrossBody)
        || (list == AllTopStand && AllTopGrab != null && System.Array.IndexOf(AllTopGrab, list[i]) >= 0)   // u58
        || (list == AllGroundStrike && (list[i] == SwantonBomb || list[i] == Moonsault));   // u52: bỏ bản cũ (đã có bản Diving)
    // Cross Body bỏ khỏi chạy + A (đã có Running - Cross Body ở chạy + S)
    public static int RandomVisible(MoveDef[] list)
    {
        int i;
        do i = UnityEngine.Random.Range(0, list.Length); while (Hidden(list, i));
        return i;
    }

    public static int StepSorted(MoveDef[] list, int cur, int d)
    {
        var ordL = new System.Collections.Generic.List<int>();
        for (int i = 0; i < list.Length; i++) if (!(list == All && list[i].rearOnly) && !Hidden(list, i)) ordL.Add(i);   // đòn chỉ-sau-lưng không hiện ở danh sách trước mặt
        var ord = ordL.ToArray();
        System.Array.Sort(ord, (a, b) => string.Compare(list[a].name, list[b].name, System.StringComparison.CurrentCultureIgnoreCase));
        int k = System.Array.IndexOf(ord, cur);
        k = k < 0 ? 0 : WrestlerProfile.Wrap(k + d, ord.Length);
        return ord[k];
    }

    public static MoveDef Pick(MoveDef[] list, int[] idx, int slot)
    {
        if (idx == null || slot < 0 || slot >= idx.Length) return list[0];
        int i = idx[slot];
        return i >= 0 && i < list.Length ? list[i] : list[0];
    }

    public static PoseKey Sample(PoseKey[] keys, float k)
    {
        if (k <= keys[0].t) return keys[0];
        int i = 0;
        while (i < keys.Length - 2 && k > keys[i + 1].t) i++;
        var a = keys[i]; var b = keys[i + 1];
        float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.t, b.t, k));
        return new PoseKey(k, Mathf.Lerp(a.f, b.f, s), Mathf.Lerp(a.h, b.h, s), Mathf.Lerp(a.pitch, b.pitch, s), Mathf.Lerp(a.lean, b.lean, s));
    }
}

public partial class Wrestler
{
    [System.NonSerialized] public MoveDef[,] frontMoves = MoveDef.DefaultFront;
    MoveDef holdMove;
    PoseKey holdPose;
    float holdTime;
    bool executeQueued;

    // Hướng mũi tên hiện tại theo màn hình: 0 = không bấm, 1 ↑, 2 ↓, 3 ←, 4 →
    int DirIndex()
    {
        if (moveInput.sqrMagnitude < 0.25f) return 0;
        if (Mathf.Abs(moveInput.y) >= Mathf.Abs(moveInput.x)) return moveInput.y > 0 ? 1 : 2;
        return moveInput.x < 0 ? 3 : 4;
    }

    // ---------- Nút bấm mới ----------
    public void PressG()
    {
        if (MatchOver) return;
        if (CounterPress()) return;
        if (State == WState.Down && koHold) { KoMash(); return; }
        if (State == WState.Down && onApron) { edgeRec += 9f; hitPop = 0.2f; return; }
        if (submitting) { subRelease = true; return; }
        if (cageHang) { hangAct = 2; return; }   // u58: bám vách: S = Russian leg sweep
        if (State == WState.OnTop && TrySpecial(1)) return;   // u58: đang ở chế độ Finisher mà Special là đòn Diving VẬT
        if (cornerHolding) { cornerBtn = 3; return; }
        divePressS = true;   // u58: từ trên cao, S = đòn Diving vật
        if (TryTopAttack()) return;
        if (heldProp != null && IsFree) { HintProp(HoldingChair ? "Đang cầm " + heldProp.DisplayName + " · A: vung · X+Z: thả" : "Đang khiêng " + heldProp.DisplayName + " · X+Z: đặt xuống"); return; }   // u36
        switch (State)
        {
            case WState.Setup: executeQueued = true; break;
            case WState.Held: case WState.Grappled: case WState.Pinned: case WState.GroundHeld: StruggleAny(); break;
            case WState.GroundGrab: GroundGrabS(); break;
            case WState.Grappling:
                if (DirIndex() != 0) SwitchSide();
                else if (!TryFinisher() && isPlayer && FinisherReady && !FinMode) Say("Bấm D để bật Finisher");   // u58: S (không giữ mũi tên) lúc đang bật = đòn tủ
                break;
            default:
                if (IsFree && !TryTopStunMove() && !TryCatchCounter() && !TryBreakByGrab() && !TryDiveGrab() && !TryPullFromTable() && !TryRunGrab() && !TryGroundGrab() && !TryCornerSeat()) TryGrapple();   // u36: kéo chân người đứng trên bàn
                break;
        }
    }

    public void PressS()
    {
        if (!MatchOver && CounterPress()) return;
        if (cageHang) { if (!MatchOver) hangAct = 1; return; }   // u58: bám vách: A = đấm
        divePressS = false;
        if (!MatchOver && FinMode && TrySpecial(0)) return;   // u58: đang bật Finisher: A = Special (đòn chạy / đòn nằm / đòn Diving đánh)
        if (!MatchOver && heldProp != null && IsFree) { if (!TryChairSwing()) HintProp("Đang khiêng " + heldProp.DisplayName + " · X+Z: đặt xuống"); return; }   // u36: A khi cầm ghế = vung
        if (!MatchOver && TryTopAttack()) return;
        if (!MatchOver && IsFree && TryRoofDive(null)) return;   // u57: nhảy từ nóc Hell in a Cell
        if (!MatchOver && IsFree && TryApronDive()) return;
        if (!MatchOver && running && IsFree && TryRunDown(null)) return;   // u57: chạy + A, Đ đang nằm
        if (!MatchOver && IsFree && TryGroundStrike()) return;
        if (!MatchOver && IsFree && TrySpringboard()) return;                                   // u34: trên apron quay mặt vào đài
        if (!MatchOver && IsFree && opponent != null && opponent.inCorner && TryCornerAttack(running)) return;   // u34: đòn góc đài
        if (!MatchOver && running && IsFree && TryBigAttack(true)) return;
        ButtonMove(0);
    }
    // Z: chuyển vị trí (dây / apron / sàn ngoài / cột) khi tự do; trong thế vật / cầm sàn là nút đòn thứ 2
    public void PressP()
    {
        if (!MatchOver && CounterPress()) return;
        if (cageHang) { hangZ = true; return; }   // u58
        if (!MatchOver && (IsFree || State == WState.OnTop) && TryTransition()) return;
        ButtonMove(1);
    }

    public void PressT()
    {
        if (MatchOver) return;
        if (CounterPress()) return;
        if (State == WState.Idle || State == WState.Moving)
        {
            if (heldProp != null) { HintProp(HoldingChair ? "Đang cầm " + heldProp.DisplayName + " · A: vung · X+Z: thả" : "Đang khiêng " + heldProp.DisplayName + " · X+Z: đặt xuống"); return; }   // u36
            if (opponent != null && opponent.IsDown && opponent.onTable == null && FlatDistance() < 1.8f) { StartPin(); return; }
            if (MatchManager.Instance != null && MatchManager.Instance.IsTag && MatchManager.Instance.TryTag(this)) return;   // Tag: gần góc đài đồng đội
            StartCoroutine(TauntRoutine());
            return;
        }
        ButtonMove(2);
    }

    void ButtonMove(int button)
    {
        if (MatchOver) return;
        switch (State)
        {
            case WState.Setup: executeQueued = true; break;
            case WState.Held: case WState.Grappled: case WState.Pinned: case WState.GroundHeld: StruggleAny(); break;
            case WState.GroundGrab: GroundSubmission(button); break;
            case WState.Attacking: if (cornerHolding) cornerBtn = button; break;
            case WState.Down:
                if ((button == 0 || button == 1) && GetUpNow()) break;   // đợt 2 - F: A / Z = đứng dậy khi đã sẵn sàng
                if (onApron) { edgeRec += 9f; hitPop = 0.2f; }
                else if (koHold) KoMash();
                break;
            case WState.Stunned: if (inCorner) { cornerRec += Tune.CornerMashAdd; hitPop = 0.2f; } break;
            case WState.Grappling:
                if (basicSwitching) break;   // đang vòng ra sau / ra trước
                var m = grappleRear ? RearMove(DirIndex(), button) : frontMoves[DirIndex(), button];
                if (m != null) StartCoroutine(RunMove(m));
                break;
            default:
                if (button == 0 && IsFree) StartCoroutine(Strike(false));
                break;
        }
    }

    // Bấm đúp mũi tên khi đang vật = Irish Whip theo hướng đó
    public void DoubleTap(Vector2 dir)
    {
        if (State == WState.GroundGrab) { if (!GroundBusy) StartCoroutine(GroundLiftRoutine()); return; }
        if (State == WState.Setup)
        {
            setupWalk = !setupWalk;
            if (isPlayer) Say(setupWalk ? "Đi lại được" : "Khoá đi lại (chỉ xoay)");
            return;
        }
        if (State != WState.Grappling || opponent == null) return;
        Vector3 d = new Vector3(dir.x, 0f, dir.y);
        if (d.sqrMagnitude < 0.01f) return;
        d.Normalize();
        if (TryHeadSmash(d)) return;      // u58: sát vách Hell in a Cell / tường ban công
        if (TryPlaceOnTable(d)) return;   // u36: đặt Đ nằm lên bàn
        if (TryPullIntoRing(d)) return;
        if (TryThrowIntoRing(d)) return;   // u52: từ sàn ngoài ném Đ vào đài
        if (TryCornerWhip(d)) return;
        if (TryThrowToApron(d)) return;
        transform.rotation = Quaternion.LookRotation(d);
        StartCoroutine(GrappleMoveRoutine(GrappleMove.Throw));
    }

    void SwitchSide()
    {
        if (TryBasicSwitch()) return;   // có hoạt ảnh BsGrabSwitch: Đ xoay tại chỗ, đổi thế khi chạy xong
        // Không có hoạt ảnh: vòng ra sau lưng / ra trước bằng cách đổi chỗ
        var v = opponent;
        Vector3 c = (transform.position + v.transform.position) * 0.5f;
        transform.position = 2f * c - transform.position;
        transform.rotation = Quaternion.LookRotation(v.transform.position - transform.position);
        grappleRear = !grappleRear;
        stateTimer = 3f;
        Say(grappleRear ? "Vòng ra sau lưng" : "Vòng ra trước mặt");
    }

    void StruggleAny()
    {
        if (State == WState.Pinned) { Mash(); return; }
        if (State == WState.Grappled) { Struggle(); return; }
        if (LockLinking) return;   // u57: đang chuyển khoá: không tính bấm thoát
        if (State == WState.GroundHeld) { escapeMeter += 8f + 10f * HPPercent + Stam10 * 0.6f; hitPop = 0.3f; return; }
        if (State != WState.Held || opponent == null) return;
        if (EscapeLocked) { hitPop = 0.15f; return; }   // Tune.GrabEscapeLock
        float pts = (6f + 10f * HPPercent + Stam10 * 0.5f + opponent.holdTime * 4f) * Tune.GrabEscapeMult;
        escapeMeter += pts;
        hitPop = 0.4f;
        if (escapeMeter >= 100f) opponent.HoldEscaped();
    }

    IEnumerator TauntRoutine()
    {
        State = WState.Attacking;
        attackKind = 6;
        animSerial++;
        Say(displayName + " khiêu khích!");
        Crowd.Excite();
        yield return new WaitForSeconds(1.6f);
        attackKind = 0;
        if (State == WState.Attacking) State = WState.Idle;
    }

    // ---------- Chạy một đòn ----------
    void PlacePose(Wrestler v, Vector3 basePos, Vector3 fwd, PoseKey p)
    {
        v.transform.position = basePos + fwd * p.f + Vector3.up * (p.h - 1f);
        v.transform.rotation = Quaternion.LookRotation(-fwd);
        v.throwTilt = p.pitch;
        leanTilt = p.lean;
    }

    IEnumerator RunMove(MoveDef m)
    {
        bool counterable = State == WState.Grappling;   // trước mặt + sau lưng (đòn không có danh sách counter thì không hiện thanh)
        var bm = m.baked != null ? BakedMove.Load(m.baked) : null;
        if (bm != null && baked != null && opponent != null && opponent.baked != null)
        {
            yield return RunBakedMove(m, bm, false, counterable);
            yield break;
        }
        var v = opponent;
        State = WState.Attacking;
        attackKind = 4;
        animSerial++;
        v.StopAllCoroutines();
        v.State = WState.Held; v.opponent = this;
        v.scripted = true;
        v.escapeMeter = 0f;
        Sfx.Whoosh();

        // 1) Nhấc lên (hoặc cả đòn với đòn tức thì)
        float lt = m.liftTime * Mathf.Lerp(1f, TimeMult, 0.5f);
        for (float t = 0f; t < lt; t += Time.deltaTime)
        {
            PlacePose(v, transform.position, transform.forward, MoveDef.Sample(m.lift, t / lt));
            yield return null;
        }

        float bonus = 1f;
        if (m.kind == MoveKind.Full)
        {
            // 2) Giữ thế: mũi tên xoay hướng, chờ Execute hoặc đối thủ thoát
            holdMove = m;
            holdPose = m.exec[0];
            holdTime = 0f;
            executeQueued = false;
            State = WState.Setup;
            if (isPlayer) Say(m.name);
            while (!executeQueued)
            {
                if (State != WState.Setup || v.State != WState.Held) { holdMove = null; yield break; }
                holdTime += Time.deltaTime;
                Vector3 dir = new Vector3(moveInput.x, 0f, moveInput.y);
                if (dir.sqrMagnitude > 0.1f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 160f * Time.deltaTime);
                float sway = Mathf.Sin(holdTime * 3f) * 3f;
                var p = holdPose; p.pitch += sway;
                PlacePose(v, transform.position, transform.forward, p);
                yield return null;
            }
            bonus = 1f + Tune.StallBonusPerSec * Mathf.Min(holdTime, Tune.StallBonusMaxSec);
            holdMove = null;
            State = WState.Attacking;
            if (holdTime > 1.5f) Crowd.Excite();

            // 3) Execute
            float et = m.execTime * Mathf.Lerp(1f, TimeMult, 0.5f);
            Vector3 basePos = transform.position, fwd = transform.forward;
            for (float t = 0f; t < et; t += Time.deltaTime)
            {
                PlacePose(v, basePos, fwd, MoveDef.Sample(m.exec, t / et));
                yield return null;
            }
        }

        // 4) Chạm sàn
        var last = m.kind == MoveKind.Full ? m.exec[m.exec.Length - 1] : m.lift[m.lift.Length - 1];
        Vector3 end = transform.position + transform.forward * last.f;
        end.x = Mathf.Clamp(end.x, -RingHalf, RingHalf);
        end.z = Mathf.Clamp(end.z, -RingHalf, RingHalf);
        end.y = FloorY;
        v.transform.position = end;
        v.transform.rotation = Quaternion.LookRotation(-transform.forward);
        v.scripted = false;
        v.throwTilt = 0f;
        v.lie = 1f;
        v.landedFromThrow = true;
        v.AnchorHips(end);
        v.Damage(m.damage * bonus * DamageMult * (finishing ? FinDamageMult : 1f));
        if (finishing) FinLand(v);
        v.hitPop = 1f;
        v.GoDown(m.downTime);
        Sfx.Slam();
        CameraRig.Shake(m.shake);
        Crowd.Excite();
        Say(m.name.ToUpper() + "!");

        float lean = leanTilt;
        leanTilt = 0f;
        attackKind = 0;
        if (m.attackerFalls)
        {
            AnchorHips(transform.position + transform.forward * (lean < 0f ? -0.95f : 0.95f));
            lie = 1f;
            landedFromThrow = true;
            State = WState.Down;
            stateTimer = 0.45f;
        }
        else
        {
            yield return new WaitForSeconds(0.25f);
            if (State == WState.Attacking) State = WState.Idle;
        }
    }

    // ---------- Đòn làm sẵn trong Blender ----------
    void PlaceBakedVictim(Wrestler v)
    {
        // Người chịu đòn đứng cùng gốc toạ độ, quay mặt ngược lại (đúng như trong Blender)
        if (v.roofFalling) return;   // u58
        v.transform.position = transform.position;
        v.transform.rotation = transform.rotation * Quaternion.Euler(0f, 180f, 0f);
    }

    void SetBakedFrame(Wrestler v, float f)
    {
        baked.frame = f;
        if (!v.roofFalling) v.baked.frame = f;   // u58
    }

    IEnumerator RunBakedMove(MoveDef m, BakedMove bm, bool forceInstant = false, bool counterable = false, float speedMult = 1f, float startFrame = 0f)
    {
        if (m.standLock) { yield return StandLockRoutine(m, bm); yield break; }   // u56 (WrestlerLock.cs)
        var v = opponent;
        State = WState.Attacking;
        attackKind = 4;
        animSerial++;
        v.StopAllCoroutines();
        v.State = WState.Held; v.opponent = this;
        v.scripted = true;
        v.escapeMeter = 0f;
        v.throwTilt = 0f;
        leanTilt = 0f;
        Sfx.Whoosh();

        Vector3 d = v.transform.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.001f && !keepFacing) transform.rotation = Quaternion.LookRotation(d);
        keepFacing = false;
        baked.Play(bm, 0, transform, 0.2f);
        v.baked.Play(bm, 1, transform, 0.2f);
        PlaceBakedVictim(v);

        float fps = bm.fps;
        float speed = speedMult / Mathf.Lerp(1f, TimeMult, 0.5f);
        // COUNTER: Đ phản được lúc vào thế + giữ thế; đòn ra ngay thì có khoảng ngắn đầu đòn (PREPARE)
        bool instant = m.kind == MoveKind.Instant || forceInstant;
        float cwCloseFrame = instant ? startFrame + (m.bakedImpact - startFrame) * 0.45f : -1f;   // u37: running grapple bắt đầu giữa clip
        if (counterable) v.OpenCounter(this, CK_GRAPPLE, m, instant ? Mathf.Max(0.15f, (cwCloseFrame - startFrame) / (fps * speed)) : 0f);

        // 1) Vào thế khoá cổ
        for (float f = startFrame; f < m.bakedHold; f += Time.deltaTime * fps * speed)
        {
            SetBakedFrame(v, f);
            yield return null;
        }

        // 2) Giữ thế (Setup): mũi tên xoay cả hai, chờ Execute hoặc đối thủ thoát (đòn tức thì thì bỏ qua)
        holdMove = m;
        holdTime = 0f;
        executeQueued = m.kind == MoveKind.Instant || forceInstant;
        if (!executeQueued) State = WState.Setup;
        if (isPlayer && !executeQueued) Say(m.name + "  (mũi tên: xoay · đúp mũi tên: đi lại · A/S/Z/X: ra đòn)");
        setupWalk = false;
        float walkPhase = 0f;
        float frame = Mathf.Max(m.bakedHold, startFrame);
        while (!executeQueued)
        {
            if (State != WState.Setup || v.State != WState.Held)
            {
                holdMove = null;
                baked.Stop(0.2f);
                v.baked.Stop(0.2f);
                yield break;
            }
            holdTime += Time.deltaTime;
            // mặc định chỉ xoay hướng; bấm đúp mũi tên để bật / tắt đi lại cùng đối thủ
            Vector3 dir = new Vector3(moveInput.x, 0f, moveInput.y);
            float mag = Mathf.Clamp01(dir.magnitude);
            if (mag > 0.3f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), (setupWalk ? 200f : 160f) * Time.deltaTime);
                if (setupWalk)
                {
                    transform.position += dir.normalized * mag * moveSpeed * 0.42f * Time.deltaTime;
                    walkPhase += Time.deltaTime * 9f * mag;
                    baked.walk = Mathf.MoveTowards(baked.walk, 1f, Time.deltaTime * 5f);
                }
            }
            if (!(mag > 0.3f && setupWalk)) baked.walk = Mathf.MoveTowards(baked.walk, 0f, Time.deltaTime * 5f);
            v.baked.dangleMode = m.dangleArms ? 1 : 0;
            v.baked.dangle = Mathf.MoveTowards(v.baked.dangle, m.noDangle ? 0f : 1f, Time.deltaTime * 2f);
            baked.walkPhase = walkPhase;
            PlaceBakedVictim(v);
            // lắc nhẹ qua lại trong thế khoá cổ
            frame = m.bakedHold - (0.5f - 0.5f * Mathf.Cos(holdTime * 2.4f)) * m.bakedSway;
            SetBakedFrame(v, frame);
            yield return null;
        }
        baked.walk = 0f;
        v.baked.dangle = 0f;
        setupWalk = false;
        if (!instant) v.CloseCounter(this);
        float bonus = 1f + Tune.StallBonusPerSec * Mathf.Min(holdTime, Tune.StallBonusMaxSec);
        holdMove = null;
        State = WState.Attacking;
        if (holdTime > 1.5f) Crowd.Excite();
        int outZone = m.throwOut ? PrepareThrowOut(m, v) : -1;
        PlanTravel(m, bm, frame, v);   // u53
        bool thud = m.thud < 0f;
        if (outZone >= 0) bonus *= 1.4f;

        // 3) Execute
        bool hit = false;
        // u34: đòn pin tức thì - dừng ở khung ghim rồi đếm đè luôn (luật không có Pin: chạy hết đòn, đối thủ chỉ nằm)
        bool pinNow = m.pinFrame > 0f && MatchRules.Pin && !MatchOver;
        float stopFrame = pinNow ? m.pinFrame : m.bakedEnd;
        while (frame < stopFrame)
        {
            frame += Time.deltaTime * fps * speed;
            ApplyTravel(frame, v);
            SetBakedFrame(v, frame);
            if (!thud && frame >= m.thud) { thud = true; Sfx.Slam(); CameraRig.Shake(m.shake * 0.5f); }
            if (frame >= cwCloseFrame) v.CloseCounter(this);
            if (!hit && frame >= m.bakedImpact)
            {
                hit = true;
                v.Damage(m.damage * bonus * DamageMult * (finishing ? FinDamageMult : 1f));
                if (finishing) FinLand(v);
                v.hitPop = 1f;
                if (m.strikeHit) Sfx.Hit(); else Sfx.Slam();
                CameraRig.Shake(m.shake);
                Crowd.Excite();
                Say(m.name.ToUpper() + "!");
                // u49: bàn vỡ ĐÚNG lúc đòn chạm (trước đây tính lúc hết đòn)
                int hz = v.forcedZone >= 0 ? v.forcedZone : (onFloor ? 2 : onApron ? 1 : 0);
                TableImpact(m, v, hz, v.baked.BakedPelvisWorld(), baked.BakedPelvisWorld());
                tableDoneAtHit = true;
            }
            yield return null;
        }

        if (pinNow) { tableDoneAtHit = false; yield return InstantPinHold(m, v); yield break; }
        FinishBaked(m, v);
    }

    // Kết thúc đòn làm sẵn: trả về nằm sàn, giữ nguyên chỗ nằm
    void FinishBaked(MoveDef m, Wrestler v)
    {
        if (v.roofFalling) { tableDoneAtHit = false; scripted = false; FinishBakedSolo(m); return; }   // u58: Đ đã rơi xuyên mái
        v.prone = m.endProne;   // u56: đòn khoá có thể kết thúc lúc Đ nằm úp
        baked.walk = 0f;
        Vector3 vp = v.baked.BakedPelvisWorld();
        Vector3 ap = baked.BakedPelvisWorld();
        // khu vực đối thủ tiếp đất: bị ném ra ngoài / vào trong, hoặc ở cùng khu với người ra đòn
        int vz = v.forcedZone >= 0 ? v.forcedZone : (onFloor ? 2 : onApron ? 1 : 0);
        v.forcedZone = -1;
        v.baked.correction = Vector3.zero;
        v.onApron = vz == 1; v.onFloor = vz == 2;
        v.onRoof = onRoof && vz == 2;   // u56: mái Hell in a Cell
        if (m.submission || m.faceEnd)
        {
            // P nằm / quỳ đúng hướng trong clip
            Vector3 ph = FallsAfter(m) ? -baked.HeadDirFlat() : baked.FacingFlat();
            if (ph.sqrMagnitude > 0.1f) transform.rotation = Quaternion.LookRotation(ph);
        }
        if (!tableDoneAtHit) TableImpact(m, v, vz, vp, ap);   // u36: Đ nằm trên bàn / bị quật trúng bàn (u49: thường đã tính lúc chạm)
        else if (v.onTable != null && v.onTable.broken) v.onTable = null;
        tableDoneAtHit = false;
        // u33: đòn vật tiếp đất trên apron làm tụt Thăng bằng; hết thì lăn xuống sàn (Big / Running strike tự tính riêng)
        if (vz == 1 && !MoveDef.IsBig(m) && m != MoveDef.ThrowToApron)
        {
            // u34: đối thủ còn dưới 50% máu thì Thăng bằng về 0 luôn
            v.balance = v.HPPercent < Tune.ApronLowHpPct ? 0f : Mathf.Max(0f, v.balance - m.damage * DamageMult * Tune.ApronMoveBalanceMult);
            Debug.Log("[Apron] " + m.name + " -> " + v.displayName + " máu " + Mathf.RoundToInt(v.HPPercent * 100f) + "%, Thăng bằng còn " + Mathf.RoundToInt(v.balance));
            v.lastBalanceHitT = Time.time;
            if (v.balance <= 0.01f) { v.pendingPushOut = true; Say(v.displayName + " mất thăng bằng, lăn khỏi apron!"); }
        }
        else if (vz == 1 && v.balance <= 0.01f) v.pendingPushOut = true;
        Vector3 vr = PlaceInZone(vp, vz);
        if (v.onTable != null) vr.y = v.FloorY;   // u36: nằm lại trên bàn
        v.transform.position = vr;
        // quay người nằm sao cho đầu ở phía sau lưng (khớp với tư thế nằm ngửa của hoạt ảnh ngã)
        Vector3 hd = v.baked.HeadDirFlat();
        if (hd.sqrMagnitude > 0.01f) v.transform.rotation = Quaternion.LookRotation(-hd);
        v.scripted = false;
        v.throwTilt = 0f;
        v.lie = 1f;
        v.landedFromThrow = true;
        v.AnchorHips(vr);
        v.GoDown(m.downTime * (finishing ? 1.6f : 1f));
        v.baked.Stop(m.outFade);

        attackKind = 0;
        if (FallsAfter(m))
        {
            AnchorHips(PlaceInZone(ap, onFloor ? 2 : onApron ? 1 : 0));
            prone = m.selfProne;   // u57
            lie = 1f;
            landedFromThrow = true;
            State = WState.Down;
            stateTimer = 0.45f;
        }
        else if (State == WState.Attacking)
        {
            // đứng lại đúng chỗ hoạt ảnh kết thúc (big attack chạy xa khỏi điểm xuất phát)
            transform.position = PlaceInZone(ap, onFloor ? 2 : onApron ? 1 : 0);
            State = WState.Idle;
        }
        baked.Stop(0.3f);
    }

    // u53: clip kết thúc lúc P đã ĐỨNG THẲNG thì không cho ngã xuống lần nữa (dù cờ attackerFalls = true)
    bool FallsAfter(MoveDef m) => m.attackerFalls && !(baked != null && baked.Upright);

    // Đối thủ giãy thoát khỏi thế giữ
    void HoldEscaped()
    {
        if (State != WState.Setup) return;
        StopAllCoroutines();
        if (baked != null) baked.Stop(0.2f);
        if (opponent != null && opponent.baked != null) opponent.baked.Stop(0.2f);
        holdMove = null;
        leanTilt = 0f;
        attackKind = 0;
        var v = opponent;
        Vector3 p = transform.position + transform.forward * 0.9f;
        p.y = FloorY;
        v.transform.position = p;
        v.transform.rotation = Quaternion.LookRotation(-transform.forward);
        v.scripted = false;
        v.throwTilt = 0f;
        v.State = WState.Idle;
        v.knockVel = transform.forward * 1.5f;
        State = WState.Stunned;
        stateTimer = 0.7f;
        knockVel = -transform.forward * 2f;
        Say(v.displayName + " thoát khỏi thế giữ!");
        Sfx.Hit();
    }

    public void DebugMove(MoveDef m)
    {
        if (State == WState.Grappling && opponent != null) StartCoroutine(RunMove(m));
    }

    // AI: đang giữ thế thì chờ một lúc rồi ra đòn
    public bool InSetup => State == WState.Setup;
    public float HoldTime => holdTime;
}
