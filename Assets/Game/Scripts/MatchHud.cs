using UnityEngine;
using UnityEngine.UI;

// HUD mới (đợt 1 - C): chỉ HAI cụm, trái = người chơi, phải = mục tiêu đang nhắm.
// Mỗi cụm: hình tròn số lượt Finisher + vòng Aura cam quanh nó, thanh máu (tên nằm trong thanh), thanh Thăng bằng ngay dưới.
// Thanh mỏng dưới cùng (chỉ hiện khi cần): vùng đỏ counter + tiến độ gượng dậy / giãy thoát.
// Nút TEAM (chữ V) dưới cụm người chơi: chỉ sáng khi đủ điều kiện, có vòng hồi chiêu.
public partial class MatchManager
{
    // ----- vị trí / kích thước (đơn vị px trên màn 1920x1080) -----
    const float HudCircleX = 82f, HudCircleY = -80f, HudCircleSize = 92f;
    const float HudBarX = 400f, HudBarW = 520f, HudHpY = -62f, HudHpH = 40f, HudBalY = -93f, HudBalH = 14f, HudSubY = -111f, HudSubH = 10f;
    const float HudTeamY = -172f, HudTeamSize = 62f;

    class HudCluster
    {
        public bool right;
        public Image circle, ringBg, ring, cwZone, cwDot, hpFillImg, ghostImg, balImg, recImg;
        public Text count, name, hpNum, dmg;
        public RectTransform hpFill, ghost, balFill, recFill;
        public GameObject sub;
        public Wrestler shown;
        public float ghostPct = 1f, lastHP = -1f, dmgTimer, dmgSum;
    }
    HudCluster hudL, hudR;
    Image teamBtn, teamRing; Text teamTxt;
    static Sprite circleSpr, ringSpr;

    // Ảnh tròn / vòng tròn vẽ bằng code (khử răng cưa 1 px)
    static Sprite MakeRoundSprite(int size, float innerFrac)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float c = (size - 1) * 0.5f, ro = size * 0.5f - 0.5f, ri = ro * innerFrac;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float a = Mathf.Clamp01(ro - d + 0.5f) * (innerFrac > 0f ? Mathf.Clamp01(d - ri + 0.5f) : 1f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    static Image RoundImage(string n, Transform parent, Vector2 anchor, Vector2 pos, float size, Sprite spr, Color col)
    {
        var img = UIFactory.MakeImage(n, parent, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size), col);
        img.sprite = spr;
        img.raycastTarget = false;
        return img;
    }

    static Image Bar(string n, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color fillCol, out RectTransform fill, out Image bg)
    {
        bg = UIFactory.MakeImage(n, parent, anchor, new Vector2(0.5f, 0.5f), pos, size, new Color(0f, 0f, 0f, 0.6f));
        bg.raycastTarget = false;
        var f = UIFactory.MakeImage("Fill", bg.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, fillCol);
        f.raycastTarget = false;
        fill = f.rectTransform;
        return f;
    }

    // Thanh đầy từ cạnh màn hình vào (cụm trái đầy từ trái, cụm phải đầy từ phải)
    static void SetEdgeFill(RectTransform fill, Image img, bool fromRight, float pct, float pad)
    {
        pct = Mathf.Clamp01(pct);
        img.enabled = pct > 0.005f;
        fill.anchorMin = fromRight ? new Vector2(1f - pct, 0f) : Vector2.zero;
        fill.anchorMax = fromRight ? Vector2.one : new Vector2(pct, 1f);
        fill.offsetMin = new Vector2(pad, pad);
        fill.offsetMax = new Vector2(-pad, -pad);
    }

    static void Outlined(Text t)
    {
        var ol = t.GetComponent<Outline>();
        if (ol == null) ol = t.gameObject.AddComponent<Outline>();
        ol.effectColor = Color.black;
        ol.effectDistance = new Vector2(1.6f, -1.6f);
    }

