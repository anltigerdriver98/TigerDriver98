using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Quản lý trận đấu: màn tạo đô vật, đếm đè người, thắng/thua, giao diện.
public partial class MatchManager : MonoBehaviour
{
    public static MatchManager Instance { get; private set; }
    // Bật / tắt AI đối thủ (lưu lại giữa các lần chơi)
    public static bool CpuAI
    {
        get => PlayerPrefs.GetInt("cpu_ai", 1) == 1;
        set { PlayerPrefs.SetInt("cpu_ai", value ? 1 : 0); PlayerPrefs.Save(); if (Instance != null) Instance.ApplyAI(); }
    }
    void ApplyAI()
    {
        if (cpu == null) return;
        foreach (var f in Fighters)
        {
            if (f == null || f.isPlayer) continue;
            var ai = f.GetComponent<WrestlerAI>();
            if (ai != null) ai.enabled = CpuAI;
        }
    }
    public bool Over { get; private set; }
    public bool InCreator { get; private set; }
    public bool Paused { get; private set; }
    public bool Intermission { get; private set; }   // nghỉ giữa hai fall
    public bool Frozen => Over || InCreator || Paused || Intermission;

    public Wrestler player, cpu;
    public const int MaxFighters = 10;                        // tối đa 10 người một trận
    const int ExtraN = MaxFighters - 2;
    readonly Wrestler[] extra = new Wrestler[ExtraN];        // người thứ 3..10 (trận nhiều người)
    public readonly List<Wrestler> Fighters = new List<Wrestler>();   // những ai đang tham gia trận này
    readonly bool[] outOfMatch = new bool[MaxFighters];                // bị loại khỏi cả trận (Count out: Eliminate)
    public bool Multi => Fighters.Count > 2;
    bool tagMode;                                             // Tag team 2 đấu 2: chỉ 2 người trong đài, 2 người chờ ngoài apron
    public bool IsTag => tagMode;
    bool tornadoMode;                                         // Tornado: 2 đấu 2 cùng ở trong đài
    public bool IsTornado => tornadoMode;
    int numTeams;                                             // Tornado / Tag: số đội có người (2-4); 0 = không chia đội
    bool TeamMode => tagMode || tornadoMode;
    bool PlayerSide(Wrestler w) { return w != null && (w.isPlayer || (TeamMode && player != null && w.team >= 0 && w.team == player.team)); }
    readonly WrestlerProfile[] tagProfiles = new WrestlerProfile[MaxFighters];   // hồ sơ gốc của từng vật thể (Fighters[i]) đầu mỗi fall
    readonly float[] lastTagT = { -99f, -99f, -99f, -99f };           // theo đội

    GameObject hudRoot;
    RectTransform playerFill, cpuFill, playerRec, cpuRec;
    Image playerFillImg, cpuFillImg, playerRecImg, cpuRecImg;
    Text playerName, cpuName, bigText, popupText, hintText;
    GameObject helpPanel;
    GameObject endButtons;
    float bigTimer, popupTimer;
    readonly Dictionary<Wrestler, Coroutine> pinRoutines = new Dictionary<Wrestler, Coroutine>();   // mỗi cặp đang đè có một bộ đếm riêng
    GameObject touchRoot;
    CameraRig rig;
    CreatorScreen creator;

    // Fall / điểm / đồng hồ
    readonly int[] falls = new int[MaxFighters];   // số fall của từng người (theo thứ tự trong Fighters)
    int fallNo = 1;
    float matchTime;
    Text clockText, scoreText;
    GameObject pausePanel;
    Coroutine nextFallRoutine;
    readonly RectTransform[] finFill = new RectTransform[2];
    readonly Image[] finImg = new Image[2];
    readonly RectTransform[] balFill = new RectTransform[2];
    readonly Image[] balImg = new Image[2];
    readonly int[] koCount = new int[MaxFighters];
    readonly float[] koT = new float[MaxFighters];
    readonly int[] outC = new int[MaxFighters];          // đếm ra ngoài của từng người (trận nhiều người)
    readonly float[] outTt = new float[MaxFighters];
    // HUD người thứ 3, thứ 4 + dấu mục tiêu
    readonly GameObject[] exRoot = new GameObject[ExtraN];
    readonly Text[] exName = new Text[ExtraN], exHp = new Text[ExtraN];
    readonly RectTransform[] exFill = new RectTransform[ExtraN];
    readonly Image[] exFillImg = new Image[ExtraN];
    Text targetMarker;

    const string PcHint = "Mũi tên: đi (bấm đúp + giữ = chạy)   A: Đánh   S: Vật   Z: Chuyển vị trí   X: Khiêu khích / Đè   Chạy + A hoặc S+A: Big Attack\n" +
                          "Đang vật: (mũi tên) + A/Z/X = ra đòn · bấm đúp mũi tên = Irish Whip · Giữ thế: mũi tên đi, A/S/Z/X = quật · Bị giữ: bấm liên tục   R: Đấu lại   P / bấm đồng hồ: Tạm dừng   F2: Nút cảm ứng   3-4 người: click đối thủ để chọn mục tiêu   Tag: X ở góc đài = đổi người";
    const string PcHelp =
        "<size=34><color=#FFD54A>CÁCH CHƠI</color></size>\n" +
        "Mũi tên: đi · bấm đúp: chạy\n" +
        "A: Đánh (3 lần = combo)\n" +
        "S: Vật · Z: Chuyển vị trí · X+Z: nhặt đồ\n" +
        "X: Khiêu khích / Đè người\n" +
        "Chạy + A, hoặc S + A: BIG ATTACK\n" +
        "Chạy + Z + A (đối thủ đứng ngoài đài): LAO RA NGOÀI\n" +
        "Hell in a Cell, đứng ngoài lồng sát vách + Z: leo lên nóc · trên nóc sát mép + Z: leo xuống, + A: nhảy xuống đối thủ\n" +
        "Bám vách lồng: mũi tên = leo 4 hướng (tới đỉnh giữ lên = trèo qua), Z = xuống · 2 người bám cạnh nhau: A = đấm, S = Russian leg sweep\n" +
        "Đối thủ đứng trên cột: A = đánh cho choáng, rồi S = đòn trên cột · Giữ đối thủ sát vách Hell in a Cell + đúp mũi tên vào vách = đập đầu\n" +
        "D (hoặc bấm hình tròn Finisher) = bật Finisher 10 giây: đang vật bấm S = đòn tủ, bấm đúng nút của đòn Special = Special (đứng: S + A, chạy / nằm / trên cao: A, Diving vật: S)\n" +
        "Trên cao: A = đòn Diving đánh, S = đòn Diving vật · chạy + S lúc đối thủ quay lưng = đòn từ sau lưng · trận 3 người trở lên: A cạnh người đang đè / khoá = dẫm phá thế\n" +
        "Chạy + A khi đối thủ nằm: Running Leg Drop / Rolling Senton\n" +
        "Z: chuyển vị trí (dây→apron→sàn, lên/xuống cột)\n" +
        "  trên apron: Z vào đài · Z + mũi tên ra ngoài: xuống sàn\n" +
        "Trên cột: A / S nhảy · Z xuống · ngoài đài 10 giây = thua\n" +
        "\n<color=#FFD54A>KHI ĐANG VẬT</color>\n" +
        "Mũi tên + A / Z / X: ra đòn\n" +
        "S + mũi tên: vòng ra sau lưng (đòn sau lưng)\n" +
        "Đúp mũi tên: Irish Whip · sát dây: ra apron · sát cột: ép vào góc\n" +
        "  Đ trên apron + đúp hướng vào đài: kéo vào trong\n" +
        "Đ trong góc: S đặt lên dây → A/Z/X đòn trên cao\n" +
        "\n<color=#FFD54A>PHẢN ĐÒN</color>\n" +
        "Bị đánh / bị vật: vùng đỏ + chấm vàng hiện trên thanh hồi phục\n" +
        "  bấm nút bất kỳ khi chấm trong vùng đỏ (trượt = khoá 0.3s)\n" +
        "Đối thủ bị quăng chạy tới: bấm S để bắt\n" +
        "\n<color=#FFD54A>FINISHER</color>\n" +
        "Thanh cam dưới thanh hồi phục: nạp khi đánh / chịu đòn / counter\n" +
        "  Đầy: đang vật, bấm S (không giữ mũi tên) = đòn tủ\n" +
        "\n<color=#FFD54A>GIỮ THẾ</color>\n" +
        "Mũi tên: đi cùng đối thủ · A/S/Z/X: quật\n" +
        "\n<color=#FFD54A>ĐỐI THỦ NẰM SÀN</color>\n" +
        "A: đập (Elbow Drop / Splash) · X: đè người\n" +
        "S: cầm đầu / chân → A/Z/X khoá · S+mũi tên lật\n" +
        "  bấm đúp mũi tên: nhấc dậy · S: buông\n" +
        "\n<color=#FFD54A>BỊ GIỮ / KHOÁ / ĐÈ</color>\n" +
        "Bấm nút liên tục để thoát\n" +
        "\n<size=22><color=#BBBBBB>Thử đòn: K Suplex · L Body Slam · M đòn kế tiếp · J tắt AI\nR: Đấu lại   P: Tạm dừng   F2: Nút cảm ứng   H: Ẩn / hiện bảng này</color></size>";
    const string TouchHint = "S: Vật · A: Đánh · Z: Chuyển vị trí · X: Khiêu khích / Đè · Đang vật: (cần điều khiển) + A/Z/X = ra đòn · Giữ thế: bấm nút bất kỳ để quật";

