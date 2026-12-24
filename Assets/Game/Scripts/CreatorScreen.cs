using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Màn hình ngoài trận, 3 chế độ:
//  Roster  : danh sách 10 đô vật, chọn một người để xem / sửa
//  Edit    : sửa đô vật (tab Thông tin, Custom, Bộ đòn)
//  Setup   : chuẩn bị trận (tab Luật trận, Chọn đô vật: 1 cột Single hoặc 4 cột = 4 đội)
public class CreatorScreen : MonoBehaviour
{
    public enum Mode { Roster, Edit, Setup }
    WrestlerProfile profile;
    Action onChanged;
    Action onStart;
    Action<WrestlerProfile> onPreview;
    Mode mode = Mode.Roster;
    Text titleText;
    RectTransform rosterPage;
    Text leftBtnText, rightBtnText;
    string pickError;              // lỗi khi bấm VÀO TRẬN (thiếu người / thiếu đội)
    int activeCol;                 // cột (đội) đang nhận người khi bấm tên
    public Mode CurrentMode => mode;
    readonly List<Action> refreshers = new List<Action>();
    InputField nameField;

    public static CreatorScreen Build(Action<WrestlerProfile> onPreview, Action onStart)
    {
        var profile = Roster.Get(Roster.Selected);
        var canvasGO = new GameObject("CreatorUI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        profile.Sanitize();
        var cs = canvasGO.AddComponent<CreatorScreen>();
        cs.profile = profile;
        cs.onPreview = onPreview;
        cs.onChanged = () => onPreview?.Invoke(cs.profile);
        cs.onStart = onStart;
        cs.BuildUI((RectTransform)canvasGO.transform);
        cs.RefreshAll();
        return cs;
    }

    // ----- Tab -----
    static readonly string[] TabNames = { "THÔNG TIN", "ATTIRES", "BỘ ĐÒN", "LUẬT TRẬN", "CHỌN ĐÔ VẬT", "ARENA" };   // u39: ARENA
    RectTransform[] tabs;
    Image[] tabButtons;
    int currentTab;

    RectTransform MakeTab(Transform panel, string name)
    {
        var rt = UIFactory.MakeRect(name, panel, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
        UIFactory.Stretch(rt);
        return rt;
    }

    void SelectTab(int i)
    {
        currentTab = i;
        for (int k = 0; k < tabs.Length; k++)
        {
            tabs[k].gameObject.SetActive(k == i && mode != Mode.Roster);
            tabButtons[k].color = k == i ? new Color(0.85f, 0.6f, 0.1f) : new Color(0.22f, 0.22f, 0.3f);
        }
        UpdateBottomButtons();
        RefreshAll();
    }

    // Đổi chế độ màn hình: Roster / Sửa đô vật / Chuẩn bị trận
    public void SetMode(Mode m)
    {
        mode = m;
        pickError = null;
        if (m == Mode.Edit) profile = Roster.Get(Roster.Selected);
        if (rosterPage != null) rosterPage.gameObject.SetActive(m == Mode.Roster);
        // tab hiện theo chế độ: Sửa = 0,1,2 · Chuẩn bị trận = 3,4
        int slot = 0;
        for (int k = 0; k < tabButtons.Length; k++)
        {
            bool on = (m == Mode.Edit && k <= 2) || (m == Mode.Setup && k >= 3);
            tabButtons[k].gameObject.SetActive(on);
            if (on) { ((RectTransform)tabButtons[k].transform).anchoredPosition = new Vector2(135f + slot * 255f, -150f); slot++; }
        }
        if (titleText != null) titleText.text = m == Mode.Roster ? "ROSTER" : m == Mode.Edit ? "SỬA ĐÔ VẬT" : "VÀO TRẬN";
        SelectTab(m == Mode.Setup ? 3 : 0);
        Preview();
    }

    // Nhân vật xoay giữa màn hình: Roster/Sửa = đô vật đang chọn · Chuẩn bị trận = người bạn điều khiển
    void Preview()
    {
        var p = mode == Mode.Setup ? Roster.Get(Roster.PlayerIdx) : (mode == Mode.Edit ? profile : Roster.Get(Roster.Selected));
        onPreview?.Invoke(p);
    }

    void UpdateBottomButtons()
    {
        if (leftBtnText == null) return;
        leftBtnText.transform.parent.gameObject.SetActive(mode != Mode.Edit);   // u52: bỏ hết nút NGẪU NHIÊN / MẶC ĐỊNH
        if (mode == Mode.Roster) { leftBtnText.text = "SỬA ĐÔ VẬT"; rightBtnText.text = "CHỌN TRẬN >"; }
        else if (mode == Mode.Edit) rightBtnText.text = "XONG";
        else { leftBtnText.text = "< ROSTER"; rightBtnText.text = currentTab == 3 ? "TIẾP >" : "VÀO TRẬN!"; }
    }

    void LeftButton()
    {
        if (mode == Mode.Roster) SetMode(Mode.Edit);
        else if (mode == Mode.Setup) SetMode(Mode.Roster);
    }

    // Enter cũng gọi nút này
    public void RightButton()
    {
        if (mode == Mode.Roster) SetMode(Mode.Setup);
        else if (mode == Mode.Edit)
        {
            profile.Sanitize();
            Roster.Save();
            SetMode(Mode.Roster);
        }
        else if (currentTab == 3) SelectTab(4);
        else
        {
            pickError = Roster.Validate(MatchRules.Team != 0);
            if (pickError != null) { RefreshAll(); return; }
            Roster.Save();
            onStart?.Invoke();
        }
    }

    RectTransform uiRoot;      // u37: canvas gốc (hộp giải thích luật nằm ngoài panel trái)
    GameObject rulesHelpBox;
    void LateUpdate()
    {
        // u40: bảng RGB chỉ hiện ở tab ATTIRES, khi đang chọn một màu
        if (rgbPanel != null)
        {
            bool on = PreviewStill && selGet != null && selRow != null && selRow.activeInHierarchy;
            if (rgbPanel.activeSelf != on) rgbPanel.SetActive(on);
        }
        // u37: hộp giải thích luật chỉ hiện khi đang mở tab LUẬT TRẬN
        if (rulesHelpBox != null && tabs != null && tabs.Length > 3 && tabs[3] != null)
        {
            bool on = tabs[3].gameObject.activeInHierarchy;
            if (rulesHelpBox.activeSelf != on) rulesHelpBox.SetActive(on);
        }
    }

    void BuildUI(RectTransform root)
    {
        uiRoot = root;
        var panelImg = UIFactory.MakeImage("Panel", root, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1040f, 0f), new Color(0.03f, 0.03f, 0.06f, 0.88f));
        var panel = panelImg.rectTransform;
        panel.anchorMin = new Vector2(0f, 0f);
        panel.anchorMax = new Vector2(0f, 1f);
        panel.sizeDelta = new Vector2(1040f, 0f);

        titleText = UIFactory.MakeText(panel, "ROSTER", 56, new Vector2(0f, 1f), new Vector2(250f, -60f), new Vector2(460f, 80f), new Color(1f, 0.85f, 0.2f));

        // Ô tick bật / tắt AI của đối thủ
        var aiBtn = UIFactory.MakeButton(panel, "", new Vector2(0f, 1f), new Vector2(640f, -60f), new Vector2(270f, 66f), new Color(0.2f, 0.2f, 0.28f), 26, () =>
        {
            MatchManager.CpuAI = !MatchManager.CpuAI;
            RefreshAll();
        });
        var aiImg = aiBtn.GetComponent<Image>();
        var aiTxt = aiBtn.GetComponentInChildren<Text>();
        refreshers.Add(() =>
        {
            bool on = MatchManager.CpuAI;
            aiTxt.text = (on ? "[X]" : "[  ]") + "  AI đối thủ";
            aiImg.color = on ? new Color(0.15f, 0.55f, 0.25f) : new Color(0.35f, 0.2f, 0.2f);
        });

        // ----- Thanh tab -----
        tabs = new RectTransform[TabNames.Length];
        tabButtons = new Image[TabNames.Length];
        for (int i = 0; i < TabNames.Length; i++)
        {
            int k = i;
            var b = UIFactory.MakeButton(panel, TabNames[i], new Vector2(0f, 1f), new Vector2(135f + i * 255f, -150f), new Vector2(245f, 76f), new Color(0.22f, 0.22f, 0.3f), 30, () => SelectTab(k));
            tabButtons[i] = b.GetComponent<Image>();
            tabs[i] = MakeTab(panel, "Tab" + i);
        }

        BuildInfoTab(tabs[0]);
        BuildCustomTab(tabs[1]);
        BuildMovesetTab(tabs[2]);
        BuildRulesTab(tabs[3]);
        BuildPickTab(tabs[4]);
        BuildArenaTab(tabs[5]);   // u39
        BuildRgbPanel(root);      // u40: RGB + HEX dưới nhân vật (tab ATTIRES)
        rosterPage = MakeTab(panel, "RosterPage");
        BuildRosterPage(rosterPage);

        // ----- Nút dưới cùng (chữ + việc làm đổi theo chế độ) -----
        var lb = UIFactory.MakeButton(panel, "", new Vector2(0f, 0f), new Vector2(250f, 75f), new Vector2(380f, 100f), new Color(0.3f, 0.3f, 0.4f), 36, LeftButton);
        leftBtnText = lb.GetComponentInChildren<Text>();
        var rb = UIFactory.MakeButton(panel, "", new Vector2(0f, 0f), new Vector2(760f, 75f), new Vector2(460f, 110f), new Color(0.15f, 0.65f, 0.25f), 48, RightButton);
        rightBtnText = rb.GetComponentInChildren<Text>();
        SetMode(Mode.Roster);
    }

    // ===== Trang Roster: 10 đô vật (2 cột x 5 hàng). Bấm để chọn, SỬA ĐÔ VẬT để sửa người đang chọn =====
    void BuildRosterPage(Transform t)
    {
        UIFactory.MakeText(t, "Chọn một đô vật để xem / sửa", 28, new Vector2(0f, 1f), new Vector2(520f, -150f), new Vector2(980f, 44f), new Color(0.8f, 0.8f, 0.85f));
        for (int i = 0; i < Roster.Size; i++)
        {
            int k = i;
            float x = 145f + (i / 5) * 250f;   // u49: 20 đô vật = 4 cột x 5 hàng
            float y = -240f - (i % 5) * 112f;
            var b = UIFactory.MakeButton(t, "", new Vector2(0f, 1f), new Vector2(x, y), new Vector2(240f, 100f), new Color(0.2f, 0.2f, 0.28f), 26, () =>
            {
                Roster.Selected = k;
                Roster.Save();
                Preview();
                RefreshAll();
            });
            var img = b.GetComponent<Image>();
            var txt = b.GetComponentInChildren<Text>();
            txt.rectTransform.anchoredPosition = new Vector2(0f, 14f);
            var sub = UIFactory.MakeText(b.transform, "", 15, new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(234f, 30f), new Color(0.85f, 0.85f, 0.9f));
            refreshers.Add(() =>
            {
                var p = Roster.Get(k);
                txt.text = (k + 1) + ". " + p.name;
                sub.text = "SM " + p.strength + " · TĐ " + p.speed + " · SB " + p.stamina + " · KN " + p.skill;
                img.color = Roster.Selected == k ? new Color(0.85f, 0.6f, 0.1f) : new Color(0.2f, 0.2f, 0.28f);
            });
        }
        var info = UIFactory.MakeText(t, "", 26, new Vector2(0f, 1f), new Vector2(520f, -820f), new Vector2(980f, 40f), new Color(1f, 0.85f, 0.2f));
        refreshers.Add(() =>
        {
            var p = Roster.Get(Roster.Selected);
            info.text = "Đòn tủ: " + MoveDef.All[WrestlerProfile.Wrap(p.finisherMove, MoveDef.All.Length)].name + "   ·   Big: " + MoveDef.AllBig[p.bigAttack].name + "   ·   Chạy: " + MoveDef.AllRunning[p.runningAttack].name;
        });
    }

    // ===== Tab 5: Chọn đô vật vào trận. Single = 1 cột (tất cả đánh nhau) · Tornado / Tag = 4 cột = 4 đội =====
    void BuildPickTab(Transform t)
    {
        var gold = new Color(1f, 0.85f, 0.2f);
        var head = UIFactory.MakeText(t, "", 22, new Vector2(0f, 1f), new Vector2(520f, -242f), new Vector2(980f, 50f), gold);
        head.horizontalOverflow = HorizontalWrapMode.Wrap;
        refreshers.Add(() =>
        {
            head.text = MatchRules.Team == 0
                ? "SINGLE: bấm tên để thêm / bỏ (2-" + Roster.MaxInMatch + " người), tất cả đánh nhau"
                : MatchRules.TeamNames[MatchRules.Team].ToUpper() + ": bấm tên ĐỘI để chọn cột, rồi bấm tên đô vật để thêm / bỏ. Đội trống = không có đội đó";
        });

        // u49: 20 nút tên (4 hàng x 5)
        for (int i = 0; i < Roster.Size; i++)
        {
            int k = i;
            float x = 115f + (i % 5) * 200f;
            float y = -292f - (i / 5) * 40f;
            var b = UIFactory.MakeButton(t, "", new Vector2(0f, 1f), new Vector2(x, y), new Vector2(190f, 36f), new Color(0.2f, 0.2f, 0.28f), 18, () =>
            {
                pickError = Roster.Toggle(k, MatchRules.Team == 0 ? 0 : activeCol);
                Preview();
                RefreshAll();
            });
            var img = b.GetComponent<Image>();
            var txt = b.GetComponentInChildren<Text>();
            refreshers.Add(() =>
            {
                int c = Roster.ColOf(k);
                txt.text = (k + 1) + ". " + Roster.Get(k).name;   // u49: có số thứ tự (nhiều người tên "Player")
                img.color = c < 0 ? new Color(0.2f, 0.2f, 0.28f) : (MatchRules.Team == 0 ? new Color(0.85f, 0.6f, 0.1f) : Roster.TeamColors[c]);
            });
        }

        // Single: 1 cột rộng
        var single = UIFactory.MakeRect("SingleCol", t, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
        UIFactory.Stretch(single);
        var sh = UIFactory.MakeImage("Head", single, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(520f, -472f), new Vector2(900f, 50f), new Color(0.85f, 0.6f, 0.1f));
        sh.raycastTarget = false;
        UIFactory.MakeText(sh.transform, "ĐẤU TỰ DO", 28, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 50f), Color.white);
        for (int s = 0; s < Roster.MaxInMatch; s++) PickChip(single, -1, s, s < 5 ? 295f : 745f, -528f - (s % 5) * 50f, 440f, 44f);

        // Tornado / Tag: 4 cột
        var teams = UIFactory.MakeRect("TeamCols", t, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
        UIFactory.Stretch(teams);
        for (int c = 0; c < Roster.Columns; c++)
        {
            int col = c;
            float x = 137f + c * 245f;
            var hb = UIFactory.MakeButton(teams, Roster.TeamNames[c], new Vector2(0f, 1f), new Vector2(x, -472f), new Vector2(235f, 50f), Roster.TeamColors[c], 28, () =>
            {
                activeCol = col;
                RefreshAll();
            });
            var himg = hb.GetComponent<Image>();
            var htxt = hb.GetComponentInChildren<Text>();
            refreshers.Add(() =>
            {
                bool act = activeCol == col;
                himg.color = act ? Roster.TeamColors[col] : Roster.TeamColors[col] * 0.45f + new Color(0f, 0f, 0f, 0.55f);
                htxt.text = (act ? "> " : "") + Roster.TeamNames[col] + (act ? " <" : "");
            });
            for (int s = 0; s < Roster.MaxInMatch; s++) PickChip(teams, col, s, x, -522f - s * 43f, 235f, 39f);
        }
        refreshers.Add(() =>
        {
            bool team = MatchRules.Team != 0;
            single.gameObject.SetActive(!team);
            teams.gameObject.SetActive(team);
        });

        var status = UIFactory.MakeText(t, "", 20, new Vector2(0f, 1f), new Vector2(520f, -412f), new Vector2(980f, 64f), Color.white);
        status.horizontalOverflow = HorizontalWrapMode.Wrap;
        status.supportRichText = true;
        refreshers.Add(() =>
        {
            string s = "Đã chọn " + Roster.Picks.Count + " / " + Roster.MaxInMatch + "  ·  Bạn điều khiển: "
                + (Roster.Picks.Count > 0 ? "<color=#FFD54A>" + Roster.Get(Roster.PlayerIdx).name + "</color>" : "-")
                + "  ·  bấm tên trong cột = chọn người bạn điều khiển (*), X = bỏ";
            if (pickError != null) s += "\n<color=#FF6A5A>(!) " + pickError + "</color>";
            else if (MatchRules.Team != 0) s += "\n" + (MatchRules.Team == 1 ? "Tornado: mọi người cùng trong đài, đồng đội không đánh nhau" : "Tag: mỗi đội 1 người trong đài, còn lại chờ ở góc đài đội mình (X ở góc = đổi người)");
            status.text = s;
        });
    }

    // Một ô tên trong cột: col = -1 là cột Single (mọi người đã chọn), slot = thứ tự trong cột
    void PickChip(Transform parent, int col, int slot, float x, float y, float w, float h)
    {
        var b = UIFactory.MakeButton(parent, "", new Vector2(0f, 1f), new Vector2(x - 24f, y), new Vector2(w - 50f, h), new Color(0.25f, 0.25f, 0.35f), 20, null);
        var img = b.GetComponent<Image>();
        var txt = b.GetComponentInChildren<Text>();
        var xb = UIFactory.MakeButton(parent, "X", new Vector2(0f, 1f), new Vector2(x + w * 0.5f - 22f, y), new Vector2(44f, h), new Color(0.6f, 0.18f, 0.18f), 22, null);
        int idx = -1;
        b.onClick.AddListener(() => { if (idx < 0) return; Roster.SetPlayer(idx); pickError = null; Preview(); RefreshAll(); });
        xb.onClick.AddListener(() => { if (idx < 0) return; Roster.Toggle(idx, 0); pickError = null; Preview(); RefreshAll(); });
        refreshers.Add(() =>
        {
            idx = -1;
            int n = 0;
            foreach (var p in Roster.Picks)
            {
                if (col >= 0 && p.col != col) continue;
                if (n == slot) { idx = p.idx; break; }
                n++;
            }
            bool on = idx >= 0;
            b.gameObject.SetActive(on);
            xb.gameObject.SetActive(on);
            if (!on) return;
            bool me = idx == Roster.PlayerIdx;
            txt.text = (me ? "* " : "") + Roster.Get(idx).name + (me ? " (BẠN)" : "");
            img.color = me ? new Color(0.85f, 0.6f, 0.1f) : new Color(0.25f, 0.25f, 0.35f);
        });
    }

    // ===== Tab 1: Thông tin (tên + chỉ số) =====
    void BuildInfoTab(Transform t)
    {
        const float cx = 290f;   // cột giữa (rộng 460)
        Label(t, "Tên đô vật", cx, -250f);
        nameField = MakeNameField(t, cx + 230f, -300f);

        UIFactory.MakeText(t, "Mỗi chỉ số nhập số 50 - 100", 26, new Vector2(0f, 1f), new Vector2(cx + 230f, -400f), new Vector2(600f, 44f), new Color(1f, 0.85f, 0.2f));

        float y = -460f;
        StatRow(t, "Sức mạnh", "đòn đau hơn · máu = 100 + 2 x Sức mạnh", cx, y, () => profile.strength, v => profile.strength = v); y -= 110f;
        StatRow(t, "Tốc độ", "di chuyển, ra đòn nhanh", cx, y, () => profile.speed, v => profile.speed = v); y -= 110f;
        StatRow(t, "Sức bền", "hồi máu khi gần chết, dễ thoát đè", cx, y, () => profile.stamina, v => profile.stamina = v); y -= 110f;
        StatRow(t, "Kỹ thuật", "vùng counter (đỏ) rộng hơn", cx, y, () => profile.skill, v => profile.skill = v);
    }

    // ===== Tab 2: ATTIRES (u40, thay tab Custom) =====
    // Trên: hàng VÙNG (Đầu, Cơ thể, Thân trên, Tay, Thân dưới, Chân).
    // Trái (panel): các mục chi tiết của vùng, mỗi mục < hộp >; dòng MÀU bấm vào để chọn.
    // Phải (ngoài panel): nhân vật đứng im (không xoay) + 3 thanh R / G / B (0-255) + ô HEX cho màu đang chọn.
    static readonly string[] ZoneNames = { "HEAD", "SKIN", "UPPER BODY", "ARMS", "LOWER BODY", "LEGS" };   // u45: tên tiếng Anh
    static readonly bool[] ZoneReady = { true, true, true, true, true, true };
    RectTransform[] zonePages;
    Image[] zoneBtns;
    int curZone;
    float headRebuildT = -1f;   // kéo thanh (mặt già / RGB): ngừng kéo một lúc thì dựng lại nhân vật (tô lại màu)
    bool NewHeadOn => profile.gender == 0 && CharacterHead.Available;
    bool PantsOn => profile.gender == 0 && CharacterPants.Available;

    // Màu đang chọn để sửa bằng RGB / HEX (bên phải)
    string selColorId, selColorName;
    Func<string> selGet;
    Action<string> selSet;
    GameObject selRow;   // dòng màu đang chọn (ẩn đi thì ẩn luôn bảng RGB)

    // Nhân vật xem trước đứng im khi đang ở tab ATTIRES (MatchManager đọc)
    public bool PreviewStill => mode == Mode.Edit && currentTab == 1;

    void ShowZone(int z)
    {
        curZone = z;
        for (int i = 0; i < zonePages.Length; i++)
        {
            zonePages[i].gameObject.SetActive(i == z);
            zoneBtns[i].color = i == z ? new Color(0.25f, 0.5f, 0.85f) : ZoneReady[i] ? new Color(0.2f, 0.2f, 0.28f) : new Color(0.14f, 0.14f, 0.17f);
        }
        selColorId = null; selGet = null; selSet = null; selColorName = null; selRow = null;
        RefreshAll();
        SelectFirstDot(z);   // u45
        RefreshAll();
    }

    void BuildCustomTab(Transform tab)
    {
        zonePages = new RectTransform[ZoneNames.Length];
        zoneBtns = new Image[ZoneNames.Length];
        for (int i = 0; i < ZoneNames.Length; i++)
        {
            int k = i;
            zoneBtns[i] = UIFactory.MakeButton(tab, ZoneNames[i], new Vector2(0f, 1f), new Vector2(118f + i * 161f, -240f), new Vector2(155f, 54f), new Color(0.2f, 0.2f, 0.28f), 24, () => ShowZone(k)).GetComponent<Image>();
            zonePages[i] = MakeTab(tab, "Zone" + i);
        }
        BuildZoneHead(zonePages[0]);
        BuildZoneBody(zonePages[1]);
        BuildZoneLower(zonePages[4]);
        BuildZoneWear(zonePages[2], 2);   // u49: áo
        BuildZoneWear(zonePages[5], 5);   // u49: giày
        BuildZoneAccArms(zonePages[3]);   // u52: phụ kiện tay
        BuildZoneAccLegs(zonePages[5]);   // u52: phụ kiện chân
        ShowZone(0);
    }

    // ===== u45 (20/12): mỗi mục 1 dòng "Tên  < lựa chọn >  ●": chấm màu bên phải, bấm chấm = chọn màu để sửa bằng RGB / HEX.
    // Không còn dòng màu / mã HEX bên trái. Mục không có màu hoặc đang chọn "Không / None" thì không hiện chấm.
    class Dot { public string id, name; public Func<string> get; public Action<string> set; public Func<bool> show; }
    static Dot D(string id, string name, Func<string> get, Action<string> set, Func<bool> show = null) => new Dot { id = id, name = name, get = get, set = set, show = show };
    readonly Dictionary<int, List<(Dot dot, GameObject go)>> zoneDots = new Dictionary<int, List<(Dot, GameObject)>>();

    // chọn chấm màu đầu tiên đang hiện của vùng (đổi vùng, hoặc chấm đang chọn bị ẩn)
    void SelectFirstDot(int zone)
    {
        selColorId = null; selGet = null; selSet = null; selColorName = null; selRow = null;
        if (!zoneDots.TryGetValue(zone, out var l)) return;
        foreach (var (dot, go) in l)
            if (go != null && go.activeInHierarchy) { SelectDot(dot, go); return; }
    }
    void SelectDot(Dot d, GameObject go) { selColorId = d.id; selColorName = d.name; selGet = d.get; selSet = d.set; selRow = go; }

    void ItemRow(Transform parent, int zone, string label, float x, float y, Func<string> getText, Action<int> change, params Dot[] dots)
    {
        UIFactory.MakeText(parent, label, 22, new Vector2(0f, 1f), new Vector2(x + 85f, y), new Vector2(170f, 40f), new Color(0.8f, 0.8f, 0.85f), TextAnchor.MiddleLeft);
        UIFactory.MakeButton(parent, "<", new Vector2(0f, 1f), new Vector2(x + 196f, y), new Vector2(40f, 50f), new Color(0.25f, 0.25f, 0.35f), 28, () => { change(-1); Changed(); });
        UIFactory.MakeButton(parent, ">", new Vector2(0f, 1f), new Vector2(x + 384f, y), new Vector2(40f, 50f), new Color(0.25f, 0.25f, 0.35f), 28, () => { change(1); Changed(); });
        var box = UIFactory.MakeImage("Value", parent, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x + 290f, y), new Vector2(144f, 50f), new Color(1f, 1f, 1f, 0.08f));
        box.raycastTarget = false;
        var txt = UIFactory.MakeText(box.transform, "", 20, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 48f), Color.white);
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        refreshers.Add(() => txt.text = getText());
        // chấm màu: 1 chấm to, 2-3 chấm nhỏ hơn
        float size = dots.Length <= 1 ? 34f : dots.Length == 2 ? 28f : 22f, gap = size + 4f;
        if (!zoneDots.ContainsKey(zone)) zoneDots[zone] = new List<(Dot, GameObject)>();
        var rowDots = new List<RectTransform>();
        for (int i = 0; i < dots.Length; i++)
        {
            var d = dots[i];
            var holder = UIFactory.MakeRect("Dot_" + d.id, parent, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x + 424f + size * 0.5f + i * gap, y), new Vector2(size + 6f, size + 6f));
            var go = holder.gameObject;
            var ring = UIFactory.MakeImage("Ring", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size + 6f, size + 6f), new Color(1f, 0.75f, 0.1f), Gfx.Circle());
            ring.raycastTarget = false;
            var sw = UIFactory.MakeImage("Swatch", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size), Color.white, Gfx.Circle());
            var btn = sw.gameObject.AddComponent<Button>();
            btn.targetGraphic = sw;
            btn.onClick.AddListener(() => { SelectDot(d, go); RefreshAll(); });
            zoneDots[zone].Add((d, go));
            refreshers.Add(() =>
            {
                bool on = d.show == null || d.show();
                if (go.activeSelf != on) go.SetActive(on);
                sw.color = CharacterHead.Hex(d.get(), Color.white);
                ring.enabled = selColorId == d.id;
            });
            rowDots.Add(holder);
        }
        // u50: chấm nào ẩn thì các chấm sau dồn sang trái (Lightning chỉ dùng màu 1 và 3)
        if (rowDots.Count > 1) refreshers.Add(() =>
        {
            int k = 0;
            foreach (var h in rowDots) if (h.gameObject.activeSelf) h.anchoredPosition = new Vector2(x + 424f + size * 0.5f + k++ * gap, y);
        });
    }

    // ---- HEAD: nam = bộ phận đầu mới (u38); nữ / chưa có asset = kiểu tóc + màu tóc cũ ----
    void BuildZoneHead(Transform t)
    {
        const float ax = 40f, bx = 540f, st = 66f;
        var male = MakeTab(t, "HeadMale");
        var old = MakeTab(t, "HeadOld");
        float y = -310f;
        ItemRow(male, 0, "Hair", ax, y, () => CharacterHead.HairNames[profile.hair2], d => profile.hair2 = WrestlerProfile.Wrap(profile.hair2 + d, CharacterHead.HairNames.Length),
            D("h.hair", "Hair", () => profile.hairHex, v => profile.hairHex = v, () => profile.hair2 > 0),
            D("h.tip", "Hair tip", () => profile.hairTipHex, v => profile.hairTipHex = v, () => CharacterHead.HairHasTip(profile.hair2))); y -= st;
        ItemRow(male, 0, "Tail", ax, y, () => CharacterHead.TailNames[profile.tail], d => profile.tail = WrestlerProfile.Wrap(profile.tail + d, CharacterHead.TailNames.Length)); y -= st;
        ItemRow(male, 0, "Beard", ax, y, () => CharacterHead.BeardNames[profile.beard], d => profile.beard = WrestlerProfile.Wrap(profile.beard + d, CharacterHead.BeardNames.Length),
            D("h.beard", "Beard", () => profile.beardHex, v => profile.beardHex = v, () => profile.beard > 0)); y -= st;
        ItemRow(male, 0, "Eyes", ax, y, () => CharacterHead.EyeNames[profile.eyeType], d => profile.eyeType = WrestlerProfile.Wrap(profile.eyeType + d, CharacterHead.EyeNames.Length),
            D("h.iris", "Iris", () => profile.irisHex, v => profile.irisHex = v, () => CharacterHead.EyeNames[profile.eyeType] != "None"));

        y = -310f;
        // u51: face paint gộp vào danh sách mặt nạ ("Paint - ..."). Mask 1 = lớp trong, Mask 2 = lớp ngoài.
        ItemRow(male, 0, "Mask 1", bx, y, () => CharacterHead.MaskNames[profile.mask1], d => profile.SetMask(1, profile.mask1 + d),
            D("m1.main", "Mask 1 - color 1", () => profile.mask1Main, v => profile.mask1Main = v, () => CharacterHead.MaskUses(profile.mask1, 0)),
            D("m1.trim", "Mask 1 - color 2", () => profile.mask1Trim, v => profile.mask1Trim = v, () => CharacterHead.MaskUses(profile.mask1, 1)),
            D("m1.detail", "Mask 1 - color 3", () => profile.mask1Detail, v => profile.mask1Detail = v, () => CharacterHead.MaskUses(profile.mask1, 2)),
            D("m1.c4", "Mask 1 - color 4", () => profile.mask1Color4, v => profile.mask1Color4 = v, () => CharacterHead.MaskUses(profile.mask1, 3))); y -= st;
        ItemRow(male, 0, "Mask 2", bx, y, () => CharacterHead.MaskNames[profile.mask2], d => profile.SetMask(2, profile.mask2 + d),
            D("m2.main", "Mask 2 - color 1", () => profile.mask2Main, v => profile.mask2Main = v, () => CharacterHead.MaskUses(profile.mask2, 0)),
            D("m2.trim", "Mask 2 - color 2", () => profile.mask2Trim, v => profile.mask2Trim = v, () => CharacterHead.MaskUses(profile.mask2, 1)),
            D("m2.detail", "Mask 2 - color 3", () => profile.mask2Detail, v => profile.mask2Detail = v, () => CharacterHead.MaskUses(profile.mask2, 2)),
            D("m2.c4", "Mask 2 - color 4", () => profile.mask2Color4, v => profile.mask2Color4 = v, () => CharacterHead.MaskUses(profile.mask2, 3)));

        for (int s = CharacterWear.SHead; s <= CharacterWear.SMouth; s++) { y -= st; UpperRow(male, s, bx, y); }   // u53: phụ kiện đầu

        // nữ / chưa có bộ phận đầu: kiểu cũ (màu tóc chọn sẵn)
        y = -310f;
        ItemRow(old, 0, "Hair", ax, y, () => CharacterModel.HairNames[profile.hairStyle], d => profile.hairStyle = WrestlerProfile.Wrap(profile.hairStyle + d, CharacterModel.HairNames.Length)); y -= st;
        ItemRow(old, 0, "Hair color", ax, y, () => WrestlerProfile.HairNames[profile.hair], d => profile.hair = WrestlerProfile.Wrap(profile.hair + d, WrestlerProfile.Hairs.Length));

        var maleGo = male.gameObject; var oldGo = old.gameObject;
        refreshers.Add(() =>
        {
            bool on = NewHeadOn;
            if (maleGo.activeSelf != on) maleGo.SetActive(on);
            if (oldGo.activeSelf == on) oldGo.SetActive(!on);
        });
    }

    // ---- SKIN: giới tính, màu da, mặt già (u45 chuyển từ HEAD) + 3 trục dáng người (u44) ----
    void BuildZoneBody(Transform t)
    {
        const float ax = 40f, bx = 540f, st = 66f;
        float y = -310f;
        ItemRow(t, 1, "Gender", ax, y, () => CharacterModel.GenderNames[profile.gender], d => profile.gender = WrestlerProfile.Wrap(profile.gender + d, 2)); y -= st;
        ItemRow(t, 1, "Skin tone", ax, y, () => WrestlerProfile.SkinNames[profile.skin], d => profile.skin = WrestlerProfile.Wrap(profile.skin + d, WrestlerProfile.Skins.Length)); y -= st;
        var aged = MakeTab(t, "Aged");
        HeadSlider(aged, "Age", ax, y, () => profile.faceAged, v => profile.faceAged = v);
        // u54: hình xăm
        ItemRow(aged, 1, "Chest tattoo", ax, y - 100f, () => CharacterHead.ChestTattoos[profile.tattooChest], d => profile.tattooChest = WrestlerProfile.Wrap(profile.tattooChest + d, CharacterHead.ChestTattoos.Length),
            D("t.chest", "Chest tattoo", () => profile.tattooChestHex, v => profile.tattooChestHex = v, () => profile.tattooChest > 0));
        var agedGo = aged.gameObject;
        refreshers.Add(() => { bool on = NewHeadOn; if (agedGo.activeSelf != on) agedGo.SetActive(on); });

        UIFactory.MakeText(t, "BODY SHAPE", 26, new Vector2(0f, 1f), new Vector2(bx + 230f, -310f), new Vector2(460f, 40f), new Color(1f, 0.85f, 0.2f));
        // Chiều cao: 5 nấc như cũ (đổi nấc = dựng lại nhân vật)
        ShapeSlider(t, "Height", bx, -376f, () => profile.height, v =>
        {
            int h = Mathf.Clamp(Mathf.RoundToInt(v), 0, WrestlerProfile.HeightScale.Length - 1);
            if (h != profile.height) { profile.height = h; Changed(); }
        }, 0f, WrestlerProfile.HeightScale.Length - 1, true, () => WrestlerProfile.HeightNames[profile.height]);
        // Cân nặng -1..1 (vạch giữa = bình thường); Cơ bắp 0..1. Kéo = chỉ đặt lại blendshape (thấy ngay)
        ShapeSlider(t, "Weight", bx, -456f, () => profile.weight, v => profile.weight = v, -1f, 1f, false, () => profile.weight.ToString("+0.00;-0.00;0.00"), true);
        UIFactory.MakeText(t, "Thin               Normal               Fat", 18, new Vector2(0f, 1f), new Vector2(bx + 300f, -486f), new Vector2(300f, 24f), new Color(0.7f, 0.7f, 0.75f));
        ShapeSlider(t, "Muscle", bx, -546f, () => profile.muscle, v => profile.muscle = v);
        var note = UIFactory.MakeText(t, "", 22, new Vector2(0f, 1f), new Vector2(bx + 230f, -606f), new Vector2(460f, 30f), new Color(1f, 0.6f, 0.4f));
        refreshers.Add(() => note.text = profile.gender != 0 ? "Female: only Height works for now" : "");
    }

    // ---- LOWER BODY: quần rời (nam, u40) + màu chính / chất liệu / 2 hoạ tiết (u41); không mặc quần rời = màu quần vẽ trên da (cũ) ----
    void BuildZoneLower(Transform t)
    {
        const float ax = 40f, st = 66f;
        var pantsBox = MakeTab(t, "Pants");
        var trunksBox = MakeTab(t, "Trunks");
        float y = -310f;
        ItemRow(pantsBox, 4, "Pants", ax, y, () => CharacterPants.Names[profile.pants], d => profile.pants = WrestlerProfile.Wrap(profile.pants + d, CharacterPants.Names.Length),
            D("p.main", "Pants", () => profile.pantsMain, v => profile.pantsMain = v, () => profile.pants > 0)); y -= st;
        ItemRow(trunksBox, 4, "Trunks (painted)", ax, y, () => WrestlerProfile.OutfitNames[profile.trunks], d => profile.trunks = WrestlerProfile.Wrap(profile.trunks + d, WrestlerProfile.Outfit.Length));
        var more = MakeTab(pantsBox, "PantsMore");
        ItemRow(more, 4, "Material", ax, y, () => profile.pantsMat, d => profile.pantsMat = CharacterPants.Step(CharacterPants.MatNames, profile.pantsMat, d)); y -= st;
        ItemRow(more, 4, "Pattern 1", ax, y, () => profile.pantsPat1, d => profile.pantsPat1 = CharacterPants.Step(CharacterPants.PatNames, profile.pantsPat1, d),
            D("p.pat1", "Pattern 1", () => profile.pantsPat1Hex, v => profile.pantsPat1Hex = v, () => profile.pantsPat1 != CharacterPants.PatNone)); y -= st;
        ItemRow(more, 4, "Pattern 2", ax, y, () => profile.pantsPat2, d => profile.pantsPat2 = CharacterPants.Step(CharacterPants.PatNames, profile.pantsPat2, d),
            D("p.pat2", "Pattern 2", () => profile.pantsPat2Hex, v => profile.pantsPat2Hex = v, () => profile.pantsPat2 != CharacterPants.PatNone));
        var note = UIFactory.MakeText(t, "", 24, new Vector2(0f, 1f), new Vector2(520f, -880f), new Vector2(960f, 40f), new Color(1f, 0.6f, 0.4f));

        var pg = pantsBox.gameObject; var mg = more.gameObject; var tg = trunksBox.gameObject;
        refreshers.Add(() =>
        {
            bool pOn = PantsOn;
            if (pg.activeSelf != pOn) pg.SetActive(pOn);
            bool cOn = pOn && profile.pants > 0;
            if (mg.activeSelf != cOn) mg.SetActive(cOn);
            bool tOn = !pOn;   // u46: nam luôn mặc quần rời (ô 0 = quần xì xám mặc định); quần vẽ trên da chỉ còn cho nữ
            if (tg.activeSelf != tOn) tg.SetActive(tOn);
            note.text = profile.gender != 0 ? "Pants: male only for now" : !CharacterPants.Available ? "Missing pants (Resources/Characters/Pants)" : "";
        });
    }

    // ---- u49: UPPER BODY = áo, FEET = giày (nam; chỉ màu chính) ----
    void BuildZoneWear(Transform t, int zone)
    {
        const float ax = 40f;
        bool tops = zone == 2;
        if (tops)
        {
            // u53: phụ kiện thân trên (chỉ nam)
            var box = MakeTab(t, "UpperAcc");
            for (int s = CharacterWear.SArmor; s <= CharacterWear.SBack; s++) UpperRow(box, s, ax, -376f - s * 66f);
            var bg = box.gameObject;
            refreshers.Add(() => { bool on = profile.gender == 0; if (bg.activeSelf != on) bg.SetActive(on); });
        }
        if (tops)
            ItemRow(t, zone, "Top", ax, -310f, () => CharacterWear.TopNames[profile.top], d => profile.top = WrestlerProfile.Wrap(profile.top + d, CharacterWear.TopNames.Length),
                D("w.top", "Top", () => profile.topHex, v => profile.topHex = v, () => profile.top > 0));
        if (tops)   // u56: hoạ tiết áo
        {
            // u57: 3 ô, ô sau tô chồng lên ô trước
            ItemRow(t, zone, "Pattern 1", 540f, -310f, () => CharacterWear.TopPatName(profile.topPat), d => profile.topPat = CharacterPants.Step(CharacterWear.TopPats, profile.topPat, d),
                D("w.toppat", "Pattern 1", () => profile.topPatHex, v => profile.topPatHex = v, () => profile.top > 0 && profile.topPat != "None"));
            ItemRow(t, zone, "Pattern 2", 540f, -376f, () => CharacterWear.TopPatName(profile.topPat2), d => profile.topPat2 = CharacterPants.Step(CharacterWear.TopPats, profile.topPat2, d),
                D("w.toppat2", "Pattern 2", () => profile.topPat2Hex, v => profile.topPat2Hex = v, () => profile.top > 0 && profile.topPat2 != "None"));
            ItemRow(t, zone, "Pattern 3", 540f, -442f, () => CharacterWear.TopPatName(profile.topPat3), d => profile.topPat3 = CharacterPants.Step(CharacterWear.TopPats, profile.topPat3, d),
                D("w.toppat3", "Pattern 3", () => profile.topPat3Hex, v => profile.topPat3Hex = v, () => profile.top > 0 && profile.topPat3 != "None"));
        }
        if (tops) { }
        else
            ItemRow(t, zone, "Boots", ax, -310f, () => CharacterWear.BootNames[profile.bootType], d => profile.bootType = WrestlerProfile.Wrap(profile.bootType + d, CharacterWear.BootNames.Length),
                D("w.boots", "Boots", () => profile.bootsHex, v => profile.bootsHex = v, () => profile.bootType > 0));
        var note = UIFactory.MakeText(t, "", 24, new Vector2(0f, 1f), new Vector2(520f, -880f), new Vector2(960f, 40f), new Color(1f, 0.6f, 0.4f));
        refreshers.Add(() => note.text = profile.gender != 0 ? (tops ? "Top" : "Boots") + ": male only for now"
            : !(tops ? CharacterWear.TopsAvailable : CharacterWear.BootsAvailable) ? "Missing models (Resources/Characters/" + (tops ? "Tops" : "Boots") + ")" : "");
    }

    // ---- u53: 1 ô phụ kiện thân trên / đầu, số chấm màu theo món (1-3) ----
    void UpperRow(Transform t, int s, float x, float y)
    {
        var sl = CharacterWear.Slots[s];
        var dots = new Dot[s == CharacterWear.SMouth ? 3 : 2];
        for (int k = 0; k < dots.Length; k++)
        {
            int c = k, hi = s * 3 + k;
            dots[k] = D("u." + s + "." + k, sl.label + " - color " + (k + 1), () => profile.accHex[hi], v => profile.accHex[hi] = v, () => CharacterWear.UpColors(profile.GetAcc(s)) > c);
        }
        ItemRow(t, sl.zone, sl.label, x, y, () => sl.names[CharacterWear.UpIndex(s, profile.GetAcc(s))],
            d => profile.SetAcc(s, sl.items[WrestlerProfile.Wrap(CharacterWear.UpIndex(s, profile.GetAcc(s)) + d, sl.items.Length)]), dots);
    }

    // ---- u52: phụ kiện TAY (vùng ARMS) và CHÂN (vùng LEGS, dưới dòng Boots). Mỗi vùng 2 ô, đeo cả 2 bên; món có miếng đệm có 2 chấm màu ----
    void BuildZoneAccArms(Transform t)
    {
        const float ax = 40f;
        ItemRow(t, 3, "Arm 1", ax, -310f, () => CharacterWear.ArmNames[profile.arm1], d => profile.arm1 = WrestlerProfile.Wrap(profile.arm1 + d, CharacterWear.ArmNames.Length),
            D("a.arm1", "Arm 1", () => profile.arm1Hex, v => profile.arm1Hex = v, () => profile.arm1 > 0),
            D("a.arm1p", "Arm 1 - pad", () => profile.arm1Pad, v => profile.arm1Pad = v, () => CharacterWear.ArmHasPad(profile.arm1)));
        ItemRow(t, 3, "Arm 2", ax, -376f, () => CharacterWear.ArmNames[profile.arm2], d => profile.arm2 = WrestlerProfile.Wrap(profile.arm2 + d, CharacterWear.ArmNames.Length),
            D("a.arm2", "Arm 2", () => profile.arm2Hex, v => profile.arm2Hex = v, () => profile.arm2 > 0),
            D("a.arm2p", "Arm 2 - pad", () => profile.arm2Pad, v => profile.arm2Pad = v, () => CharacterWear.ArmHasPad(profile.arm2)));
        AccNote(t);
    }
    void BuildZoneAccLegs(Transform t)
    {
        const float ax = 40f;
        ItemRow(t, 5, "Leg 1", ax, -376f, () => CharacterWear.LegNames[profile.leg1], d => profile.leg1 = WrestlerProfile.Wrap(profile.leg1 + d, CharacterWear.LegNames.Length),
            D("a.leg1", "Leg 1", () => profile.leg1Hex, v => profile.leg1Hex = v, () => profile.leg1 > 0),
            D("a.leg1p", "Leg 1 - pad", () => profile.leg1Pad, v => profile.leg1Pad = v, () => CharacterWear.LegHasPad(profile.leg1)));
        ItemRow(t, 5, "Leg 2", ax, -442f, () => CharacterWear.LegNames[profile.leg2], d => profile.leg2 = WrestlerProfile.Wrap(profile.leg2 + d, CharacterWear.LegNames.Length),
            D("a.leg2", "Leg 2", () => profile.leg2Hex, v => profile.leg2Hex = v, () => profile.leg2 > 0),
            D("a.leg2p", "Leg 2 - pad", () => profile.leg2Pad, v => profile.leg2Pad = v, () => CharacterWear.LegHasPad(profile.leg2)));
        AccNote(t);
    }
    void AccNote(Transform t)
    {
        var note = UIFactory.MakeText(t, "", 24, new Vector2(0f, 1f), new Vector2(520f, -840f), new Vector2(960f, 40f), new Color(1f, 0.6f, 0.4f));
        refreshers.Add(() => note.text = profile.gender != 0 ? "Accessories: male only for now" : !CharacterWear.AccAvailable ? "Missing models (Resources/Characters/Accessories)" : "");
    }

    // Sau mỗi lần làm mới: chấm màu đang chọn bị ẩn (vd đổi sang "None") thì chọn chấm khác đang hiện của vùng
    void FixDotSelection()
    {
        if (zonePages == null || mode != Mode.Edit || currentTab != 1) return;
        if (selRow != null && selRow.activeInHierarchy) return;
        SelectFirstDot(curZone);
    }

    // ---- Bên phải: 3 thanh R / G / B + ô HEX (dưới nhân vật) ----
    GameObject rgbPanel;
    void BuildRgbPanel(RectTransform root)
    {
        var bg = UIFactory.MakeImage("RgbPanel", root, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-440f, 20f), new Vector2(720f, 250f), new Color(0.03f, 0.03f, 0.06f, 0.82f));
        rgbPanel = bg.gameObject;
        var title = UIFactory.MakeText(bg.transform, "", 26, new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(700f, 40f), new Color(1f, 0.85f, 0.2f));
        refreshers.Add(() => title.text = selColorName != null ? "Color: " + selColorName : "");
        string[] ch = { "R", "G", "B" };
        Color[] cc = { new Color(0.9f, 0.25f, 0.25f), new Color(0.3f, 0.85f, 0.35f), new Color(0.3f, 0.5f, 0.95f) };
        for (int i = 0; i < 3; i++)
        {
            int c = i;
            RgbSlider(bg.transform, ch[i], cc[i], -72f - i * 48f, () => Channel(c), v => SetChannel(c, v));
        }
        // ô HEX
        UIFactory.MakeText(bg.transform, "HEX", 26, new Vector2(0.5f, 1f), new Vector2(-150f, -218f), new Vector2(80f, 40f), new Color(0.85f, 0.85f, 0.9f));
        var sw = UIFactory.MakeImage("Swatch", bg.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-80f, -218f), new Vector2(40f, 40f), Color.white, Gfx.Circle());
        sw.raycastTarget = false;
        var fb = UIFactory.MakeImage("HexField", bg.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(50f, -218f), new Vector2(200f, 46f), new Color(1f, 1f, 1f, 0.15f));
        var txt = UIFactory.MakeText(fb.transform, "", 26, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.white, TextAnchor.MiddleCenter);
        UIFactory.Stretch(txt.rectTransform, 6f);
        txt.supportRichText = false;
        var field = fb.gameObject.AddComponent<InputField>();
        field.targetGraphic = fb;
        field.textComponent = txt;
        field.characterLimit = 7;
        field.lineType = InputField.LineType.SingleLine;
        field.onEndEdit.AddListener(str =>
        {
            if (selGet == null) return;
            str = (str ?? "").Trim();
            if (!str.StartsWith("#")) str = "#" + str;
            if (CharacterHead.ValidHex(str)) { selSet(str.ToUpperInvariant()); Changed(); }
            field.SetTextWithoutNotify(selGet());
        });
        refreshers.Add(() =>
        {
            string v = selGet != null ? selGet() : "";
            if (!field.isFocused && field.text != v) field.SetTextWithoutNotify(v);
            sw.color = CharacterHead.Hex(v, Color.clear);
        });
    }

    int Channel(int c)
    {
        if (selGet == null) return 0;
        Color32 col = CharacterHead.Hex(selGet(), Color.black);
        return c == 0 ? col.r : c == 1 ? col.g : col.b;
    }

    void SetChannel(int c, int v)
    {
        if (selGet == null) return;
        Color32 col = CharacterHead.Hex(selGet(), Color.black);
        byte b = (byte)Mathf.Clamp(v, 0, 255);
        if (c == 0) col.r = b; else if (c == 1) col.g = b; else col.b = b;
        selSet("#" + col.r.ToString("X2") + col.g.ToString("X2") + col.b.ToString("X2"));
        headRebuildT = Time.unscaledTime + 0.2f;   // ngừng kéo 0.2 s thì dựng lại nhân vật với màu mới
        RefreshAll();
    }

    void RgbSlider(Transform parent, string label, Color color, float y, Func<int> get, Action<int> set)
    {
        UIFactory.MakeText(parent, label, 28, new Vector2(0.5f, 1f), new Vector2(-310f, y), new Vector2(40f, 40f), color);
        var bg = UIFactory.MakeImage("RgbSlider", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-20f, y), new Vector2(500f, 16f), new Color(0f, 0f, 0f, 0.55f));
        var fillArea = UIFactory.MakeRect("FillArea", bg.transform, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        UIFactory.Stretch(fillArea);
        var fill = UIFactory.MakeImage("Fill", fillArea, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, color);
        fill.raycastTarget = false;
        var handleArea = UIFactory.MakeRect("HandleArea", bg.transform, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        UIFactory.Stretch(handleArea);
        var handle = UIFactory.MakeImage("Handle", handleArea, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 30f), Color.white);
        var s = bg.gameObject.AddComponent<Slider>();
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = 0f; s.maxValue = 255f; s.wholeNumbers = true;
        var nav = s.navigation; nav.mode = Navigation.Mode.None; s.navigation = nav;
        var val = UIFactory.MakeText(parent, "", 26, new Vector2(0.5f, 1f), new Vector2(290f, y), new Vector2(80f, 40f), Color.white);
        s.onValueChanged.AddListener(v => { if (selGet != null) set(Mathf.RoundToInt(v)); });
        refreshers.Add(() =>
        {
            int v = get();
            if (Mathf.RoundToInt(s.value) != v) s.SetValueWithoutNotify(v);
            val.text = v.ToString();
            s.interactable = selGet != null;
        });
    }

    // Hàng chọn gọn: nhãn bên trái, < giá trị > bên phải
    void SmallChoice(Transform parent, string label, float x, float y, Func<string> getText, Action<int> change)
    {
        UIFactory.MakeText(parent, label, 24, new Vector2(0f, 1f), new Vector2(x + 100f, y), new Vector2(200f, 40f), new Color(0.8f, 0.8f, 0.85f), TextAnchor.MiddleLeft);
        UIFactory.MakeButton(parent, "<", new Vector2(0f, 1f), new Vector2(x + 228f, y), new Vector2(46f, 50f), new Color(0.25f, 0.25f, 0.35f), 30, () => { change(-1); Changed(); });
        UIFactory.MakeButton(parent, ">", new Vector2(0f, 1f), new Vector2(x + 438f, y), new Vector2(46f, 50f), new Color(0.25f, 0.25f, 0.35f), 30, () => { change(1); Changed(); });
        var box = UIFactory.MakeImage("Value", parent, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x + 333f, y), new Vector2(156f, 50f), new Color(1f, 1f, 1f, 0.08f));
        box.raycastTarget = false;
        var txt = UIFactory.MakeText(box.transform, "", 22, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 48f), Color.white);
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        refreshers.Add(() => txt.text = getText());
    }

    // Ô nhập màu HEX + ô màu xem trước
    void HexRow(Transform parent, string label, float x, float y, Func<string> get, Action<string> set)
    {
        UIFactory.MakeText(parent, label, 24, new Vector2(0f, 1f), new Vector2(x + 100f, y), new Vector2(200f, 40f), new Color(0.8f, 0.8f, 0.85f), TextAnchor.MiddleLeft);
        var sw = UIFactory.MakeImage("Swatch", parent, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x + 232f, y), new Vector2(44f, 44f), Color.white, Gfx.Circle());
        sw.raycastTarget = false;
        var bg = UIFactory.MakeImage("HexField", parent, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x + 370f, y), new Vector2(210f, 50f), new Color(1f, 1f, 1f, 0.15f));
        var txt = UIFactory.MakeText(bg.transform, "", 26, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.white, TextAnchor.MiddleCenter);
        UIFactory.Stretch(txt.rectTransform, 6f);
        txt.supportRichText = false;
        var field = bg.gameObject.AddComponent<InputField>();
        field.targetGraphic = bg;
        field.textComponent = txt;
        field.characterLimit = 7;
        field.lineType = InputField.LineType.SingleLine;
        field.text = get();
        field.onEndEdit.AddListener(str =>
        {
            str = (str ?? "").Trim();
            if (!str.StartsWith("#")) str = "#" + str;
            if (CharacterHead.ValidHex(str)) { set(str.ToUpperInvariant()); Changed(); }
            field.SetTextWithoutNotify(get());
        });
        refreshers.Add(() =>
        {
            if (!field.isFocused && field.text != get()) field.SetTextWithoutNotify(get());
            sw.color = CharacterHead.Hex(get(), Color.white);
        });
    }

    // Thanh kéo 0-1 cho bộ phận đầu: kéo = đổi blendshape ngay; thả tay một lúc thì dựng lại (tô lại da)
    void HeadSlider(Transform parent, string label, float x, float y, Func<float> get, Action<float> set)
    {
        ShapeSlider(parent, label, x, y, get, v => { set(v); headRebuildT = Time.unscaledTime + 0.35f; });
    }

    void Update()
    {
        if (headRebuildT > 0f && Time.unscaledTime > headRebuildT) { headRebuildT = -1f; Changed(); }
    }

    // Thanh kéo dáng người 0-1 (đổi dáng tại chỗ, không dựng lại nhân vật)
    public Action<WrestlerProfile> onShapePreview;
    void ShapeSlider(Transform parent, string label, float x, float y, Func<float> get, Action<float> set,
                     float min = 0f, float max = 1f, bool whole = false, Func<string> valText = null, bool centerTick = false)
    {
        UIFactory.MakeText(parent, label, 26, new Vector2(0f, 1f), new Vector2(x + 80f, y), new Vector2(160f, 40f), new Color(0.85f, 0.85f, 0.9f), TextAnchor.MiddleLeft);
        var bg = UIFactory.MakeImage("ShapeSlider", parent, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x + 300f, y), new Vector2(260f, 16f), new Color(0f, 0f, 0f, 0.55f));
        var fillArea = UIFactory.MakeRect("FillArea", bg.transform, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        UIFactory.Stretch(fillArea);
        var fill = UIFactory.MakeImage("Fill", fillArea, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(1f, 0.7f, 0.2f));
        fill.raycastTarget = false;
        var handleArea = UIFactory.MakeRect("HandleArea", bg.transform, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        UIFactory.Stretch(handleArea);
        var handle = UIFactory.MakeImage("Handle", handleArea, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f), Color.white);
        var s = bg.gameObject.AddComponent<Slider>();
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = min; s.maxValue = max; s.wholeNumbers = whole;
        var nav = s.navigation; nav.mode = Navigation.Mode.None; s.navigation = nav;
        s.SetValueWithoutNotify(get());
        if (centerTick)
        {
            // vạch giữa = bình thường
            var tick = UIFactory.MakeImage("Tick", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 30f), new Color(1f, 1f, 1f, 0.8f));
            tick.raycastTarget = false;
            tick.transform.SetAsFirstSibling();
            fill.color = new Color(1f, 0.7f, 0.2f, 0f);   // thanh 2 chiều: không tô phần đầy
        }
        var val = UIFactory.MakeText(parent, "", 24, new Vector2(0f, 1f), new Vector2(x + 470f, y), new Vector2(90f, 40f), Color.white);
        string Txt(float v) => valText != null ? valText() : v.ToString("0.00");
        s.onValueChanged.AddListener(v =>
        {
            set(v);
            val.text = Txt(v);
            onShapePreview?.Invoke(profile);
        });
        refreshers.Add(() =>
        {
            float v = get();
            if (Mathf.Abs(s.value - v) > 0.0001f) s.SetValueWithoutNotify(v);
            val.text = Txt(v);
        });
    }

    // ===== Tab 3: Bộ đòn =====
    // ===== Tab 3: Bộ đòn (4 mục con: Trước mặt · Sau lưng · Nằm sàn · Đánh) =====
    static readonly string[] SubNames = { "TRƯỚC MẶT", "SAU LƯNG", "NẰM SÀN", "ĐÁNH", "GÓC ĐÀI" };
    RectTransform[] subs;
    Image[] subButtons;
    int curSub;
    // ô đang chọn: danh sách đòn + mảng chỉ số + vị trí + nhãn
    MoveDef[] selList; Func<int[]> selArr; int selSlot; string selLabel = "";

    void SelectSub(int i)
    {
        curSub = i;
        for (int k = 0; k < subs.Length; k++)
        {
            subs[k].gameObject.SetActive(k == i);
            subButtons[k].color = k == i ? new Color(0.25f, 0.5f, 0.85f) : new Color(0.2f, 0.2f, 0.28f);
        }
        if (i == 0) Select(MoveDef.All, () => profile.moves, 0, MoveDef.DirNames[0] + " + " + MoveDef.ButtonNames[0]);
        else if (i == 1) Select(MoveDef.AllRear, () => profile.rearMoves, 0, MoveDef.DirNames[0] + " + " + MoveDef.ButtonNames[0]);
        else if (i == 2) Select(MoveDef.AllGround, () => profile.groundMoves, 0, MoveDef.GroundSides[0] + " · " + MoveDef.GroundSlots[0]);
        else selList = null;
        RefreshAll();
    }

    void Select(MoveDef[] list, Func<int[]> arr, int slot, string label)
    {
        selList = list; selArr = arr; selSlot = slot; selLabel = label;
    }

    void BuildMovesetTab(Transform t)
    {
        subs = new RectTransform[SubNames.Length];
        subButtons = new Image[SubNames.Length];
        for (int i = 0; i < SubNames.Length; i++)
        {
            int k = i;
            var b = UIFactory.MakeButton(t, SubNames[i], new Vector2(0f, 1f), new Vector2(120f + i * 200f, -235f), new Vector2(192f, 58f), new Color(0.2f, 0.2f, 0.28f), 22, () => SelectSub(k));
            subButtons[i] = b.GetComponent<Image>();
            subs[i] = MakeTab(t, "Sub" + i);
        }

        // Trước mặt / Sau lưng: bảng 5 hướng x 3 nút
        string[] btnHead = { "Nút A", "Nút Z", "Nút X" };
        string[] dirRows = MoveDef.DirNames;
        MoveGrid(subs[0], "Vật trước mặt: giữ hướng + bấm A / Z / X", dirRows, btnHead, MoveDef.All, () => profile.moves, (d, b) => MoveDef.DirNames[d] + " + " + MoveDef.ButtonNames[b]);
        MoveGrid(subs[1], "Vật sau lưng (S + mũi tên khi đang vật để vòng ra sau)", dirRows, btnHead, MoveDef.AllRear, () => profile.rearMoves, (d, b) => MoveDef.DirNames[d] + " + " + MoveDef.ButtonNames[b]);
        GroundGrid(subs[2]);
        // u39: góc đài chỉ còn 3 ô (Đ đang dựa góc sau khi bị ép / quăng vào góc)
        UIFactory.MakeText(subs[4], "Đ dựa góc (vật sát cột + đúp mũi tên, hoặc quăng chéo vào góc)", 26, new Vector2(0f, 1f), new Vector2(520f, -300f), new Vector2(980f, 40f), new Color(1f, 0.85f, 0.2f));
        ChoiceRow(subs[4], "Góc - đánh (A đứng gần)", 40f, -350f, () => MoveDef.AllCornerStand[profile.cornerStand].name, null, d => profile.cornerStand = MoveDef.StepSorted(MoveDef.AllCornerStand, profile.cornerStand, d));
        ChoiceRow(subs[4], "Góc - chạy (chạy + A)", 540f, -350f, () => MoveDef.AllCornerRun[profile.cornerRun].name, null, d => profile.cornerRun = MoveDef.StepSorted(MoveDef.AllCornerRun, profile.cornerRun, d));
        ChoiceRow(subs[4], "Góc - trên cột (S)", 40f, -490f, () => MoveDef.AllCornerTop[profile.cornerTop].name, null, d => profile.cornerTop = MoveDef.StepSorted(MoveDef.AllCornerTop, profile.cornerTop, d));

        // Đánh: big attack + phản đòn
        var st = subs[3];
        // u54: bảng hàng = loại đòn, cột = đối thủ ĐỨNG / NẰM
        const float cS = 200f, cL = 610f;
        var gold2 = new Color(1f, 0.85f, 0.2f);
        UIFactory.MakeText(st, "Standing", 26, new Vector2(0f, 1f), new Vector2(cS + 200f, -296f), new Vector2(390f, 36f), gold2);
        UIFactory.MakeText(st, "Lying", 26, new Vector2(0f, 1f), new Vector2(cL + 200f, -296f), new Vector2(390f, 36f), gold2);
        string[] rowName = { "Basic", "Big", "Running", "Diving", "Diving grab", "Suicide", "Special", "Catch", "Run grapple" };
        string[] rowKey = { "A", "S + A", "run + A", "trên cao: A", "trên cao: S", "run + Z + A", "D rồi bấm nút của đòn", "S khi bị lao tới", "run + S · ô phải: từ sau lưng" };
        float[] ry = new float[9];
        for (int i = 0; i < 9; i++)
        {
            ry[i] = -336f - i * 51f;
            UIFactory.MakeText(st, rowName[i], 26, new Vector2(0f, 1f), new Vector2(110f, ry[i] + 10f), new Vector2(180f, 34f), Color.white);
            UIFactory.MakeText(st, rowKey[i], 17, new Vector2(0f, 1f), new Vector2(110f, ry[i] - 17f), new Vector2(190f, 24f), new Color(0.65f, 0.65f, 0.72f));
        }
        StrikeCell(st, cS, ry[0], null, null, null, "Punch combo");
        StrikeCell(st, cL, ry[0], MoveDef.AllGroundStrike, () => profile.groundStrike, v => profile.groundStrike = v);
        StrikeCell(st, cS, ry[1], MoveDef.AllBig, () => profile.bigAttack, v => profile.bigAttack = v);
        StrikeCell(st, cL, ry[1], null, null, null);
        StrikeCell(st, cS, ry[2], MoveDef.AllRunning, () => profile.runningAttack, v => profile.runningAttack = v);
        StrikeCell(st, cL, ry[2], MoveDef.AllRunDown, () => profile.runDown, v => profile.runDown = v);   // u57
        StrikeCell(st, cS, ry[3], MoveDef.AllTopStand, () => profile.topStand, v => profile.topStand = v);
        StrikeCell(st, cL, ry[3], MoveDef.AllTopDown, () => profile.topDown, v => profile.topDown = v);
        StrikeCell(st, cS, ry[4], MoveDef.AllTopGrab, () => profile.topGrab, v => profile.topGrab = v);   // u58
        StrikeCell(st, cL, ry[4], null, null, null);
        StrikeCell(st, cS, ry[5], MoveDef.AllOutDive, () => profile.outDive, v => profile.outDive = v);
        StrikeCell(st, cL, ry[5], null, null, null);
        // u57: Special = 1 đòn strike riêng của đô vật (dưới đất hoặc trên cột), tốn 1 lượt Finisher
        StrikeCell(st, cS, ry[6], MoveDef.AllSpecial, () => Mathf.Max(0, MoveDef.SpecialIndex(profile.specialStrike)), v => profile.specialStrike = MoveDef.AllSpecial[v].name);
        StrikeCell(st, cL, ry[6], null, null, null, "= 1 lượt Finisher, sát thương x2");
        StrikeCell(st, cS, ry[7], MoveDef.AllCounter, () => profile.counterMove, v => profile.counterMove = v);
        StrikeCell(st, cL, ry[7], null, null, null);
        StrikeCell(st, cS, ry[8], MoveDef.AllRunGrab, () => profile.runGrab, v => profile.runGrab = v);
        StrikeCell(st, cL, ry[8], MoveDef.AllRunGrabRear, () => profile.runGrabRear, v => profile.runGrabRear = v);   // u58: đối thủ quay lưng

        // Chi tiết ô đang chọn (cho 3 bảng)
        var info = UIFactory.MakeText(t, "", 24, new Vector2(0f, 1f), new Vector2(520f, -775f), new Vector2(980f, 110f), Color.white);
        info.horizontalOverflow = HorizontalWrapMode.Wrap;
        refreshers.Add(() =>
        {
            if (selList == null || selArr == null || selArr() == null) { info.text = ""; return; }
            var m = MoveDef.Pick(selList, selArr(), selSlot);
            // đợt 1 - J: chỉ tên đòn + một dòng ngắn (bỏ mô tả dài)
            string kind = m.standLock ? "Khoá đứng" : m.submission ? "Khoá" : m.kind == MoveKind.Instant ? "Đòn nhanh" : "Nhấc giữ";
            info.text = "<color=#FFD94D>" + selLabel + ": " + m.name + "</color>\n" + kind
                + (m.submission ? " · máu mất/giây " + m.damage.ToString("0.#") : " · sát thương " + m.damage.ToString("0.#"));
        });

        // Đòn tủ
        ChoiceRow(t, "Đòn tủ (Finisher)", 40f, -800f, () => MoveDef.All[WrestlerProfile.Wrap(profile.finisherMove, MoveDef.All.Length)].name, null,
            d => profile.finisherMove = MoveDef.StepSorted(MoveDef.All, WrestlerProfile.Wrap(profile.finisherMove, MoveDef.All.Length), d), 21);
        // u39: đòn tủ sau lưng (S khi có lượt Finisher và đang giữ sau lưng)
        ChoiceRow(t, "Đòn tủ sau lưng", 540f, -800f, () => MoveDef.AllRear[WrestlerProfile.Wrap(profile.finisherRear, MoveDef.AllRear.Length)].name, null,
            d => profile.finisherRear = MoveDef.StepSorted(MoveDef.AllRear, WrestlerProfile.Wrap(profile.finisherRear, MoveDef.AllRear.Length), d), 21);

        SelectSub(0);
    }

    // ===== Tab 4: Luật trận =====
    void BuildRulesTab(Transform t)
    {
        var gold = new Color(1f, 0.85f, 0.2f);
        UIFactory.MakeText(t, "LUẬT TRẬN (áp dụng khi bấm VÀO TRẬN / R)", 28, new Vector2(0f, 1f), new Vector2(520f, -250f), new Vector2(980f, 40f), gold);

        float y = -320f;
        RuleLabel(t, "Thắng bằng", y);
        RuleToggle(t, "Pin (đè 3 giây)", 330f, y, 290f, () => MatchRules.Pin, v => MatchRules.Pin = v);
        RuleToggle(t, "Tap-out (xin thua)", 640f, y, 290f, () => MatchRules.TapOut, v => MatchRules.TapOut = v);
        y -= 65f;
        RuleLabel(t, "Knock-out", y);
        RuleToggle(t, "No Health", 330f, y, 290f, () => MatchRules.KoNoHealth, v => MatchRules.KoNoHealth = v);
        RuleToggle(t, "10 count", 640f, y, 290f, () => MatchRules.KoTenCount, v => MatchRules.KoTenCount = v);
        y -= 65f;
        RuleLabel(t, "Outside", y);   // u39: None / Eliminate / 10 count / 20 count
        RuleRadio(t, MatchRules.CountOutNames, null, 330f, y, 165f, () => MatchRules.CountOut, v => MatchRules.CountOut = v);
        y -= 65f;
        RuleLabel(t, "Team", y);
        RuleRadio(t, MatchRules.TeamNames, MatchRules.TeamEnabled, 330f, y, 200f, () => MatchRules.Team, v => MatchRules.Team = v);
        y -= 65f;
        RuleLabel(t, "Score", y);
        RuleRadio(t, MatchRules.ScoreNames, null, 330f, y, 160f, () => MatchRules.Score, v => MatchRules.Score = v);
        y -= 65f;
        ChoiceRow(t, "Time limit", 40f, y, () => MatchRules.TimeLimitLabel(MatchRules.TimeLimitIndex), null,
            d => MatchRules.TimeLimitIndex = WrestlerProfile.Wrap(MatchRules.TimeLimitIndex + d, MatchRules.TimeLimits.Length));
        // u36: DQ (bên phải hàng Time limit). u39: số đồ vật chuyển sang tab ARENA
        UIFactory.MakeText(t, "DQ · Rope break (đồ vật: tab ARENA)", 28, new Vector2(0f, 1f), new Vector2(770f, y), new Vector2(460f, 44f), new Color(0.8f, 0.8f, 0.85f), TextAnchor.MiddleLeft);
        RuleToggle(t, "DQ", 540f, y - 48f, 200f, () => MatchRules.DQ, v => MatchRules.DQ = v);
        RuleToggle(t, "Rope break", 760f, y - 48f, 260f, () => MatchRules.RopeBreak, v => MatchRules.RopeBreak = v);   // u41

        // u37: giải thích luật = 1 hộp ở góc phần tư dưới bên phải màn hình (không đè lên nút ở panel trái)
        var boxImg = UIFactory.MakeImage("RulesHelpBox", uiRoot != null ? (Transform)uiRoot : t, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.03f, 0.03f, 0.08f, 0.85f));
        var brt = boxImg.rectTransform;
        brt.anchorMin = new Vector2(0.5f, 0f);
        brt.anchorMax = new Vector2(1f, 0.5f);
        brt.offsetMin = new Vector2(Tune.RulesBoxLeftPad, 24f);   // tránh panel trái (rộng 1040)
        brt.offsetMax = new Vector2(-24f, -12f);
        boxImg.raycastTarget = false;
        rulesHelpBox = boxImg.gameObject;
        var boxTitle = UIFactory.MakeText(brt, "GIẢI THÍCH LUẬT", 26, new Vector2(0f, 1f), new Vector2(20f, -24f), new Vector2(600f, 36f), gold, TextAnchor.MiddleLeft);
        boxTitle.rectTransform.pivot = new Vector2(0f, 0.5f);
        var desc = UIFactory.MakeText(brt, "", 22, new Vector2(0f, 0f), Vector2.zero, Vector2.zero, new Color(0.88f, 0.88f, 0.92f), TextAnchor.UpperLeft);
        var drt = desc.rectTransform;
        drt.anchorMin = new Vector2(0f, 0f);
        drt.anchorMax = new Vector2(1f, 1f);
        drt.offsetMin = new Vector2(20f, 14f);
        drt.offsetMax = new Vector2(-20f, -48f);
        desc.horizontalOverflow = HorizontalWrapMode.Wrap;
        desc.verticalOverflow = VerticalWrapMode.Truncate;
        desc.resizeTextForBestFit = true;   // chữ tự nhỏ lại cho vừa hộp
        desc.resizeTextMinSize = 13;
        desc.resizeTextMaxSize = 22;
        desc.raycastTarget = false;
        refreshers.Add(() =>
        {
            string[] co = { "ra ngoài đài không bị đếm", "bị ném / rơi ra sàn ngoài = bị loại (tự bước ra bằng Z thì không)", "ngoài đài đếm tới 10 = thua fall", "ngoài đài đếm tới 20 = thua fall" };
            string[] sc = { "ai thắng fall đầu là thắng trận", "ai thắng 2 fall trước thì thắng trận", "hết giờ ai nhiều fall hơn thắng (không đặt giờ = 10 phút)", "không tính điểm: chơi đến hết giờ" };
            string s = "Outside - " + MatchRules.CountOutNames[MatchRules.CountOut] + ": " + co[MatchRules.CountOut]
                + "\nScore - " + MatchRules.ScoreNames[MatchRules.Score] + ": " + sc[MatchRules.Score]
                + "\nRope break - " + (MatchRules.RopeBreak ? "Bật: bị đè / khoá mà đầu, tay hoặc chân chạm dây thì huỷ đếm / buông khoá" : "Tắt: đè / khoá sát dây vẫn tính")
                + "\nNo Health: hết máu = thua fall ngay · 10 count: hết máu mà nằm sàn thì đếm 10 (bấm liên tục để gượng dậy)"
                + "\nNgười tham gia chọn ở tab CHỌN ĐÔ VẬT. 3-4 người: click chuột (hoặc Shift) để chọn mục tiêu"
                + "\nĐồ vật (tab ARENA): X+Z nhặt / thả vũ khí (ghế gập, kendo, búa, nắp thùng), khiêng bàn / thùng rác · cầm vũ khí + A = vung" + (MatchRules.DQ ? " (DQ: trúng vũ khí = thua fall)" : " (No DQ)") + " · Z sát bàn = trèo lên · Z sát bậc thép = bước lên apron"
                + "\nKhiêng bàn sát mép đài quay mặt vào đài + Z = ném bàn qua dây vào đài · trong đài sát dây quay ra ngoài + Z = ném ra sàn · đòn ném người ra ngoài mà gần chỗ rơi có bàn = rơi xuyên bàn"
                + "\nTeam - Single: mọi người đánh nhau · Tornado: tối đa 4 đội, mọi người cùng trong đài · Tag: tối đa 4 đội, mỗi đội 1 người trong đài, đồng đội chờ ở góc đài, X ở góc = đổi người. Đội nào còn người đứng thì thắng fall";
            if (!MatchRules.CanEndFall) s += "\n<color=#FF6A5A>(!) Chưa có cách nào kết thúc một fall - chỉ hết giờ mới dừng trận</color>";
            desc.supportRichText = true;
            desc.text = s;
        });
    }

    // ===== u39: Tab ARENA - đồ vật theo 2 cột (Weapon / Furniture). Sau này thêm cage, kiểu đài... =====
    void BuildArenaTab(Transform t)
    {
        var gold = new Color(1f, 0.85f, 0.2f);
        UIFactory.MakeText(t, "ARENA (đồ vật đặt sẵn ngoài đài mỗi fall)", 28, new Vector2(0f, 1f), new Vector2(330f, -250f), new Vector2(600f, 40f), gold);
        // u47: chọn lồng
        UIFactory.MakeText(t, "Cage", 28, new Vector2(0f, 1f), new Vector2(690f, -250f), new Vector2(100f, 40f), new Color(0.85f, 0.85f, 0.95f), TextAnchor.MiddleLeft);
        var cb = UIFactory.MakeButton(t, "", new Vector2(0f, 1f), new Vector2(880f, -250f), new Vector2(260f, 50f), new Color(0.3f, 0.3f, 0.45f), 26, () =>
        { MatchRules.Cage = (MatchRules.Cage + 1) % MatchRules.CageNames.Length; RefreshAll(); });
        var cbt = cb.GetComponentInChildren<Text>();
        refreshers.Add(() => cbt.text = "< " + MatchRules.CageNames[MatchRules.Cage] + " >");
        ArenaColumn(t, true, 40f, "WEAPON (đồ cầm)");
        ArenaColumn(t, false, 540f, "FURNITURE (đồ đặt)");
        var hint = UIFactory.MakeText(t, "", 22, new Vector2(0f, 1f), new Vector2(520f, -900f), new Vector2(960f, 40f), new Color(1f, 0.6f, 0.4f));
        refreshers.Add(() => hint.text = arenaHint ?? "");
    }

    string arenaHint;
    void ArenaColumn(Transform t, bool weapon, float x, string title)
    {
        var names = weapon ? MatchRules.WeaponTypes : MatchRules.FurnitureTypes;
        UIFactory.MakeText(t, title, 28, new Vector2(0f, 1f), new Vector2(x + 230f, -310f), new Vector2(460f, 40f), new Color(0.85f, 0.85f, 0.95f), TextAnchor.MiddleLeft);
        UIFactory.MakeButton(t, "+ Thêm", new Vector2(0f, 1f), new Vector2(x + 90f, -370f), new Vector2(170f, 54f), new Color(0.15f, 0.55f, 0.25f), 26, () =>
        {
            var rows = MatchRules.ArenaRows(weapon);
            int add = -1;
            for (int k = 0; k < names.Length; k++) if (!rows.Contains(k)) { add = k; break; }
            if (add < 0) arenaHint = "Chưa có loại " + (weapon ? "weapon" : "furniture") + " khác (sẽ bổ sung sau)";
            else
            {
                rows.Add(add);
                MatchRules.SetArenaRows(weapon, rows);
                if (MatchRules.ArenaCount(weapon, add) == 0) MatchRules.SetArenaCount(weapon, add, 1);
                arenaHint = null;
            }
            RefreshAll();
        });
        // mỗi loại 1 dòng (ẩn khi chưa thêm)
        for (int k = 0; k < names.Length; k++)
        {
            int type = k;
            float y = -450f - k * 80f;
            var row = UIFactory.MakeRect("ArenaRow", t, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(460f, 64f));
            UIFactory.MakeText(row, names[k], 28, new Vector2(0f, 0.5f), new Vector2(70f, 0f), new Vector2(140f, 50f), Color.white, TextAnchor.MiddleLeft);
            UIFactory.MakeButton(row, "–", new Vector2(0f, 0.5f), new Vector2(175f, 0f), new Vector2(50f, 54f), new Color(0.25f, 0.25f, 0.35f), 32, () =>
            { MatchRules.SetArenaCount(weapon, type, Mathf.Max(0, MatchRules.ArenaCount(weapon, type) - 1)); RefreshAll(); });
            var bg = UIFactory.MakeImage("Count", row, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(255f, 0f), new Vector2(100f, 54f), new Color(1f, 1f, 1f, 0.15f));
            var txt = UIFactory.MakeText(bg.transform, "", 30, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.white, TextAnchor.MiddleCenter);
            UIFactory.Stretch(txt.rectTransform, 4f);
            txt.supportRichText = false;
            var field = bg.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            field.textComponent = txt;
            field.contentType = InputField.ContentType.IntegerNumber;
            field.characterLimit = 2;
            field.lineType = InputField.LineType.SingleLine;
            field.onEndEdit.AddListener(str =>
            {
                int v;
                if (!int.TryParse(str, out v)) v = MatchRules.ArenaCount(weapon, type);
                MatchRules.SetArenaCount(weapon, type, Mathf.Clamp(v, 0, MatchRules.ArenaMax(weapon, type)));
                RefreshAll();
            });
            UIFactory.MakeButton(row, "+", new Vector2(0f, 0.5f), new Vector2(335f, 0f), new Vector2(50f, 54f), new Color(0.25f, 0.25f, 0.35f), 32, () =>
            { MatchRules.SetArenaCount(weapon, type, Mathf.Min(MatchRules.ArenaMax(weapon, type), MatchRules.ArenaCount(weapon, type) + 1)); RefreshAll(); });
            UIFactory.MakeButton(row, "x", new Vector2(0f, 0.5f), new Vector2(415f, 0f), new Vector2(50f, 54f), new Color(0.55f, 0.18f, 0.18f), 28, () =>
            {
                MatchRules.SetArenaCount(weapon, type, 0);
                var rows = MatchRules.ArenaRows(weapon);
                rows.Remove(type);
                MatchRules.SetArenaRows(weapon, rows);
                RefreshAll();
            });
            var rowGo = row.gameObject;
            refreshers.Add(() =>
            {
                bool on = MatchRules.ArenaRows(weapon).Contains(type);
                if (rowGo.activeSelf != on) rowGo.SetActive(on);
                int v = MatchRules.ArenaCount(weapon, type);
                if (!field.isFocused && field.text != v.ToString()) field.SetTextWithoutNotify(v.ToString());
            });
        }
    }

    // u36: ô số đồ vật: bấm = +1, quá tối đa thì về 0
    void PropCountButton(Transform t, string label, float x, float y, Func<int> get, Action<int> set, int max)
    {
        var b = UIFactory.MakeButton(t, "", new Vector2(0f, 1f), new Vector2(x + 70f, y), new Vector2(140f, 60f), new Color(0.25f, 0.25f, 0.35f), 26, () => { set(get() >= max ? 0 : get() + 1); RefreshAll(); });
        var txt = b.GetComponentInChildren<Text>();
        var img = b.GetComponent<Image>();
        refreshers.Add(() =>
        {
            txt.text = label + ": " + get();
            img.color = get() > 0 ? new Color(0.85f, 0.6f, 0.1f) : new Color(0.25f, 0.25f, 0.35f);
        });
    }

    void RuleLabel(Transform t, string text, float y)
    {
        UIFactory.MakeText(t, text, 28, new Vector2(0f, 1f), new Vector2(170f, y), new Vector2(260f, 56f), new Color(0.8f, 0.8f, 0.85f), TextAnchor.MiddleLeft);
    }

    // Ô tick bật / tắt
    void RuleToggle(Transform t, string label, float x, float y, float w, Func<bool> get, Action<bool> set)
    {
        var b = UIFactory.MakeButton(t, "", new Vector2(0f, 1f), new Vector2(x + w * 0.5f, y), new Vector2(w, 60f), new Color(0.2f, 0.2f, 0.28f), 26, () => { set(!get()); RefreshAll(); });
        var img = b.GetComponent<Image>();
        var txt = b.GetComponentInChildren<Text>();
        refreshers.Add(() =>
        {
            bool on = get();
            txt.text = (on ? "[X] " : "[  ] ") + label;
            img.color = on ? new Color(0.15f, 0.55f, 0.25f) : new Color(0.35f, 0.2f, 0.2f);
        });
    }

    // Nhóm nút chọn 1 (enabled = null: tất cả bật; false = mờ, không bấm được)
    void RuleRadio(Transform t, string[] names, bool[] enabled, float x, float y, float w, Func<int> get, Action<int> set)
    {
        var imgs = new Image[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            int k = i;
            bool en = enabled == null || enabled[i];
            var b = UIFactory.MakeButton(t, names[i], new Vector2(0f, 1f), new Vector2(x + i * (w + 8f) + w * 0.5f, y), new Vector2(w, 60f), new Color(0.2f, 0.2f, 0.28f), 26, () =>
            {
                if (!en) return;
                set(k); RefreshAll();
            });
            imgs[i] = b.GetComponent<Image>();
            if (!en) b.GetComponentInChildren<Text>().color = new Color(1f, 1f, 1f, 0.3f);
        }
        refreshers.Add(() =>
        {
            for (int i = 0; i < imgs.Length; i++)
            {
                bool en = enabled == null || enabled[i];
                imgs[i].color = !en ? new Color(0.12f, 0.12f, 0.16f) : (get() == i ? new Color(0.85f, 0.6f, 0.1f) : new Color(0.25f, 0.25f, 0.35f));
            }
        });
    }

    void MoveGrid(Transform t, string title, string[] rows, string[] cols, MoveDef[] list, Func<int[]> arr, Func<int, int, string> label)
    {
        UIFactory.MakeText(t, title, 26, new Vector2(0f, 1f), new Vector2(520f, -300f), new Vector2(980f, 40f), new Color(0.8f, 0.8f, 0.85f));
        float[] colX = { 345f, 615f, 885f };
        for (int b = 0; b < cols.Length; b++)
            UIFactory.MakeText(t, cols[b], 26, new Vector2(0f, 1f), new Vector2(colX[b], -345f), new Vector2(260f, 40f), new Color(1f, 0.85f, 0.2f));
        for (int d = 0; d < rows.Length; d++)
        {
            float y = -400f - d * 70f;
            UIFactory.MakeText(t, rows[d], 26, new Vector2(0f, 1f), new Vector2(120f, y), new Vector2(190f, 60f), new Color(0.8f, 0.8f, 0.85f), TextAnchor.MiddleLeft);
            for (int b = 0; b < cols.Length; b++) MoveCell(t, list, arr, d * cols.Length + b, colX[b], y, label(d, b));
        }
    }

    // Nằm sàn: chỉ hiện các thế đã có đòn; mỗi ô chỉ chọn được đòn đúng thế đó
    void GroundGrid(Transform t)
    {
        UIFactory.MakeText(t, "Đối thủ nằm: S cạnh đầu / chân để cầm, rồi A / Z / X để khoá / quật", 26, new Vector2(0f, 1f), new Vector2(520f, -300f), new Vector2(980f, 40f), new Color(0.8f, 0.8f, 0.85f));
        float[] colX = { 345f, 615f, 885f };
        for (int b = 0; b < 3; b++)
            UIFactory.MakeText(t, MoveDef.GroundSlots[b], 26, new Vector2(0f, 1f), new Vector2(colX[b], -345f), new Vector2(260f, 40f), new Color(1f, 0.85f, 0.2f));
        float y = -400f;
        for (int row = 0; row < 4; row++)
        {
            var valid = new List<int>();
            for (int i = 0; i < MoveDef.AllGround.Length; i++) if (MoveDef.AllGround[i].groundPos == row) valid.Add(i);
            if (valid.Count == 0) continue;                    // thế chưa có đòn: ẩn
            valid.Sort((x, y) => string.Compare(MoveDef.AllGround[x].name, MoveDef.AllGround[y].name, StringComparison.CurrentCultureIgnoreCase));
            UIFactory.MakeText(t, MoveDef.GroundSides[row], 26, new Vector2(0f, 1f), new Vector2(120f, y), new Vector2(190f, 60f), new Color(0.8f, 0.8f, 0.85f), TextAnchor.MiddleLeft);
            for (int b = 0; b < 3; b++) GroundCell(t, valid, row * 3 + b, colX[b], y, MoveDef.GroundSides[row] + " · " + MoveDef.GroundSlots[b]);
            y -= 70f;
        }
    }

    void GroundCell(Transform parent, List<int> valid, int slot, float cx, float y, string label)
    {
        Func<int[]> arr = () => profile.groundMoves;
        Action pick = () => Select(MoveDef.AllGround, arr, slot, label);
        Action<int> step = d =>
        {
            var a = arr();
            int k = valid.IndexOf(a[slot]);
            k = k < 0 ? 0 : WrestlerProfile.Wrap(k + d, valid.Count);
            a[slot] = valid[k];
        };
        var box = UIFactory.MakeButton(parent, "", new Vector2(0f, 1f), new Vector2(cx, y), new Vector2(164f, 60f), new Color(1f, 1f, 1f, 0.08f), 22, () => { pick(); Changed(); });
        var boxImg = box.GetComponent<Image>();
        var txt = UIFactory.MakeText(box.transform, "", 21, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160f, 58f), Color.white);
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.raycastTarget = false;
        UIFactory.MakeButton(parent, "<", new Vector2(0f, 1f), new Vector2(cx - 107f, y), new Vector2(46f, 60f), new Color(0.25f, 0.25f, 0.35f), 30, () => { pick(); step(-1); Changed(); });
        UIFactory.MakeButton(parent, ">", new Vector2(0f, 1f), new Vector2(cx + 107f, y), new Vector2(46f, 60f), new Color(0.25f, 0.25f, 0.35f), 30, () => { pick(); step(1); Changed(); });
        refreshers.Add(() =>
        {
            var a = arr();
            if (!valid.Contains(a[slot])) a[slot] = valid[0];
            txt.text = MoveDef.AllGround[a[slot]].name;
            boxImg.color = (selList == MoveDef.AllGround && selSlot == slot) ? new Color(0.85f, 0.6f, 0.1f, 0.45f) : new Color(1f, 1f, 1f, 0.08f);
        });
    }

    void MoveCell(Transform parent, MoveDef[] list, Func<int[]> arr, int slot, float cx, float y, string label)
    {
        Action pick = () => Select(list, arr, slot, label);
        var box = UIFactory.MakeButton(parent, "", new Vector2(0f, 1f), new Vector2(cx, y), new Vector2(164f, 60f), new Color(1f, 1f, 1f, 0.08f), 22, () => { pick(); Changed(); });
        var boxImg = box.GetComponent<Image>();
        var txt = UIFactory.MakeText(box.transform, "", 21, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160f, 58f), Color.white);
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.raycastTarget = false;
        UIFactory.MakeButton(parent, "<", new Vector2(0f, 1f), new Vector2(cx - 107f, y), new Vector2(46f, 60f), new Color(0.25f, 0.25f, 0.35f), 30, () =>
        {
            pick(); var a = arr(); a[slot] = MoveDef.StepSorted(list, a[slot], -1); Changed();
        });
        UIFactory.MakeButton(parent, ">", new Vector2(0f, 1f), new Vector2(cx + 107f, y), new Vector2(46f, 60f), new Color(0.25f, 0.25f, 0.35f), 30, () =>
        {
            pick(); var a = arr(); a[slot] = MoveDef.StepSorted(list, a[slot], 1); Changed();
        });
        refreshers.Add(() =>
        {
            var a = arr();
            txt.text = MoveDef.Pick(list, a, slot).name;
            boxImg.color = (selList == list && selSlot == slot) ? new Color(0.85f, 0.6f, 0.1f, 0.45f) : new Color(1f, 1f, 1f, 0.08f);
        });
    }

    void Label(Transform parent, string text, float x, float y)
    {
        UIFactory.MakeText(parent, text, 30, new Vector2(0f, 1f), new Vector2(x + 230f, y), new Vector2(460f, 44f), new Color(0.8f, 0.8f, 0.85f), TextAnchor.MiddleLeft);
    }

    InputField MakeNameField(Transform parent, float cx, float y)
    {
        var bg = UIFactory.MakeImage("NameField", parent, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(cx, y), new Vector2(460f, 70f), new Color(1f, 1f, 1f, 0.12f));
        var text = UIFactory.MakeText(bg.transform, "", 36, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.white, TextAnchor.MiddleLeft);
        UIFactory.Stretch(text.rectTransform, 14f);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.supportRichText = false;
        var ph = UIFactory.MakeText(bg.transform, "Nhập tên...", 36, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleLeft);
        UIFactory.Stretch(ph.rectTransform, 14f);
        ph.fontStyle = FontStyle.Italic;

        var input = bg.gameObject.AddComponent<InputField>();
        input.targetGraphic = bg;
        input.textComponent = text;
        input.placeholder = ph;
        input.characterLimit = 18;
        input.lineType = InputField.LineType.SingleLine;
        input.text = profile.name;
        input.onValueChanged.AddListener(v =>
        {
            if (!string.IsNullOrWhiteSpace(v)) { profile.name = v.Trim(); onChanged?.Invoke(); }
        });
        return input;
    }

    // u54: 1 ô của bảng strike (hàng = loại đòn, cột = đối thủ đứng / nằm). list null = chưa có đòn cho ô này
    void StrikeCell(Transform parent, float x, float y, MoveDef[] list, Func<int> get, Action<int> set, string fixedText = "-")
    {
        const float w = 400f;
        var box = UIFactory.MakeImage("Cell", parent, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x + w * 0.5f, y), new Vector2(w - (list != null ? 124f : 8f), 48f), new Color(1f, 1f, 1f, list != null ? 0.08f : 0.03f));
        box.raycastTarget = false;
        var t = UIFactory.MakeText(box.transform, fixedText, 24, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w - (list != null ? 132f : 20f), 54f), list != null ? Color.white : new Color(0.6f, 0.6f, 0.65f));
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        if (list == null) return;
        UIFactory.MakeButton(parent, "<", new Vector2(0f, 1f), new Vector2(x + 30f, y), new Vector2(56f, 48f), new Color(0.25f, 0.25f, 0.35f), 32, () => { set(MoveDef.StepSorted(list, get(), -1)); Changed(); });
        UIFactory.MakeButton(parent, ">", new Vector2(0f, 1f), new Vector2(x + w - 30f, y), new Vector2(56f, 48f), new Color(0.25f, 0.25f, 0.35f), 32, () => { set(MoveDef.StepSorted(list, get(), 1)); Changed(); });
        refreshers.Add(() => t.text = list[WrestlerProfile.Wrap(get(), list.Length)].name);
    }

    void ChoiceRow(Transform parent, string label, float x, float y, Func<string> getText, Func<Color> getColor, Action<int> change, int fontSize = 32)
    {
        Label(parent, label, x, y);
        float cy = y - 48f;
        UIFactory.MakeButton(parent, "<", new Vector2(0f, 1f), new Vector2(x + 35f, cy), new Vector2(70f, 64f), new Color(0.25f, 0.25f, 0.35f), 40, () => { change(-1); Changed(); });
        UIFactory.MakeButton(parent, ">", new Vector2(0f, 1f), new Vector2(x + 425f, cy), new Vector2(70f, 64f), new Color(0.25f, 0.25f, 0.35f), 40, () => { change(1); Changed(); });
        var box = UIFactory.MakeImage("Value", parent, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x + 230f, cy), new Vector2(290f, 64f), new Color(1f, 1f, 1f, 0.08f));
        box.raycastTarget = false;
        Image swatch = null;
        if (getColor != null)
        {
            swatch = UIFactory.MakeImage("Swatch", box.transform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 0f), new Vector2(44f, 44f), Color.white, Gfx.Circle());
            swatch.raycastTarget = false;
        }
        var t = UIFactory.MakeText(box.transform, "", fontSize, new Vector2(0.5f, 0.5f), new Vector2(getColor != null ? 22f : 0f, 0f), new Vector2(240f, 60f), Color.white);
        if (fontSize < 32) t.horizontalOverflow = HorizontalWrapMode.Wrap;
        refreshers.Add(() =>
        {
            t.text = getText();
            if (swatch != null) swatch.color = getColor();
        });
    }

    // Ô chỉ số (đợt 1 - I): nhập số trực tiếp 50-100, bước 1; thanh bên cạnh chỉ để nhìn
    void StatRow(Transform parent, string label, string hint, float x, float y, Func<int> get, Action<int> set)
    {
        var lbl = UIFactory.MakeText(parent, "", 28, new Vector2(0f, 1f), new Vector2(x + 230f, y), new Vector2(460f, 44f), new Color(0.8f, 0.8f, 0.85f), TextAnchor.MiddleLeft);
        float cy = y - 50f;
        var bg = UIFactory.MakeImage("StatField", parent, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x + 70f, cy), new Vector2(140f, 60f), new Color(1f, 1f, 1f, 0.15f));
        var txt = UIFactory.MakeText(bg.transform, "", 36, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.white, TextAnchor.MiddleCenter);
        UIFactory.Stretch(txt.rectTransform, 6f);
        txt.supportRichText = false;
        var field = bg.gameObject.AddComponent<InputField>();
        field.targetGraphic = bg;
        field.textComponent = txt;
        field.contentType = InputField.ContentType.IntegerNumber;
        field.characterLimit = 3;
        field.lineType = InputField.LineType.SingleLine;
        field.text = get().ToString();
        field.onEndEdit.AddListener(str =>
        {
            int v;
            if (!int.TryParse(str, out v)) v = get();
            v = Mathf.Clamp(v, WrestlerProfile.MinStat, WrestlerProfile.MaxStat);
            set(v);
            field.SetTextWithoutNotify(v.ToString());
            Changed();
        });
        var barBg = UIFactory.MakeImage("StatBar", parent, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x + 310f, cy), new Vector2(300f, 26f), new Color(0f, 0f, 0f, 0.5f));
        barBg.raycastTarget = false;
        var fill = UIFactory.MakeImage("Fill", barBg.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(1f, 0.8f, 0.2f));
        fill.raycastTarget = false;
        refreshers.Add(() =>
        {
            int v = get();
            lbl.text = label + "   (" + hint + ")";
            if (!field.isFocused && field.text != v.ToString()) field.SetTextWithoutNotify(v.ToString());
            float k = Mathf.InverseLerp(WrestlerProfile.MinStat, WrestlerProfile.MaxStat, v);
            var r = fill.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(Mathf.Max(0.02f, k), 1f);
            r.offsetMin = new Vector2(2f, 2f); r.offsetMax = new Vector2(-2f, -2f);
        });
    }

    void Changed()
    {
        RefreshAll();
        onChanged?.Invoke();
    }

    public void RefreshAll()
    {
        if (nameField != null && nameField.text != profile.name && !nameField.isFocused) nameField.SetTextWithoutNotify(profile.name);
        foreach (var r in refreshers) r();
        // u45: chấm màu đang chọn vừa bị ẩn -> chọn chấm khác đang hiện, vẽ lại viền chọn
        string before = selColorId;
        FixDotSelection();
        if (selColorId != before) foreach (var r in refreshers) r();
    }

    public void Show(bool on) { gameObject.SetActive(on); if (on) RefreshAll(); }
}