    void BuildHudClusters(RectTransform root)
    {
        if (circleSpr == null) circleSpr = MakeRoundSprite(128, 0f);
        float ringD = HudCircleSize + 2f * Tune.AuraRingWidth + 8f;
        if (ringSpr == null) ringSpr = MakeRoundSprite(128, 1f - 2f * Tune.AuraRingWidth / ringD);
        hudL = BuildCluster(root, false);
        hudR = BuildCluster(root, true);

        // Nút TEAM (V) dưới cụm người chơi
        Vector2 a = new Vector2(0f, 1f);
        var tb = UIFactory.MakeButton(root, "", a, new Vector2(HudCircleX, HudTeamY), new Vector2(HudTeamSize, HudTeamSize), new Color(0.2f, 0.45f, 0.95f), 34, () =>
        {
            if (player != null && player.TeamReady) player.PressTeam();
        });
        var nav = tb.navigation; nav.mode = Navigation.Mode.None; tb.navigation = nav;
        teamBtn = tb.GetComponent<Image>();
        teamBtn.sprite = circleSpr;
        teamTxt = tb.GetComponentInChildren<Text>();
        teamTxt.text = "V";
        Outlined(teamTxt);
        teamRing = RoundImage("TeamRing", root, a, new Vector2(HudCircleX, HudTeamY), HudTeamSize + 12f, ringSpr, new Color(1f, 1f, 1f, 0.9f));
        teamRing.type = Image.Type.Filled;
        teamRing.fillMethod = Image.FillMethod.Radial360;
        teamRing.fillOrigin = (int)Image.Origin360.Top;
        teamRing.fillClockwise = false;
    }

    HudCluster BuildCluster(RectTransform root, bool right)
    {
        var c = new HudCluster { right = right };
        float s = right ? -1f : 1f;
        Vector2 a = right ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
        float ringD = HudCircleSize + 2f * Tune.AuraRingWidth + 8f;

        // Hình tròn số lượt Finisher + vòng Aura
        c.ringBg = RoundImage("AuraBg", root, a, new Vector2(s * HudCircleX, HudCircleY), ringD, ringSpr, new Color(0f, 0f, 0f, 0.55f));
        c.ring = RoundImage("Aura", root, a, new Vector2(s * HudCircleX, HudCircleY), ringD, ringSpr, new Color(1f, 0.55f, 0.1f));
        c.ring.type = Image.Type.Filled;
        c.ring.fillMethod = Image.FillMethod.Radial360;
        c.ring.fillOrigin = (int)Image.Origin360.Top;
        c.ring.fillClockwise = true;
        c.circle = RoundImage("FinCircle", root, a, new Vector2(s * HudCircleX, HudCircleY), HudCircleSize, circleSpr, new Color(0.85f, 0.4f, 0.05f));
        c.count = UIFactory.MakeText(c.circle.transform, "0", 48, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(HudCircleSize, HudCircleSize), Color.white);
        c.count.raycastTarget = false;
        Outlined(c.count);
        if (!right)   // u58: bấm hình tròn = bật Finisher (mobile)
        {
            c.circle.raycastTarget = true;
            var fb = c.circle.gameObject.AddComponent<Button>();
            var fn = fb.navigation; fn.mode = Navigation.Mode.None; fb.navigation = fn;
            fb.onClick.AddListener(() => { if (player != null) player.StartFinMode(); });
        }

        // Thanh máu: tên nằm trong thanh (viền đen, tên dài thì chữ nhỏ lại), số máu ở đầu kia
        c.hpFillImg = Bar("HP", root, a, new Vector2(s * HudBarX, HudHpY), new Vector2(HudBarW, HudHpH), Color.green, out c.hpFill, out var hpBg);
        c.ghostImg = UIFactory.MakeImage("Ghost", hpBg.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(1f, 0.95f, 0.75f, 0.85f));
        c.ghostImg.raycastTarget = false;
        c.ghost = c.ghostImg.rectTransform;
        c.ghost.SetSiblingIndex(0);
        c.name = UIFactory.MakeText(hpBg.transform, "", 26, Vector2.zero, Vector2.zero, Vector2.zero, Color.white, right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        UIFactory.Stretch(c.name.rectTransform);
        c.name.rectTransform.offsetMin = new Vector2(right ? 110f : 12f, 0f);
        c.name.rectTransform.offsetMax = new Vector2(right ? -12f : -110f, 0f);
        c.name.resizeTextForBestFit = true;
        c.name.resizeTextMinSize = 14;
        c.name.resizeTextMaxSize = 26;
        c.name.horizontalOverflow = HorizontalWrapMode.Wrap;
        c.name.verticalOverflow = VerticalWrapMode.Truncate;
        c.name.raycastTarget = false;
        Outlined(c.name);
        c.hpNum = UIFactory.MakeText(hpBg.transform, "", 19, Vector2.zero, Vector2.zero, Vector2.zero, Color.white, right ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
        UIFactory.Stretch(c.hpNum.rectTransform);
        c.hpNum.rectTransform.offsetMin = new Vector2(10f, 0f);
        c.hpNum.rectTransform.offsetMax = new Vector2(-10f, 0f);
        c.hpNum.raycastTarget = false;
        Outlined(c.hpNum);
        c.dmg = UIFactory.MakeText(hpBg.transform, "", 34, new Vector2(right ? 0.15f : 0.85f, 0f), new Vector2(0f, -30f), new Vector2(200f, 44f), new Color(1f, 0.35f, 0.25f));
        c.dmg.raycastTarget = false;

        // Thanh Thăng bằng ngay dưới thanh máu
        c.balImg = Bar("Balance", root, a, new Vector2(s * HudBarX, HudBalY), new Vector2(HudBarW, HudBalH), new Color(0.3f, 0.75f, 1f), out c.balFill, out _);

        // Thanh phụ: vùng đỏ counter + tiến độ gượng dậy / giãy (chỉ hiện khi cần)
        c.recImg = Bar("Sub", root, a, new Vector2(s * HudBarX, HudSubY), new Vector2(HudBarW, HudSubH), new Color(0.75f, 0.75f, 0.85f), out c.recFill, out var subBg);
        c.sub = subBg.gameObject;
        c.cwZone = UIFactory.MakeImage("CounterZone", subBg.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0.95f, 0.15f, 0.12f, 0.9f));
        c.cwZone.raycastTarget = false;
        c.cwDot = UIFactory.MakeImage("CounterDot", subBg.transform, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 24f), new Color(1f, 0.9f, 0.15f));
        c.cwDot.raycastTarget = false;
        return c;
    }