    void Awake() { Instance = this; }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        Application.targetFrameRate = 60;
        if (Application.isMobilePlatform) Screen.orientation = ScreenOrientation.LandscapeLeft;

        Arena.Build();
        MoveSettings.Load();
        Roster.Load();
        player = Spawn(true);
        cpu = Spawn(false);
        for (int i = 0; i < ExtraN; i++)
        {
            extra[i] = Spawn(false, "CPU " + (i + 2));
            extra[i].gameObject.AddComponent<WrestlerAI>();
            extra[i].gameObject.SetActive(false);
        }
        Fighters.Add(player); Fighters.Add(cpu);
        player.opponent = cpu;
        cpu.opponent = player;
        player.ApplyProfile(Roster.Get(Roster.Selected));
        player.gameObject.AddComponent<PlayerController>();
        cpu.gameObject.AddComponent<WrestlerAI>();

        SetupCamera();
        EnsureEventSystem();
        BuildHUD();
        creator = CreatorScreen.Build(p => { if (p != null) player.ApplyProfile(p); }, StartMatch);
        creator.onShapePreview = p => { if (p != null) player.ApplyBuildShapes(p); };   // u32: kéo dáng người
        EnterCreator();
    }

    Wrestler Spawn(bool isPlayer, string nm = null)
    {
        var go = new GameObject(nm ?? (isPlayer ? "Player" : "CPU"));
        var w = go.AddComponent<Wrestler>();
        w.isPlayer = isPlayer;
        return w;
    }

    void SetupCamera()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.04f, 0.07f);
        cam.fieldOfView = 45f;
        cam.farClipPlane = 80f;
        rig = cam.gameObject.AddComponent<CameraRig>();
        rig.a = player.transform;
        rig.b = cpu.transform;
        rig.group = Fighters;
        Sfx.Init(cam.gameObject);
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
        var module = es.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    // ---------- Màn tạo đô vật ----------
    public void EnterCreator()
    {
        StopFlow();
        PropManager.Clear();   // u36
        InCreator = true;
        Over = false;
        hudRoot.SetActive(false);
        cpu.gameObject.SetActive(false);
        foreach (var e in extra) { e.waiting = false; e.gameObject.SetActive(false); }
        tagMode = false; tornadoMode = false; numTeams = 0;
        player.team = cpu.team = -1; foreach (var e in extra) e.team = -1;
        player.eliminated = cpu.eliminated = false; foreach (var e in extra) e.eliminated = false;
        Fighters.Clear(); Fighters.Add(player); Fighters.Add(cpu);
        player.ResetFor(new Vector3(0f, Wrestler.GroundY, 0f), Vector3.back);
        player.showcase = true;
        rig.SetPreview(true);
        creator.Show(true);
        creator.SetMode(CreatorScreen.Mode.Roster);
    }

    // Dựng trận từ lựa chọn ở tab CHỌN ĐÔ VẬT (Roster.Picks): người chơi điều khiển Roster.PlayerIdx,
    // người còn lại lần lượt vào vật thể cpu, extra[0], extra[1]. Tornado / Tag: cột = đội, cột trống = không có đội đó.
    void StartMatch()
    {
        MoveSettings.Load();
        bool wantTeams = MatchRules.Team != 0;
        if (Roster.Validate(wantTeams) != null) return;   // màn chọn đã báo lỗi
        foreach (var rp in Roster.List) rp.Sanitize();
        Roster.Save();

        // Đội: đánh số lại các cột có người thành 0, 1, 2... theo thứ tự cột
        var cols = Roster.UsedColumns();
        int[] teamOf = new int[Roster.Columns];
        for (int c = 0; c < teamOf.Length; c++) teamOf[c] = cols.IndexOf(c);
        bool realTeams = false;   // có đội nào 2 người trở lên (nếu đội nào cũng 1 người thì như Single)
        if (wantTeams)
            foreach (int c in cols)
            {
                int n = 0;
                foreach (var pk in Roster.Picks) if (pk.col == c) n++;
                if (n >= 2) realTeams = true;
            }
        tagMode = realTeams && MatchRules.IsTag;
        tornadoMode = realTeams && MatchRules.IsTornado;
        numTeams = realTeams ? cols.Count : 0;

        // Thứ tự vật thể: người chơi trước; cpu = người đầu tiên của đội khác (đối thủ chính trên HUD);
        // Tag: người đầu tiên của mỗi đội khác đứng trong đài, nên xếp họ trước người chờ.
        Roster.Pick me = null;
        foreach (var pk in Roster.Picks) if (pk.idx == Roster.PlayerIdx) me = pk;
        if (me == null) me = Roster.Picks[0];
        var rest = new List<Roster.Pick>();
        foreach (var pk in Roster.Picks) if (pk != me) rest.Add(pk);
        if (realTeams)
        {
            var firsts = new List<Roster.Pick>(); var others = new List<Roster.Pick>();
            var seen = new HashSet<int> { me.col };
            foreach (var pk in rest)
            {
                if (!seen.Contains(pk.col)) { seen.Add(pk.col); firsts.Add(pk); }
                else others.Add(pk);
            }
            rest = firsts; rest.AddRange(others);
        }

        var objs = new Wrestler[MaxFighters];
        objs[0] = player; objs[1] = cpu;
        for (int i = 0; i < ExtraN; i++) objs[i + 2] = extra[i];
        Fighters.Clear();
        for (int i = 0; i < objs.Length; i++)
        {
            var o = objs[i];
            Roster.Pick pk = i == 0 ? me : (i - 1 < rest.Count ? rest[i - 1] : null);
            o.waiting = false; o.eliminated = false;
            if (pk == null) { o.team = -1; if (i > 0) o.gameObject.SetActive(false); continue; }
            o.gameObject.SetActive(true);
            o.ApplyProfile(Roster.Get(pk.idx));
            o.team = realTeams ? teamOf[pk.col] : -1;
            Fighters.Add(o);
        }
        for (int i = 0; i < ExtraN; i++) exName[i].text = extra[i].displayName;
        for (int i = 0; i < tagProfiles.Length; i++) tagProfiles[i] = i < Fighters.Count ? Fighters[i].curProfile : null;
        ApplyAI();
        playerName.text = player.displayName; playerName.color = Color.white;
        cpuName.text = cpu.displayName; cpuName.color = Color.white;
        Debug.Log("[Trận] " + Fighters.Count + " người" + (realTeams ? ", " + numTeams + " đội (" + MatchRules.TeamNames[MatchRules.Team] + ")" : "") + ": "
            + string.Join(", ", Fighters.ConvertAll(f => f.displayName + (f.team >= 0 ? " [đội " + (f.team + 1) + "]" : ""))));

        creator.Show(false);
        hudRoot.SetActive(true);
        rig.SetPreview(false);
        player.showcase = false;
        InCreator = false;
        ResetMatch();
        if (tornadoMode) Popup("TORNADO: " + numTeams + " ĐỘI");
        else if (tagMode) Popup("TAG TEAM");
    }

    // ---------- Giao diện trong trận ----------
    void BuildHUD()
    {
        var canvasGO = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        hudRoot = canvasGO;
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)canvasGO.transform;

        // HUD cũ (2 thanh giữa + thanh người 3..10): vẫn dựng để code cũ dùng được, nhưng ẩn hẳn (đợt 1 - C)
        var legacyGO = new GameObject("LegacyHUD", typeof(RectTransform));
        var legacy = (RectTransform)legacyGO.transform;
        legacy.SetParent(root, false);
        UIFactory.Stretch(legacy);
        playerName = BuildBar(legacy, true, out playerFill, out playerFillImg, out playerRec, out playerRecImg);
        cpuName = BuildBar(legacy, false, out cpuFill, out cpuFillImg, out cpuRec, out cpuRecImg);
        pHp = BuildHpExtras(playerFill, true);
        cHp = BuildHpExtras(cpuFill, false);
        BuildFinBar(legacy, true);
        BuildFinBar(legacy, false);
        BuildBalBar(legacy, true);
        BuildBalBar(legacy, false);
        for (int i = 0; i < ExtraN; i++) BuildExtraBar(legacy, i);
        legacyGO.SetActive(false);
        // HUD mới: cụm người chơi (trái) + cụm mục tiêu (phải), xem MatchHud.cs
        BuildHudClusters(root);
        targetMarker = UIFactory.MakeText(root, "▼", 60, new Vector2(0f, 0f), Vector2.zero, new Vector2(80f, 80f), new Color(1f, 0.25f, 0.2f));
        targetMarker.raycastTarget = false;
        targetMarker.enabled = false;

        // Bảng tạm dừng (nằm dưới đồng hồ để bấm đồng hồ lần nữa là tiếp tục)
        pausePanel = new GameObject("PausePanel", typeof(RectTransform));
        var prt = (RectTransform)pausePanel.transform;
        prt.SetParent(root, false);
        UIFactory.Stretch(prt);
        var dim = UIFactory.MakeImage("Dim", prt, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f));
        UIFactory.Stretch(dim.rectTransform);
        dim.raycastTarget = false;
        UIFactory.MakeText(prt, "TẠM DỪNG", 96, new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(900f, 130f), new Color(1f, 0.85f, 0.2f));
        UIFactory.MakeButton(prt, "TIẾP TỤC", new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(460f, 100f), new Color(0.15f, 0.65f, 0.25f), 44, TogglePause);
        UIFactory.MakeButton(prt, "ĐẤU LẠI", new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(460f, 100f), new Color(0.3f, 0.3f, 0.4f), 44, ResetMatch);
        UIFactory.MakeButton(prt, "ROSTER", new Vector2(0.5f, 0.5f), new Vector2(0f, -180f), new Vector2(460f, 100f), new Color(0.2f, 0.4f, 0.85f), 44, EnterCreator);
        pausePanel.SetActive(false);

        // Đồng hồ bấm giờ (cũng là nút Pause) ở giữa phía trên
        var clockBtn = UIFactory.MakeButton(root, "", new Vector2(0.5f, 1f), new Vector2(0f, -21f), new Vector2(128f, 38f), new Color(0f, 0f, 0f, 0.65f), 28, TogglePause);
        var nav = clockBtn.navigation; nav.mode = Navigation.Mode.None; clockBtn.navigation = nav;
        clockText = clockBtn.GetComponentInChildren<Text>();
        scoreText = UIFactory.MakeText(root, "", 24, new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(800f, 34f), new Color(0.9f, 0.9f, 0.95f));
        scoreText.raycastTarget = false;

        // Bình luận: giữa, phía trên (dưới thanh máu)
        bigText = UIFactory.MakeText(root, "", 76, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(1400f, 100f), Color.white);
        popupText = UIFactory.MakeText(root, "", 40, new Vector2(0.5f, 1f), new Vector2(0f, -240f), new Vector2(1400f, 60f), new Color(1f, 0.85f, 0.2f));
        bigText.raycastTarget = popupText.raycastTarget = false;
        hintText = UIFactory.MakeText(root, PcHint, 26, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1500f, 90f), new Color(0.85f, 0.85f, 0.9f));

        // Bảng hướng dẫn bên trái: nền đen trong suốt, chữ to
        var panel = UIFactory.MakeImage("HelpPanel", root, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, -30f), new Vector2(580f, 890f), new Color(0f, 0f, 0f, 0.55f));
        panel.raycastTarget = false;
        helpPanel = panel.gameObject;
        var help = UIFactory.MakeText(panel.transform, PcHelp, 23, new Vector2(0f, 1f), new Vector2(26f, -24f), new Vector2(530f, 850f), Color.white, TextAnchor.UpperLeft);
        var hrt = help.rectTransform;
        hrt.pivot = new Vector2(0f, 1f);
        hrt.anchoredPosition = new Vector2(26f, -24f);
        help.supportRichText = true;
        help.lineSpacing = 1.08f;
        help.horizontalOverflow = HorizontalWrapMode.Wrap;
        var ol = help.GetComponent<Outline>();
        if (ol != null) ol.effectDistance = new Vector2(1.5f, -1.5f);

        touchRoot = TouchControls.Build(root);

        endButtons = new GameObject("EndButtons", typeof(RectTransform));
        var ebt = (RectTransform)endButtons.transform;
        ebt.SetParent(root, false);
        UIFactory.Stretch(ebt);
        UIFactory.MakeButton(ebt, "ĐẤU LẠI", new Vector2(0.5f, 0.33f), new Vector2(-230f, 0f), new Vector2(400f, 110f), new Color(0.15f, 0.65f, 0.25f), 44, ResetMatch);
        UIFactory.MakeButton(ebt, "ROSTER", new Vector2(0.5f, 0.33f), new Vector2(230f, 0f), new Vector2(400f, 110f), new Color(0.2f, 0.4f, 0.85f), 44, EnterCreator);
        endButtons.SetActive(false);

        SetTouchVisible(Application.isMobilePlatform || Touchscreen.current != null);
    }

    void SetTouchVisible(bool on)
    {
        touchRoot.SetActive(on);
        if (helpPanel != null) helpPanel.SetActive(false);   // bảng hướng dẫn chỉ hiện khi bấm H (đợt 1 - J)
        hintText.gameObject.SetActive(false);                 // bỏ dòng hướng dẫn dưới màn hình
        hintText.text = on ? TouchHint : PcHint;
        hintText.fontSize = on ? 24 : 26;
        var rt = hintText.rectTransform;
        rt.anchorMin = rt.anchorMax = on ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
        rt.anchoredPosition = on ? new Vector2(0f, -300f) : new Vector2(0f, 60f);
    }

    // Thanh máu gọn cho người thứ 3..10: xếp 2 cột hai bên (chẵn trái, lẻ phải), mỗi hàng thấp dần
    void BuildExtraBar(RectTransform root, int i)
    {
        bool left = i % 2 == 0;
        float x = left ? -740f : 740f;
        float dy = -(i / 2) * 58f;
        var rootGO = new GameObject("ExtraBar" + i, typeof(RectTransform));
        var rt = (RectTransform)rootGO.transform;
        rt.SetParent(root, false);
        UIFactory.Stretch(rt);
        exRoot[i] = rootGO;
        Vector2 anchor = new Vector2(0.5f, 1f);
        exName[i] = UIFactory.MakeText(rt, "", 22, anchor, new Vector2(x, -150f + dy), new Vector2(380f, 28f), Color.white, left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
        exName[i].raycastTarget = false;
        var bg = UIFactory.MakeImage("ExBar", rt, anchor, new Vector2(0.5f, 0.5f), new Vector2(x, -174f + dy), new Vector2(380f, 18f), new Color(0f, 0f, 0f, 0.6f));
        bg.raycastTarget = false;
        exFillImg[i] = UIFactory.MakeImage("Fill", bg.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Color.green);
        exFillImg[i].raycastTarget = false;
        exFill[i] = exFillImg[i].rectTransform;
        exHp[i] = UIFactory.MakeText(bg.transform, "", 15, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380f, 18f), Color.white);
        exHp[i].raycastTarget = false;
        rootGO.SetActive(false);
    }

    // Thanh máu (dày) + thanh hồi phục (mỏng) đặt hai bên giữa màn hình, phía trên
    Text BuildBar(RectTransform root, bool left, out RectTransform fill, out Image fillImg, out RectTransform rec, out Image recImg)
    {
        Vector2 anchor = new Vector2(0.5f, 1f);
        float x = left ? -330f : 330f;
        var bg = UIFactory.MakeImage("HPBar", root, anchor, new Vector2(0.5f, 0.5f), new Vector2(x, -66f), new Vector2(560f, 36f), new Color(0f, 0f, 0f, 0.6f));
        bg.raycastTarget = false;
        fillImg = UIFactory.MakeImage("Fill", bg.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Color.green);
        fillImg.raycastTarget = false;
        fill = fillImg.rectTransform;

        var rbg = UIFactory.MakeImage("RecBar", root, anchor, new Vector2(0.5f, 0.5f), new Vector2(x, -94f), new Vector2(560f, 14f), new Color(0f, 0f, 0f, 0.6f));
        rbg.raycastTarget = false;
        recImg = UIFactory.MakeImage("Fill", rbg.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0.3f, 0.7f, 1f));
        recImg.raycastTarget = false;
        rec = recImg.rectTransform;
        // COUNTER: vùng đỏ + chấm vàng chạy trên thanh hồi phục
        int si = left ? 0 : 1;
        cwZone[si] = UIFactory.MakeImage("CounterZone", rbg.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0.95f, 0.15f, 0.12f, 0.9f));
        cwZone[si].raycastTarget = false;
        cwDot[si] = UIFactory.MakeImage("CounterDot", rbg.transform, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 26f), new Color(1f, 0.9f, 0.15f));
        cwDot[si].raycastTarget = false;
        cwZone[si].enabled = cwDot[si].enabled = false;

        var name = UIFactory.MakeText(root, "", 30, anchor, new Vector2(x, -28f), new Vector2(560f, 40f), Color.white,
            left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
        name.raycastTarget = false;
        return name;
    }

    // ----- Số máu + vệt máu vừa mất + số sát thương bay lên -----
    class HpExtras
    {
        public RectTransform ghost; public Image ghostImg;
        public Text hp, dmg;
        public float ghostPct = 1f, lastHP = -1f, dmgTimer, dmgSum;
    }
    HpExtras pHp, cHp;

    HpExtras BuildHpExtras(RectTransform fill, bool left)
    {
        var bg = (RectTransform)fill.parent;
        var x = new HpExtras();
        x.ghostImg = UIFactory.MakeImage("Ghost", bg, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(1f, 0.95f, 0.75f, 0.85f));
        x.ghostImg.raycastTarget = false;
        x.ghost = x.ghostImg.rectTransform;
        x.ghost.SetSiblingIndex(0);   // nằm dưới thanh máu
        x.hp = UIFactory.MakeText(bg, "", 26, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 36f), Color.white);
        x.hp.raycastTarget = false;
        x.dmg = UIFactory.MakeText(bg, "", 34, new Vector2(left ? 0.2f : 0.8f, 0f), new Vector2(0f, -30f), new Vector2(200f, 44f), new Color(1f, 0.35f, 0.25f));
        x.dmg.raycastTarget = false;
        return x;
    }

    void UpdateHp(HpExtras x, Wrestler w, bool left, float dt)
    {
        if (x == null) return;
        float pct = w.HPPercent;
        if (x.lastHP < 0f || w.HP > x.lastHP + 0.01f) { x.ghostPct = pct; x.dmgSum = 0f; }
        else if (w.HP < x.lastHP - 0.01f)
        {
            x.dmgSum += x.lastHP - w.HP;
            x.dmgTimer = 1.2f;
        }
        x.lastHP = w.HP;
        // vệt sáng tụt dần theo thanh máu
        x.ghostPct = x.dmgTimer > 0.7f ? x.ghostPct : Mathf.MoveTowards(x.ghostPct, pct, dt * 0.5f);
        SetFill(x.ghost, x.ghostImg, left, Mathf.Max(x.ghostPct, pct));
        x.ghostImg.color = new Color(1f, 0.95f, 0.75f, 0.85f);
        x.hp.text = Mathf.CeilToInt(w.HP) + " / " + Mathf.RoundToInt(w.maxHP);
        if (x.dmgTimer > 0f)
        {
            x.dmgTimer -= dt;
            if (x.dmgSum >= 1f) x.dmg.text = "-" + Mathf.RoundToInt(x.dmgSum);
            float k = Mathf.Clamp01(x.dmgTimer / 1.2f);
            x.dmg.rectTransform.anchoredPosition = new Vector2(0f, -30f - (1f - k) * 30f);
            var c = x.dmg.color; c.a = Mathf.Clamp01(k * 2f); x.dmg.color = c;
            if (x.dmgTimer <= 0f) { x.dmg.text = ""; x.dmgSum = 0f; }
        }
    }

    readonly Image[] cwZone = new Image[2], cwDot = new Image[2];

    void SetCounterUI(int si, Wrestler w, bool left)
    {
        var z = cwZone[si]; var d = cwDot[si];
        if (z == null || d == null) return;
        bool on = w != null && w.cwActive;
        z.enabled = d.enabled = on;
        if (!on) return;
        float width = w.CounterWidth, c = w.CounterCenter, p = w.CounterDot;
        // thanh bên trái đầy từ giữa ra ngoài: đảo chiều cho khớp
        if (left) { c = 1f - c; p = 1f - p; }
        var zr = z.rectTransform;
        zr.anchorMin = new Vector2(Mathf.Clamp01(c - width * 0.5f), 0f);
        zr.anchorMax = new Vector2(Mathf.Clamp01(c + width * 0.5f), 1f);
        zr.offsetMin = Vector2.zero; zr.offsetMax = Vector2.zero;
        var dr = d.rectTransform;
        dr.anchorMin = dr.anchorMax = new Vector2(p, 0.5f);
        dr.anchoredPosition = Vector2.zero;
        d.color = w.CounterLocked ? new Color(0.5f, 0.5f, 0.5f) : new Color(1f, 0.9f, 0.15f);
    }

    static void SetRecover(RectTransform fill, Image img, bool left, float pct)
    {
        pct = Mathf.Clamp01(pct);
        img.enabled = pct > 0.005f;
        fill.anchorMin = left ? new Vector2(1f - pct, 0f) : Vector2.zero;   // đầy dần từ giữa ra ngoài
        fill.anchorMax = left ? Vector2.one : new Vector2(pct, 1f);
        fill.offsetMin = new Vector2(2f, 2f);
        fill.offsetMax = new Vector2(-2f, -2f);
    }

    static void SetFill(RectTransform fill, Image img, bool left, float pct)
    {
        pct = Mathf.Clamp01(pct);
        img.enabled = pct > 0.005f;
        fill.anchorMin = left ? new Vector2(1f - pct, 0f) : Vector2.zero;
        fill.anchorMax = left ? Vector2.one : new Vector2(pct, 1f);
        fill.offsetMin = new Vector2(3f, 3f);
        fill.offsetMax = new Vector2(-3f, -3f);
        img.color = Color.Lerp(new Color(0.9f, 0.15f, 0.1f), new Color(0.2f, 0.85f, 0.25f), pct);
    }

    void Update()
    {
        if (player == null || bigText == null) return;
        float dt = Time.deltaTime;
        var kb = Keyboard.current;

        if (InCreator)
        {
            // Nhân vật xoay tròn để xem trước; u40: tab ATTIRES thì đứng im, quay mặt về camera
            if (creator.PreviewStill && Camera.main != null)
            {
                Vector3 to = Camera.main.transform.position - player.transform.position; to.y = 0f;
                if (to.sqrMagnitude > 0.001f) player.transform.rotation = Quaternion.RotateTowards(player.transform.rotation, Quaternion.LookRotation(to), 360f * dt);
            }
            else player.transform.Rotate(0f, 40f * dt, 0f);
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                && creator.CurrentMode == CreatorScreen.Mode.Setup && !AnyInputFocused()) creator.RightButton();
            return;
        }

        UpdateHudClusters(dt);   // HUD mới (MatchHud.cs)
        UpdateMatchClock(dt);
        UpdateKnockout(dt);
        UpdateCountOut(dt);
        UpdateMultiUI();
        if (!Frozen && Multi && player.Alive) HandleTargetClick();

        if (bigTimer > 0f) { bigTimer -= dt; if (bigTimer <= 0f) bigText.text = ""; }
        if (popupTimer > 0f) { popupTimer -= dt; if (popupTimer <= 0f) popupText.text = ""; }
        popupText.transform.localScale = Vector3.Lerp(popupText.transform.localScale, Vector3.one, dt * 10f);
        bigText.transform.localScale = Vector3.Lerp(bigText.transform.localScale, Vector3.one, dt * 10f);

        if (player.State == WState.Pinned)
        {
            popupText.text = "BẤM LIÊN TỤC ĐỂ THOÁT!";
            popupTimer = 0.2f;
        }

        if (kb != null)
        {
            if (kb.rKey.wasPressedThisFrame) ResetMatch();
            if (kb.pKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) TogglePause();
            if (kb.f2Key.wasPressedThisFrame) SetTouchVisible(!touchRoot.activeSelf);
            if (kb.hKey.wasPressedThisFrame && helpPanel != null) helpPanel.SetActive(!helpPanel.activeSelf);
            if (Over && kb.cKey.wasPressedThisFrame) EnterCreator();
#if UNITY_EDITOR
            // Phím thử nghiệm (chỉ trong Unity Editor): F9 quay chậm, F10 vật ngay đối thủ
            if (kb.f8Key.wasPressedThisFrame)   // u57: thử nối khoá
            {
                Tune.LockTest = (Tune.LockTest + 1) % 4;
                Popup("Thử nối khoá: " + new[] { "TẮT (xác suất thật)", "100% chuyển đòn", "100% counter", "xen kẽ chuyển đòn / counter" }[Tune.LockTest]);
            }
            if (kb.f9Key.wasPressedThisFrame) Time.timeScale = Time.timeScale < 0.5f ? 1f : 0.2f;
            if (kb.f10Key.wasPressedThisFrame && !Over && player.IsFree && cpu.IsFree)
            {
                cpu.transform.position = player.transform.position + player.transform.forward * 0.9f;
                player.BeginGrapple();
            }
            // F11 hoặc K: đặt lại trận, vật đối thủ và ra ngay Vertical Suplex (thử đòn làm từ Blender)
            if (kb.f11Key.wasPressedThisFrame || kb.kKey.wasPressedThisFrame) TestMove(MoveDef.VerticalSuplex);
            // U: gỡ lỗi tư thế gốc
            if (kb.uKey.wasPressedThisFrame)
            {
                var bpp = player.GetComponentInChildren<BakedPosePlayer>();
                if (bpp != null)
                {
                    if (bpp.root == null) bpp.root = player.transform;
                    string msg = bpp.DebugRest("upperarm_r", "lowerarm_r") + "\n" + bpp.DebugRest("thigh_r", "calf_r") + "\n" + bpp.DebugRest("pelvis", "neck_01");
                    Debug.Log(msg);
                    bigText.fontSize = 34; bigText.text = msg; bigTimer = 20f;
                }
            }
            // L: thử Body Slam
            if (kb.lKey.wasPressedThisFrame) TestMove(MoveDef.BodySlam);
            // M: lần lượt thử các đòn còn lại
            if (kb.mKey.wasPressedThisFrame)
            {
                var list = new[] { MoveDef.Powerbomb, MoveDef.Ddt, MoveDef.Brainbuster, MoveDef.HipToss, MoveDef.SamoanDrop, MoveDef.SnapSuplex, MoveDef.InvertedSuplex,
                                  MoveDef.Cutter, MoveDef.Hurricanrana, MoveDef.PressSlam, MoveDef.Spinebuster, MoveDef.Piledriver, MoveDef.Tombstone, MoveDef.SitoutPowerbomb };
                testIndex = (testIndex + 1) % list.Length;
                TestMove(list[testIndex]);
            }
            // F12 hoặc J: bật/tắt AI của máy (để thử đòn)
            if ((kb.f12Key.wasPressedThisFrame || kb.jKey.wasPressedThisFrame))
            {
                CpuAI = !CpuAI;
                Popup(CpuAI ? "AI: bật" : "AI: tắt");
            }
#endif
        }
    }

    static bool AnyInputFocused()
    {
        var es = EventSystem.current;
        var go = es != null ? es.currentSelectedGameObject : null;
        var f = go != null ? go.GetComponent<InputField>() : null;
        return f != null && f.isFocused;
    }

    // ----- Trận nhiều người: HUD người thứ 3/4, dấu mục tiêu, click chọn mục tiêu -----
    static readonly Color TagGold = new Color(1f, 0.85f, 0.2f);
    void TagName(Text t, Wrestler w)
    {
        if (t == null || w == null) return;
        bool isT = player != null && player.SelectedTarget == w && w != player;
        t.text = (isT ? "▶ " : "") + w.displayName + (w.eliminated ? " (LOẠI)" : w.waiting ? " (CHỜ TAG)" : "");
        t.color = (w.eliminated || w.waiting) ? new Color(0.55f, 0.55f, 0.55f) : (isT ? TagGold : Color.white);
    }

    void UpdateMultiUI()
    {
        bool multi = Multi;
        for (int i = 0; i < ExtraN; i++)
        {
            bool on = multi && i < Fighters.Count - 2;
            if (exRoot[i] != null && exRoot[i].activeSelf != on) exRoot[i].SetActive(on);
            if (!on) continue;
            var e = extra[i];
            SetFill(exFill[i], exFillImg[i], false, e.HPPercent);
            exHp[i].text = Mathf.CeilToInt(e.HP) + " / " + Mathf.RoundToInt(e.maxHP);
            TagName(exName[i], e);
        }
        if (multi)
        {
            TagName(playerName, player);
            TagName(cpuName, cpu);
        }
        if (targetMarker == null) return;
        Wrestler tgt = multi && !Over && !Intermission && !player.noTarget ? player.SelectedTarget : null;   // u49: mục tiêu trống thì không hiện dấu
        bool show = tgt != null && tgt.Alive && Camera.main != null;
        if (show)
        {
            Vector3 sp = Camera.main.WorldToScreenPoint(tgt.transform.position + Vector3.up * 2.7f);
            show = sp.z > 0f;
            if (show)
            {
                var cv = hudRoot.GetComponent<Canvas>();
                float k = cv != null && cv.scaleFactor > 0.01f ? cv.scaleFactor : 1f;
                targetMarker.rectTransform.anchoredPosition = new Vector2(sp.x, sp.y + Mathf.Sin(Time.unscaledTime * 6f) * 8f) / k;
            }
        }
        targetMarker.enabled = show;
    }

    // Click chuột (hoặc chạm) vào một đối thủ để chọn làm mục tiêu
    // Shift: chuyển mục tiêu của người chơi sang đối thủ kế tiếp (không chọn đồng đội)
    // u49: đổi liên tục qua từng đối thủ, hết lượt thì TRỐNG (không nhắm ai: nút 0 chạy thẳng), bấm tiếp lại từ người đầu. Cả 1 đấu 1.
    public void CycleTarget()
    {
        if (Frozen || player == null || !player.Alive) return;
        var list = new List<Wrestler>();
        foreach (var f in Fighters) if (f != player && f.Alive && !f.IsAlly(player)) list.Add(f);
        if (list.Count < 1) return;
        int i = player.noTarget ? -1 : list.IndexOf(player.SelectedTarget);
        if (i + 1 >= list.Count)
        {
            player.noTarget = true;
            Debug.Log("[Mục tiêu] " + player.displayName + " -> trống (Shift)");
            Popup("Mục tiêu: (trống)");
            return;
        }
        var nx = list[i + 1];
        player.noTarget = false;
        player.SetTarget(nx, "Shift");
        Popup("Mục tiêu: " + nx.displayName);
    }

    void HandleTargetClick()
    {
        var cam = Camera.main;
        if (cam == null) return;
        var mouse = Mouse.current; var ts = Touchscreen.current;
        Vector2 pos = Vector2.zero; bool pressed = false;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            pos = mouse.position.ReadValue();
            pressed = !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
        }
        else if (ts != null && ts.primaryTouch.press.wasPressedThisFrame)
        {
            pos = ts.primaryTouch.position.ReadValue();
            pressed = !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(ts.primaryTouch.touchId.ReadValue()));
        }
        if (!pressed) return;
        Wrestler best = null; float bd = Screen.height * 0.12f;
        foreach (var f in Fighters)
        {
            if (f == player || !f.Alive || f.IsAlly(player)) continue;
            Vector3 sp = cam.WorldToScreenPoint(f.transform.position + Vector3.up * 1.0f);
            if (sp.z <= 0f) continue;
            float d = Vector2.Distance(new Vector2(sp.x, sp.y), pos);
            if (d < bd) { bd = d; best = f; }
        }
        if (best == null) return;
        player.noTarget = false;   // u49
        player.SetTarget(best, "người chơi click");
        Popup("Mục tiêu: " + best.displayName);
    }

    // ----- Tag team: đổi người ở góc đài -----
    // Đồng đội đang chờ ngoài apron (nếu nhiều người chờ thì lấy người còn nhiều máu nhất)
    public Wrestler PartnerOf(Wrestler w)
    {
        if (!tagMode || w == null || w.team < 0) return null;
        Wrestler best = null;
        foreach (var f in Fighters)
            if (f != w && f.team == w.team && f.waiting && !f.eliminated && (best == null || f.HPPercent > best.HPPercent)) best = f;
        return best;
    }

    // Điểm đứng trong đài ở góc đội mình (đội 1: -,-  ·  đội 2: +,+  ·  đội 3: +,-  ·  đội 4: -,+)
    public Vector3 TagCornerInside(Wrestler w)
    {
        Vector2 sg = Wrestler.TeamCornerSign(w != null ? w.team : 0);
        float c = Wrestler.RingHalf - 0.6f;
        return new Vector3(sg.x * c, Wrestler.GroundY, sg.y * c);
    }

    // Gần góc đài phe mình + đồng đội đang chờ thì đổi người. Trả về true nếu đã tag.
    public bool TryTag(Wrestler w)
    {
        if (!tagMode || Over || Intermission || InCreator || w == null) return false;
        var partner = PartnerOf(w);
        if (partner == null || !partner.waiting) return false;
        if (!w.IsFree || w.onApron || w.onFloor || w.onTop) return false;
        Vector3 d = w.transform.position - TagCornerInside(w); d.y = 0f;
        if (d.magnitude > 2.4f) return false;
        int ti = Mathf.Clamp(w.team, 0, lastTagT.Length - 1);
        if (Time.time - lastTagT[ti] < 3f) return false;
        lastTagT[ti] = Time.time;
        DoTag(w, partner);
        return true;
    }

    // Hai vật thể đổi hồ sơ + máu + thanh Finisher cho nhau: vật thể trong đài (w) luôn là người đang đánh,
    // vật thể ở apron (partner) mang người vừa ra. Nhờ vậy người chơi vẫn điều khiển đúng một vật thể.
    void DoTag(Wrestler w, Wrestler partner)
    {
        var wp = w.curProfile; var pp = partner.curProfile;
        float wHp = w.HP, wFin = w.finisherMeter, pHp = partner.HP, pFin = partner.finisherMeter;
        int wSt = w.finisherStock, pSt = partner.finisherStock;
        w.finisherStock = pSt; partner.finisherStock = wSt;
        string outName = w.displayName, inName = partner.displayName;
        w.ApplyProfile(pp); partner.ApplyProfile(wp);
        w.SetHP(pHp); partner.SetHP(wHp);
        w.finisherMeter = pFin; partner.finisherMeter = wFin;
        w.transform.position = TagCornerInside(w);
        Vector3 toCenter = -w.transform.position; toCenter.y = 0f;
        w.transform.rotation = Quaternion.LookRotation(toCenter);
        Debug.Log("[Tag] " + outName + " ra, " + inName + " vào thay (máu " + Mathf.CeilToInt(pHp) + ")");
        Popup("TAG! " + inName + " vào thay " + outName);
        Sfx.Hit();
        Crowd.Excite();
    }

    int testIndex = -1;

    void TestMove(MoveDef m)
    {
        ResetMatch();
        cpu.transform.position = player.transform.position + player.transform.forward * 0.9f;
        player.BeginGrapple();
        player.DebugMove(m);
    }

    // Lời bình luận có tên người ra đòn → người chịu đòn (chỉ khi trận > 2 người; 1 đấu 1 giữ nguyên)
    public static string Tag(Wrestler a, Wrestler b, string s)
    {
        if (Instance == null || !Instance.Multi || (Instance.tagMode && Instance.numTeams <= 2) || a == null || s == null) return s;
        if (s.Contains(a.displayName) || (b != null && s.Contains(b.displayName))) return s;
        return a.displayName + (b != null ? " → " + b.displayName : "") + ": " + s;
    }

    public static void Popup(string s)
    {
        if (Instance == null || Instance.popupText == null) return;
        Instance.popupText.text = s;
        Instance.popupTimer = 1.3f;
        Instance.popupText.transform.localScale = Vector3.one * 1.4f;
    }

    public static void Big(string s)
    {
        if (Instance == null || Instance.bigText == null) return;
        Instance.ShowBig(s, 1.4f);
    }

    void ShowBig(string s, float time)
    {
        bigText.text = s;
        bigTimer = time;
        bigText.transform.localScale = Vector3.one * 1.5f;
    }

    // ---------- Đè người ----------
    public void StartPinCount(Wrestler pinner, Wrestler victim)
    {
        StopPin(victim);
        victim.PinStarted();
        pinRoutines[victim] = StartCoroutine(PinCount(pinner, victim));
        Debug.Log("[Pin] " + pinner.displayName + " đè " + victim.displayName);
    }

    void StopPins()
    {
        foreach (var kv in pinRoutines) if (kv.Value != null) StopCoroutine(kv.Value);
        pinRoutines.Clear();
    }

    void StopPin(Wrestler v)
    {
        Coroutine c;
        if (v != null && pinRoutines.TryGetValue(v, out c)) { if (c != null) StopCoroutine(c); pinRoutines.Remove(v); }
    }

    IEnumerator PinCount(Wrestler pinner, Wrestler victim)
    {
        Popup(Tag(pinner, victim, "ĐÈ NGƯỜI!"));
        for (int i = 1; i <= 3; i++)
        {
            // u41: kiểm tra rope break liên tục trong lúc đếm
            for (float w = 0f; w < 0.9f; w += Time.deltaTime)
            {
                victim.AiPinStruggle(Time.deltaTime);   // u58: AI gượng liên tục (thay cho tung xúc xắc ở nhịp 2, 3)
                if (pinner.State != WState.Pinning || victim.State != WState.Pinned) { pinRoutines.Remove(victim); yield break; }
                if (victim.TouchingRopes()) { RopeBreakPin(pinner, victim); yield break; }
                yield return null;
            }
            if (pinner.State != WState.Pinning || victim.State != WState.Pinned) { pinRoutines.Remove(victim); yield break; }
            // Còn khoẻ (trên 60% máu) thì luôn tự thoát, như đấu vật thật
            bool weak = victim.finisherStunT > 0f;   // vừa dính đòn tủ: khó thoát
            if (i >= 2 && victim.HPPercent > 0.6f && !weak) { KickOut(victim); yield break; }
            ShowBig(i.ToString(), 0.7f);
            Sfx.Count();
        }
        pinRoutines.Remove(victim);
        ScoreFall(pinner, victim, null, false);
    }

    // u41: đè sát dây -> trọng tài dừng đếm (không tính fall)
    void RopeBreakPin(Wrestler pinner, Wrestler victim)
    {
        Debug.Log("[Rope break] " + victim.displayName + " chạm dây lúc bị " + pinner.displayName + " đè - huỷ đếm");
        StopPin(victim);
        victim.OnKickOut();
        if (victim.opponent != null && victim.opponent.State == WState.Pinning) victim.opponent.OnKickedOff();
        ShowBig("ROPE BREAK!", 1f);
        Crowd.Excite();
    }

    public void KickOut(Wrestler victim)
    {
        StopPin(victim);
        victim.OnKickOut();
        if (victim.opponent != null && victim.opponent.State == WState.Pinning) victim.opponent.OnKickedOff();
        ShowBig("THOÁT!", 0.9f);
        Crowd.Excite();
    }

    // ----- Đếm ra ngoài: ai ở sàn ngoài đài quá 10 giây thì thua fall (Win) / thua cả trận (Eliminate). Cả hai ở ngoài = hoà -----
    int outCount;
    float outT;
    // u39: luật Outside. Eliminate: bị ném / rơi xuống sàn ngoài (không phải tự bước ra bằng Z) = bị loại.
    readonly bool[] wasOnFloor = new bool[MaxFighters];
    bool CheckEliminateOut()
    {
        if (MatchRules.CountOut != MatchRules.OutEliminate) { for (int i = 0; i < wasOnFloor.Length; i++) wasOnFloor[i] = false; return false; }
        for (int i = 0; i < Fighters.Count && i < wasOnFloor.Length; i++)
        {
            var f = Fighters[i];
            bool now = f != null && f.Alive && !f.waiting && f.onFloor;
            bool arrived = now && !wasOnFloor[i];
            wasOnFloor[i] = now;
            if (!arrived) continue;
            if (Time.time - f.selfOutT < Tune.SelfOutGrace) { Debug.Log("[Outside] " + f.displayName + " tự ra sàn ngoài - không bị loại"); continue; }
            Debug.Log("[Outside] " + f.displayName + " bị ném / rơi ra ngoài -> bị loại");
            if (Multi) { KnockedOut(f, "BỊ LOẠI (rơi ra ngoài đài)", true); }
            else
            {
                var winner = f == player ? cpu : player;
                ScoreFall(winner, f, "BỊ LOẠI! (rơi ra ngoài đài)", false);
            }
            return true;
        }
        return false;
    }

    // Số đếm ra ngoài hiện tại của một người (AI dùng để biết lúc nào nên chạy về đài)
    public int OutCountOf(Wrestler w)
    {
        if (w == null || !w.onFloor || !MatchRules.OutCounting) return 0;
        if (!Multi) return outCount;
        int i = Fighters.IndexOf(w);
        return i >= 0 && i < outC.Length ? outC[i] : 0;
    }

    void UpdateCountOut(float dt)
    {
        if (Over || Intermission || Paused || player == null || cpu == null) return;
        if (CheckEliminateOut()) return;
        if (Multi) { UpdateCountOutMulti(dt); return; }
        if (!MatchRules.OutCounting) { outCount = 0; outT = 0f; return; }
        bool pOut = player.onFloor, cOut = cpu.onFloor;
        if (!pOut && !cOut) { outCount = 0; outT = 0f; return; }
        outT += dt;
        if (outT < 1f) return;
        outT -= 1f;
        outCount++;
        ShowBig(outCount.ToString(), 0.8f);
        Sfx.Hit();
        if (outCount < MatchRules.OutLimit) return;
        outCount = 0;
        if (pOut && cOut) { EndDraw("HOÀ! CẢ HAI BỊ ĐẾM RA NGOÀI"); return; }
        var loser = pOut ? player : cpu;
        var winner = pOut ? cpu : player;
        ScoreFall(winner, loser, "ĐẾM RA NGOÀI!", false);
    }

    public void SubmissionWin(Wrestler winner, Wrestler loser)
    {
        if (Over || Intermission) return;
        Crowd.Excite();
        ScoreFall(winner, loser, "XIN THUA!", false);
    }

    // ----- Knock-out: No Health (hết máu = thua fall) / 10 count (hết máu + nằm sàn thì đếm 10, bấm liên tục để dậy) -----
    void UpdateKnockout(float dt)
    {
        if (Over || Intermission || Paused || InCreator || player == null || cpu == null) return;
        if (Multi) { UpdateKnockoutMulti(dt); return; }
        bool noHealth = MatchRules.KoNoHealth, ten = MatchRules.KoTenCount;
        for (int i = 0; i < 2; i++)
        {
            var w = i == 0 ? player : cpu;
            var o = i == 0 ? cpu : player;
            if ((!noHealth && !ten) || w.HP > 0.01f) { koCount[i] = 0; koT[i] = 0f; w.koHold = false; continue; }
            if (noHealth) { ScoreFall(o, w, "KO!", false); return; }
            if (w.State != WState.Down) { koCount[i] = 0; koT[i] = 0f; w.koHold = false; continue; }
            w.koHold = true;
            koT[i] += dt;
            if (koT[i] < 1f) continue;
            koT[i] -= 1f;
            koCount[i]++;
            ShowBig(koCount[i].ToString(), 0.8f);
            Sfx.Count();
            if (koCount[i] >= 10) { ScoreFall(o, w, "10 COUNT!", false); return; }
        }
    }

    // ----- Trận nhiều người: đếm ra ngoài / KO tính riêng cho từng người -----
    void UpdateCountOutMulti(float dt)
    {
        for (int i = 0; i < Fighters.Count; i++)
        {
            var f = Fighters[i];
            if (!MatchRules.OutCounting || !f.Alive || !f.onFloor) { outC[i] = 0; outTt[i] = 0f; continue; }
            outTt[i] += dt;
            if (outTt[i] < 1f) continue;
            outTt[i] -= 1f;
            outC[i]++;
            ShowBig(f.displayName + " " + outC[i], 0.8f);
            Sfx.Hit();
            if (outC[i] >= MatchRules.OutLimit)
            {
                outC[i] = 0;
                KnockedOut(f, "ĐẾM RA NGOÀI", false);
                if (Over || Intermission) return;
            }
        }
    }

    void UpdateKnockoutMulti(float dt)
    {
        bool noHealth = MatchRules.KoNoHealth, ten = MatchRules.KoTenCount;
        for (int i = 0; i < Fighters.Count; i++)
        {
            var w = Fighters[i];
            if (!w.Alive) continue;
            if ((!noHealth && !ten) || w.HP > 0.01f) { koCount[i] = 0; koT[i] = 0f; w.koHold = false; continue; }
            if (noHealth) { KnockedOut(w, "KO", false); if (Over || Intermission) return; continue; }
            if (w.State != WState.Down) { koCount[i] = 0; koT[i] = 0f; w.koHold = false; continue; }
            w.koHold = true;
            koT[i] += dt;
            if (koT[i] < 1f) continue;
            koT[i] -= 1f;
            koCount[i]++;
            ShowBig(w.displayName + " " + koCount[i], 0.8f);
            Sfx.Count();
            if (koCount[i] >= 10) { KnockedOut(w, "10 COUNT", false); if (Over || Intermission) return; }
        }
    }

    // Một người bị loại khỏi fall (hết máu / đếm 10 / đếm ra ngoài). wholeMatch = loại khỏi cả trận (Eliminate).
    // Còn đúng một người trụ lại thì người đó thắng fall.
    void KnockedOut(Wrestler loser, string reason, bool wholeMatch)
    {
        if (Over || Intermission || loser == null || loser.eliminated) return;
        if (tagMode || tornadoMode) wholeMatch = false;   // Tag / Tornado: bị loại chỉ thua fall này
        int li = Fighters.IndexOf(loser);
        loser.eliminated = true;
        loser.koHold = false;
        if (wholeMatch && li >= 0) outOfMatch[li] = true;
        loser.SetDefeated();
        Debug.Log("[Trận] " + loser.displayName + " bị loại: " + reason + (wholeMatch ? " (khỏi cả trận)" : " (khỏi fall này)"));
        Popup(loser.displayName + " BỊ LOẠI! (" + reason + ")");
        Wrestler last = null; int left = 0, key0 = -2; bool oneTeam = true;
        foreach (var f in Fighters)
        {
            if (f == null || !f.Alive) continue;
            left++; last = f;
            int key = f.team >= 0 ? f.team : 100 + Fighters.IndexOf(f);
            if (key0 == -2) key0 = key; else if (key0 != key) oneTeam = false;
        }
        if (left >= 1 && oneTeam)   // còn đúng một người, hoặc chỉ còn người của một phe (Tornado)
        {
            int inMatch = 0;
            for (int i = 0; i < Fighters.Count; i++) if (!outOfMatch[i]) inMatch++;
            ScoreFall(last, loser, reason, wholeMatch && inMatch <= 1);
        }
    }

    // ----- Fall / điểm -----
    // Một fall kết thúc. wholeMatch = true (Eliminate): kết thúc luôn cả trận.
    public void ScoreFall(Wrestler winner, Wrestler loser, string reason, bool wholeMatch)
    {
        if (Over || Intermission || winner == null || loser == null) return;
        StopPins();
        bool done = wholeMatch;
        int wi = TeamMode ? winner.team : Fighters.IndexOf(winner);
        Debug.Log("[Fall] " + winner.displayName + " thắng fall" + (reason != null ? " (" + reason + ")" : " (đè)") + ", " + loser.displayName + " thua");
        if (!MatchRules.IsNoScore)
        {
            if (wi >= 0) falls[wi]++;
            if (MatchRules.IsFirstFall) done = true;
            else if (MatchRules.IsTwoOfThree && wi >= 0 && falls[wi] >= 2) done = true;
        }
        if (done)
        {
            EndMatch(winner, loser);
            if (reason != null) ShowBig(reason + (PlayerSide(winner) ? " BẠN THẮNG!" : " BẠN THUA!"), 99999f);
            return;
        }
        if (Tune.FallContinue) { ContinueFall(winner, loser, reason); return; }   // u58
        nextFallRoutine = StartCoroutine(NextFall(winner, loser, reason));
    }

    // u36: DQ — đánh trúng đối thủ bằng ghế khi luật DQ bật: người đánh thua fall (Tag / Tornado: cả đội thua fall)
    public void Disqualify(Wrestler cheater, Wrestler victim)
    {
        if (Over || Intermission || cheater == null) return;
        Wrestler winner = victim;
        if (winner == null || winner == cheater || cheater.IsAlly(winner) || !winner.gameObject.activeInHierarchy)
            winner = Fighters.Find(f => f != null && f != cheater && !cheater.IsAlly(f) && f.Alive);
        if (winner == null) return;
        Debug.Log("[DQ] " + cheater.displayName + " dùng ghế đánh " + (victim != null ? victim.displayName : "?") + " -> thua fall");
        ScoreFall(winner, cheater, "DQ!", false);
    }

    // u58: có điểm mà trận chưa xong (2/3 falls, Ironman...): đánh tiếp ngay tại chỗ, giữ nguyên máu / Thăng bằng / Finisher / đồ vật / lồng.
    // Người thua fall nằm lại Tune.FallLieTime giây, Tune.FallNoPin giây đầu không bị đè tiếp; máu dưới Tune.FallMinHp thì lên mức đó.
    void ContinueFall(Wrestler winner, Wrestler loser, string reason)
    {
        int n = fallNo++;
        Time.timeScale = 1f;
        outCount = 0; outT = 0f;
        for (int i = 0; i < MaxFighters; i++) { koCount[i] = 0; koT[i] = 0f; outC[i] = 0; outTt[i] = 0f; }
        winner.FallWon();
        for (int i = 0; i < Fighters.Count; i++)
        {
            var f = Fighters[i];
            if (f == null || f == winner || outOfMatch[i] || f.waiting || !f.gameObject.activeInHierarchy || (f != loser && !f.eliminated)) continue;
            f.eliminated = false;
            f.FallLost(f.HP <= 0.01f);
        }
        popupText.text = "";
        popupTimer = 0f;
        ShowBig((reason != null ? reason + " " : "") + winner.displayName + " THẮNG FALL " + n + "!", 2.6f);
        Sfx.Bell();
        Crowd.Excite();
        Debug.Log("[Fall] Đánh tiếp tại chỗ -> fall " + fallNo);
    }

    IEnumerator NextFall(Wrestler winner, Wrestler loser, string reason)
    {
        Intermission = true;
        Time.timeScale = 1f;
        winner.SetVictory();
        loser.SetDefeated();
        popupText.text = "";
        popupTimer = 0f;
        ShowBig((reason != null ? reason + " " : "") + winner.displayName + " THẮNG FALL " + fallNo + "!", 2.6f);
        Sfx.Bell();
        Crowd.Excite();
        yield return new WaitForSecondsRealtime(2.8f);
        fallNo++;
        nextFallRoutine = null;
        Intermission = false;
        BeginRound("FALL " + fallNo + "!");
    }

    // Hết giờ: Ironman / 2-3 ai nhiều fall hơn thắng, còn lại hoà
    void TimeUp()
    {
        if (Over) return;
        StopPins();
        Wrestler w = null, l = null;
        int bestF = 0; bool tie = false;
        int nSides = TeamMode ? numTeams : Fighters.Count;
        for (int i = 0; i < nSides; i++)
        {
            if (falls[i] > bestF) { bestF = falls[i]; w = TeamMode ? Fighters.Find(f => f.team == i) : Fighters[i]; tie = false; }
            else if (falls[i] == bestF && bestF > 0) tie = true;
        }
        if (tie) w = null;
        if (w != null && !MatchRules.IsNoScore)
        {
            EndMatch(w, l);
            ShowBig("HẾT GIỜ! " + (PlayerSide(w) ? "BẠN THẮNG!" : "BẠN THUA!"), 99999f);
        }
        else EndDraw("HẾT GIỜ! HOÀ");
    }

    void EndDraw(string text)
    {
        Time.timeScale = 1f;
        Over = true;
        foreach (var f in Fighters) if (f != null && f.gameObject.activeInHierarchy) f.SetDefeated();
        ShowBig(text, 99999f);
        popupText.text = "";
        popupTimer = 0f;
        endButtons.SetActive(true);
        Sfx.Bell();
    }

    // ----- Đồng hồ + Pause -----
    void UpdateMatchClock(float dt)
    {
        int limit = MatchRules.TimeLimitSeconds;
        if (!Over && !Intermission && !Paused)
        {
            matchTime += dt;
            if (limit > 0 && matchTime >= limit) TimeUp();
        }
        if (clockText != null)
        {
            float t = limit > 0 ? Mathf.Max(0f, limit - matchTime) : matchTime;
            int secs = limit > 0 ? Mathf.CeilToInt(t) : Mathf.FloorToInt(t);
            clockText.text = (secs / 60) + ":" + (secs % 60).ToString("00");
            clockText.color = Paused ? new Color(1f, 0.85f, 0.2f) : (limit > 0 && t <= 30f ? new Color(1f, 0.35f, 0.3f) : Color.white);
        }
        if (scoreText != null)
        {
            var sb = new System.Text.StringBuilder();
            int nShow = TeamMode ? numTeams : Fighters.Count;   // Tornado / Tag: điểm theo đội
            for (int i = 0; i < nShow; i++) { if (i > 0) sb.Append(" - "); sb.Append(falls[i]); }
            scoreText.text = "FALL " + fallNo + "    " + sb + "    " + MatchRules.ScoreNames[MatchRules.Score];
        }
    }

    public void TogglePause()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);   // tránh Space / Enter bấm lại nút
        if (InCreator || Over || Intermission) return;
        Paused = !Paused;
        Time.timeScale = Paused ? 0f : 1f;
        if (pausePanel != null) pausePanel.SetActive(Paused);
    }

    // Dừng mọi thứ đang chạy của luồng trận (đè, nghỉ giữa fall, pause)
    void StopFlow()
    {
        StopPins();
        if (nextFallRoutine != null) { StopCoroutine(nextFallRoutine); nextFallRoutine = null; }
        Intermission = false;
        if (Paused) { Paused = false; Time.timeScale = 1f; }
        if (pausePanel != null) pausePanel.SetActive(false);
    }

    // ----- Thanh Finisher (màu cam, dưới thanh hồi phục) -----
    void BuildFinBar(RectTransform root, bool left)
    {
        int si = left ? 0 : 1;
        float x = left ? -330f : 330f;
        var bg = UIFactory.MakeImage("FinBar", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x, -108f), new Vector2(560f, 10f), new Color(0f, 0f, 0f, 0.6f));
        bg.raycastTarget = false;
        finImg[si] = UIFactory.MakeImage("Fill", bg.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(1f, 0.55f, 0.1f));
        finImg[si].raycastTarget = false;
        finFill[si] = finImg[si].rectTransform;
    }

    // ----- Thanh Thăng bằng / Defense (màu xanh, dưới thanh Finisher): về 0 thì ngã -----
    void BuildBalBar(RectTransform root, bool left)
    {
        int si = left ? 0 : 1;
        float x = left ? -330f : 330f;
        var bg = UIFactory.MakeImage("BalBar", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x, -121f), new Vector2(560f, 9f), new Color(0f, 0f, 0f, 0.6f));
        bg.raycastTarget = false;
        balImg[si] = UIFactory.MakeImage("Fill", bg.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0.3f, 0.75f, 1f));
        balImg[si].raycastTarget = false;
        balFill[si] = balImg[si].rectTransform;
    }

    void UpdateBal(int si, Wrestler w, bool left)
    {
        if (balFill[si] == null || w == null) return;
        SetRecover(balFill[si], balImg[si], left, w.BalancePct);
        balImg[si].color = w.BalancePct < 0.25f ? new Color(1f, 0.4f, 0.3f) : new Color(0.3f, 0.75f, 1f);
    }

    void UpdateFin(int si, Wrestler w, bool left)
    {
        if (finFill[si] == null || w == null) return;
        SetRecover(finFill[si], finImg[si], left, w.finisherMeter / Wrestler.FinisherMax);
        var baseCol = new Color(1f, 0.55f, 0.1f);
        finImg[si].color = w.FinisherReady ? Color.Lerp(baseCol, new Color(1f, 0.95f, 0.3f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f)) : baseCol;
    }

    void EndMatch(Wrestler winner, Wrestler loser)
    {
        Time.timeScale = 1f;
        Over = true;
        winner.SetVictory();
        foreach (var f in Fighters) if (f != null && f != winner && f.gameObject.activeInHierarchy) f.SetDefeated();
        ShowBig(PlayerSide(winner) ? "BẠN THẮNG!" : "BẠN THUA!", 99999f);
        popupText.text = "";
        popupTimer = 0f;
        endButtons.SetActive(true);
        Sfx.Bell();
        Crowd.Excite();
    }

    public void ResetMatch()
    {
        if (InCreator) return;
        MoveSettings.Load();   // sửa MoveSettings.txt rồi bấm R là có hiệu lực
        StopFlow();
        for (int i = 0; i < falls.Length; i++) { falls[i] = 0; outOfMatch[i] = false; }
        fallNo = 1;
        matchTime = 0f;
        BeginRound("VÀO TRẬN!");
    }

    // Đặt hai đô vật về vị trí đầu (đầu trận hoặc đầu mỗi fall)
    void BeginRound(string banner)
    {
        Over = false;
        outCount = 0; outT = 0f;
        for (int i = 0; i < MaxFighters; i++) { koCount[i] = 0; koT[i] = 0f; outC[i] = 0; outTt[i] = 0f; }
        endButtons.SetActive(false);
        Vector3 pPos = new Vector3(-2f, Wrestler.GroundY, -1.2f);
        Vector3 cPos = new Vector3(2f, Wrestler.GroundY, 1.2f);
        if (tagMode)
        {
            // Tag: trả mỗi vật thể về hồ sơ gốc, mỗi đội 1 người trong đài, đồng đội chờ ở góc đài ngoài apron
            for (int i = 0; i < Fighters.Count; i++)
            {
                var f = Fighters[i];
                f.gameObject.SetActive(true);
                if (tagProfiles[i] != null && f.curProfile != tagProfiles[i]) f.ApplyProfile(tagProfiles[i]);
            }
            // Người đầu tiên của mỗi đội (theo thứ tự Fighters, người chơi luôn đầu) đứng trong đài, gần góc đội mình
            var inRing = new List<Wrestler>();
            int[] waitN = new int[4];
            var seenT = new HashSet<int>();
            for (int i = 0; i < Fighters.Count; i++)
            {
                var f = Fighters[i];
                f.waiting = false;
                if (outOfMatch[i]) { f.gameObject.SetActive(false); continue; }
                f.gameObject.SetActive(true);
                if (!seenT.Contains(f.team))
                {
                    seenT.Add(f.team);
                    Vector2 sg = Wrestler.TeamCornerSign(f.team);
                    Vector3 pos = new Vector3(sg.x * 2f, Wrestler.GroundY, sg.y * 1.2f);
                    f.ResetFor(pos, new Vector3(-pos.x, 0f, -pos.z));
                    inRing.Add(f);
                }
                else
                {
                    int t = Mathf.Clamp(f.team, 0, 3);
                    f.ResetFor(Vector3.zero, Vector3.forward);
                    f.GoWaiting(f.team, waitN[t]++);
                }
            }
            // mục tiêu: người trong đài gần nhất của đội khác (người chờ nhắm sẵn vào đó)
            foreach (var f in Fighters)
            {
                Wrestler near = null; float bd = 1e9f;
                foreach (var g in inRing)
                {
                    if (g == f || f.IsAlly(g)) continue;
                    float d = (g.transform.position - f.transform.position).sqrMagnitude;
                    if (d < bd) { bd = d; near = g; }
                }
                if (near != null) f.opponent = near;
            }
            for (int i = 0; i < lastTagT.Length; i++) lastTagT[i] = -99f;
        }
        else if (Fighters.Count <= 2)
        {
            player.ResetFor(pPos, cPos - pPos);
            cpu.ResetFor(cPos, pPos - cPos);
            player.opponent = cpu; cpu.opponent = player;
        }
        else
        {
            // 3-10 người: đứng quanh thảm, mặt quay vào giữa; người bị loại khỏi cả trận thì ẩn đi
            int nF = Fighters.Count;
            int[] teamN = new int[4], teamTotal = new int[4];
            foreach (var f in Fighters) if (f.team >= 0 && f.team < 4) teamTotal[f.team]++;
            for (int i = 0; i < Fighters.Count; i++)
            {
                var f = Fighters[i];
                if (outOfMatch[i]) { f.gameObject.SetActive(false); continue; }
                f.gameObject.SetActive(true);
                Vector3 sp;
                if (nF <= 4 && !tornadoMode)
                {
                    Vector3[] spots4 = {
                        new Vector3(-2.4f, 0f, -2f), new Vector3(2.4f, 0f, 2f), new Vector3(2.4f, 0f, -2f), new Vector3(-2.4f, 0f, 2f) };
                    sp = spots4[i];
                }
                else if (tornadoMode && f.team >= 0)
                {
                    // Tornado: cùng đội đứng thành hàng ở góc đội mình (hàng vuông góc với đường chéo)
                    Vector2 sg = Wrestler.TeamCornerSign(f.team);
                    int t = Mathf.Clamp(f.team, 0, 3);
                    int k = teamN[t]++;
                    float off = (k - (teamTotal[t] - 1) * 0.5f) * 0.95f;
                    Vector3 perp = new Vector3(sg.x, 0f, -sg.y).normalized;
                    sp = new Vector3(sg.x * 2.5f, 0f, sg.y * 2.5f) + perp * off;
                }
                else
                {
                    // đông người: xếp vòng tròn quanh tâm thảm
                    float ang = (i / (float)nF) * Mathf.PI * 2f + Mathf.PI * 1.25f;
                    sp = new Vector3(Mathf.Cos(ang) * 2.9f, 0f, Mathf.Sin(ang) * 2.9f);
                }
                sp.x = Mathf.Clamp(sp.x, -3.4f, 3.4f);
                sp.z = Mathf.Clamp(sp.z, -3.4f, 3.4f);
                sp.y = Wrestler.GroundY;
                f.ResetFor(sp, new Vector3(-sp.x, 0f, -sp.z));
            }
            // mục tiêu ban đầu: người đứng gần nhất
            foreach (var f in Fighters)
            {
                if (!f.Alive) continue;
                Wrestler near = null; float bd = 1e9f;
                foreach (var g in Fighters)
                {
                    if (g == f || !g.Alive || f.IsAlly(g)) continue;
                    float d = (g.transform.position - f.transform.position).sqrMagnitude;
                    if (d < bd) { bd = d; near = g; }
                }
                if (near != null) { f.opponent = near; Debug.Log("[Mục tiêu] " + f.displayName + " -> " + near.displayName + " (đầu fall)"); }
            }
        }
        ApplyAI();
        PropManager.Spawn();   // u36: đặt lại ghế / bàn ngoài đài mỗi fall
        if (rig != null) rig.Snap();
        ShowBig(banner, 1.5f);
        popupText.text = "";
        popupTimer = 0f;
        Sfx.Bell();
    }
}