    // Mục tiêu đang nhắm (cụm phải): người chơi chọn (click / Shift / bị đánh), 1 đấu 1 = CPU
    Wrestler HudTarget()
    {
        if (player == null) return cpu;
        var t = player.SelectedTarget;
        if (t == null || t == player || !t.gameObject.activeInHierarchy) t = cpu;
        return t;
    }

    void UpdateHudClusters(float dt)
    {
        if (hudL == null) return;
        UpdateCluster(hudL, player, dt);
        UpdateCluster(hudR, HudTarget(), dt);
        // Nút TEAM: sáng khi đủ điều kiện, vòng = thời gian hồi chiêu còn lại
        bool ready = player != null && player.TeamReady;
        float cd = player != null ? Mathf.Clamp01(player.TeamCooldownPct) : 0f;
        teamBtn.color = ready ? new Color(0.25f, 0.55f, 1f) : new Color(0.25f, 0.28f, 0.35f, 0.55f);
        teamTxt.color = ready ? Color.white : new Color(1f, 1f, 1f, 0.4f);
        teamRing.fillAmount = cd;
        teamRing.enabled = cd > 0.001f;
    }

    void UpdateCluster(HudCluster c, Wrestler w, float dt)
    {
        if (w == null) return;
        bool fromRight = c.right;
        if (c.shown != w) { c.shown = w; c.lastHP = -1f; c.dmgTimer = 0f; c.dmg.text = ""; }

        // số lượt Finisher + vòng Aura
        int st = w.finisherStock;
        c.count.text = w.FinMode ? Mathf.CeilToInt(w.finModeT).ToString() : st.ToString();   // u58: đang bật: đếm giây còn lại
        c.circle.color = w.FinMode ? new Color(0.9f, 0.1f, 0.1f, 1f) : new Color(0.85f, 0.4f, 0.05f, st > 0 ? 1f : 0.3f);
        c.count.color = new Color(1f, 1f, 1f, st > 0 || w.FinMode ? 1f : 0.45f);
        c.ring.fillAmount = w.FinMode ? w.FinModePct : Mathf.Clamp01(w.finisherMeter / Wrestler.FinisherMax);
        var orange = new Color(1f, 0.55f, 0.1f);
        c.ring.color = w.FinMode ? new Color(1f, 0.95f, 0.35f) : w.AuraFull ? Color.Lerp(orange, new Color(1f, 0.95f, 0.35f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f)) : orange;

        // thanh máu + vệt máu vừa mất + số sát thương
        float pct = w.HPPercent;
        SetEdgeFill(c.hpFill, c.hpFillImg, fromRight, pct, 3f);
        c.hpFillImg.color = Color.Lerp(new Color(0.9f, 0.15f, 0.1f), new Color(0.2f, 0.85f, 0.25f), pct);
        if (c.lastHP < 0f || w.HP > c.lastHP + 0.01f) { c.ghostPct = pct; c.dmgSum = 0f; }
        else if (w.HP < c.lastHP - 0.01f) { c.dmgSum += c.lastHP - w.HP; c.dmgTimer = 1.2f; }
        c.lastHP = w.HP;
        c.ghostPct = c.dmgTimer > 0.7f ? c.ghostPct : Mathf.MoveTowards(c.ghostPct, pct, dt * 0.5f);
        SetEdgeFill(c.ghost, c.ghostImg, fromRight, Mathf.Max(c.ghostPct, pct), 3f);
        c.hpNum.text = Mathf.CeilToInt(w.HP).ToString();
        string status = w.eliminated ? " (LOẠI)" : w.waiting ? " (CHỜ TAG)" : "";
        c.name.text = w.displayName + status;
        c.name.color = (w.eliminated || w.waiting) ? new Color(0.7f, 0.7f, 0.7f) : Color.white;
        if (c.dmgTimer > 0f)
        {
            c.dmgTimer -= dt;
            if (c.dmgSum >= 1f) c.dmg.text = "-" + Mathf.RoundToInt(c.dmgSum);
            float k = Mathf.Clamp01(c.dmgTimer / 1.2f);
            c.dmg.rectTransform.anchoredPosition = new Vector2(0f, -30f - (1f - k) * 30f);
            var col = c.dmg.color; col.a = Mathf.Clamp01(k * 2f); c.dmg.color = col;
            if (c.dmgTimer <= 0f) { c.dmg.text = ""; c.dmgSum = 0f; }
        }

        // Thăng bằng
        SetEdgeFill(c.balFill, c.balImg, fromRight, w.BalancePct, 2f);
        c.balImg.color = w.BalancePct < 0.25f ? new Color(1f, 0.4f, 0.3f) : new Color(0.3f, 0.75f, 1f);

        // Thanh phụ: counter / gượng dậy
        bool cw = w.cwActive;
        float rec = w.RecoverPct;
        bool showSub = cw || rec > 0.01f;
        if (c.sub.activeSelf != showSub) c.sub.SetActive(showSub);
        if (!showSub) return;
        SetEdgeFill(c.recFill, c.recImg, fromRight, rec, 1f);
        c.cwZone.enabled = c.cwDot.enabled = cw;
        if (!cw) return;
        float width = w.CounterWidth, cc = w.CounterCenter, p = w.CounterDot;
        var zr = c.cwZone.rectTransform;
        zr.anchorMin = new Vector2(Mathf.Clamp01(cc - width * 0.5f), 0f);
        zr.anchorMax = new Vector2(Mathf.Clamp01(cc + width * 0.5f), 1f);
        zr.offsetMin = Vector2.zero; zr.offsetMax = Vector2.zero;
        var dr = c.cwDot.rectTransform;
        dr.anchorMin = dr.anchorMax = new Vector2(p, 0.5f);
        dr.anchoredPosition = Vector2.zero;
        c.cwDot.color = w.CounterLocked ? new Color(0.5f, 0.5f, 0.5f) : new Color(1f, 0.9f, 0.15f);
    }
}
