using System.Collections.Generic;
using UnityEngine;

// Roster: danh sách đô vật (tạm thời 10 người mặc định), sửa được ở màn Roster.
// Lựa chọn người vào trận (theo cột / đội) cũng lưu ở đây. Tất cả lưu bằng PlayerPrefs.
public static class Roster
{
    public const int Size = 20;          // số đô vật trong roster (u49: 10 -> 20; 10 người thêm = "Player" cơ bản)
    public const int PlainFrom = 10;     // u49: từ số 11 trở đi là đô vật cơ bản để người dùng tự chỉnh
    public const int MaxInMatch = MatchManager.MaxFighters;   // tối đa 10 người trong một trận
    public const int Columns = 4;        // 4 cột = 4 đội
    const string SaveKey = "roster_v1";
    const string PicksKey = "roster_picks_v1";
    const string PlayerKey = "roster_player_v1";
    const string SelKey = "roster_sel_v1";

    public static readonly string[] DefaultNames =
        { "Thần Sấm", "Hắc Hổ", "Bão Táp", "Gấu Xám", "Rồng Lửa", "Mặt Nạ Bạc", "Sói Đêm", "Đại Bàng", "Thiết Quyền", "Bạch Xà" };
    public static readonly string[] TeamNames = { "ĐỘI 1", "ĐỘI 2", "ĐỘI 3", "ĐỘI 4" };
    public static readonly Color[] TeamColors =
    {
        new Color(0.85f, 0.2f, 0.2f), new Color(0.2f, 0.45f, 0.95f), new Color(0.15f, 0.65f, 0.3f), new Color(0.9f, 0.7f, 0.1f)
    };

    [System.Serializable]
    class SaveData { public List<WrestlerProfile> list = new List<WrestlerProfile>(); }

    public class Pick { public int idx, col; }

    static List<WrestlerProfile> list;
    public static List<WrestlerProfile> List { get { if (list == null) Load(); return list; } }
    public static readonly List<Pick> Picks = new List<Pick>();
    public static int PlayerIdx = 0;     // người chơi điều khiển đô vật nào (chỉ số trong roster)
    public static int Selected = 0;      // đô vật đang chọn ở màn Roster (để xem / sửa)

    public static WrestlerProfile Get(int i) { return List[Mathf.Clamp(i, 0, List.Count - 1)]; }

    public static void Load()
    {
        list = new List<WrestlerProfile>();
        string s = PlayerPrefs.GetString(SaveKey, "");
        if (!string.IsNullOrEmpty(s))
        {
            try
            {
                var d = JsonUtility.FromJson<SaveData>(s);
                if (d != null && d.list != null) list = d.list;
            }
            catch { }
        }
        // Thiếu người (lần đầu chạy): tạo đô vật mặc định. Người số 1 lấy hồ sơ đã tạo trước đây (nếu có).
        for (int i = list.Count; i < Size; i++) list.Add(i == 0 ? WrestlerProfile.Load() : MakeDefault(i));
        foreach (var p in list) p.Sanitize();
        MigrateShapes();
        MigrateHeads();   // u38
        MigratePants();   // u40
        LoadPicks();
        Selected = Mathf.Clamp(PlayerPrefs.GetInt(SelKey, 0), 0, list.Count - 1);
        Save();
    }

    public static void Save()
    {
        if (list == null) return;
        var d = new SaveData { list = list };
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(d));
        PlayerPrefs.SetInt(SelKey, Selected);
        PlayerPrefs.Save();
    }

    // Đô vật mặc định số i: ngoại hình + chỉ số + đòn tủ ngẫu nhiên nhưng cố định (luôn giống nhau mỗi lần tạo lại)
    public static WrestlerProfile MakeDefault(int i)
    {
        if (i >= PlainFrom)   // u49: đô vật cơ bản: tên "Player", nam, quần xì xám mặc định, không áo / giày, chỉ số 75, bộ đòn mặc định
        {
            var q = new WrestlerProfile();
            q.name = "Player";
            q.gender = 0;
            q.pants = 0;
            q.Sanitize();
            return q;
        }
        var old = Random.state;
        Random.InitState(7919 + i * 131);
        var p = new WrestlerProfile();
        p.RandomizeLooks();
        p.RandomizeStats();
        p.finisherMove = Random.Range(0, MoveDef.All.Length);
        p.name = DefaultNames[Mathf.Clamp(i, 0, DefaultNames.Length - 1)];
        if (i == 9) { p.gender = 1; p.hairStyle = 3; }   // Bạch Xà: nữ
        DefaultShape(p, i);
        DefaultHead(p, i);   // u38
        DefaultPants(p, i);  // u40
        Random.state = old;
        p.Sanitize();
        return p;
    }

    // u44: dáng người hợp tên cho đô vật mặc định = Cân nặng + Cơ bắp (đổi từ bảng 4 dáng u32 theo công thức). Nữ bỏ qua.
    //            Cân nặng  Cơ bắp
    static readonly float[,] DefaultBuilds =
    {
        { 0f,    0f   },   // 0 Thần Sấm (hồ sơ người chơi, không đổi)
        { 0f,    0.7f },   // 1 Hắc Hổ: cơ bắp
        { -0.3f, 0.3f },   // 2 Bão Táp: gầy săn chắc
        { 0.7f,  0f   },   // 3 Gấu Xám: béo (cũ: Rất béo 0.7)
        { 0f,    0.5f },   // 4 Rồng Lửa: cơ bắp vừa
        { -0.4f, 0f   },   // 5 Mặt Nạ Bạc: gầy
        { -0.7f, 0f   },   // 6 Sói Đêm: rất gầy
        { 0.2f,  0f   },   // 7 Đại Bàng: hơi béo
        { 0f,    1f   },   // 8 Thiết Quyền: cơ bắp tối đa
        { 0f,    0f   },   // 9 Bạch Xà: nữ, bỏ qua
    };
    static void DefaultShape(WrestlerProfile p, int i)
    {
        if (i <= 0 || i >= DefaultBuilds.GetLength(0) || p.gender != 0) { p.SetBuild(0f, 0f); return; }
        p.SetBuild(DefaultBuilds[i, 0], DefaultBuilds[i, 1]);
    }

    // u44: roster đã lưu: gán dáng mặc định (Cân nặng + Cơ bắp) MỘT LẦN cho đô vật nam còn tên mặc định (cờ mới roster_builds_v2)
    static void MigrateShapes()
    {
        if (PlayerPrefs.GetInt("roster_builds_v2", 0) != 0) return;
        for (int i = 1; i < list.Count && i < DefaultNames.Length; i++)
        {
            var p = list[i];
            if (p.gender == 0 && p.name == DefaultNames[i])
            {
                DefaultShape(p, i);
                Debug.Log("[Roster] " + p.name + ": Cân nặng " + p.weight.ToString("0.0") + ", Cơ bắp " + p.muscle.ToString("0.0"));
            }
        }
        PlayerPrefs.SetInt("roster_builds_v2", 1);
    }

    // u38: kiểu đầu hợp tên cho đô vật mặc định (nữ bỏ qua). Thứ tự: tóc, đuôi, râu, màu tóc, màu râu, mặt già, mắt, tròng, mặt nạ...
    static void DefaultHead(WrestlerProfile p, int i)
    {
        if (p.gender != 0) return;
        switch (i)
        {
            case 0: p.SetHead(4, 0, 7, "#E0B020", "#C89818", 0f, 0, "#2F6FB0", tip: "#FFFFFF"); break;            // Thần Sấm: dựng ngắn vàng, ngọn trắng, râu dê
            case 1: p.SetHead(1, 0, 1, "#141414", "#141414", 0f, 0, "#D8A020"); break;                              // Hắc Hổ: đầu đinh, quai nón, tròng vàng
            case 2: p.SetHead(6, 1, 0, "#B8BCC4", null, 0f, 0, "#7A8A9A"); break;                                   // Bão Táp: dài vuốt + đuôi dài, bạc
            case 3: p.SetHead(0, 0, 5, "#5A3A22", "#5A3A22", 0.8f, 0, "#3B2414"); break;                            // Gấu Xám: trọc, râu dài rậm, mặt già
            case 4: p.SetHead(2, 0, 0, "#C0201A", null, 0f, 4, "#FF3020"); break;                                   // Rồng Lửa: mohawk đỏ, mắt Red
            case 5: p.SetHead(0, 0, 0, "#202020", null, 0f, 0, "#5A3A22", 1, "#C8CCD2", "#151515", "#2060D0"); break; // Mặt Nạ Bạc: LuchaHood bạc
            case 6: p.SetHead(0, 0, 0, "#101010", null, 0f, 5, "#FFD000", 2, "#151515", "#3A3A40", "#9A9EA4"); break; // Sói Đêm: HalfHood đen, mắt Demon vàng
            case 7: p.SetHead(5, 0, 3, "#6A4420", "#6A4420", 0f, 0, "#3E8A4A"); break;                              // Đại Bàng: rẽ ngôi nâu, móng ngựa
            case 8: p.SetHead(1, 0, 4, "#8A8A8A", "#8A8A8A", 0.6f, 0, "#5A3A22"); break;                            // Thiết Quyền: đầu đinh xám, râu vòng, mặt già
        }
    }

    // Roster đã lưu từ trước u38: gán kiểu đầu MỘT LẦN cho đô vật còn tên mặc định (nam)
    static void MigrateHeads()
    {
        if (PlayerPrefs.GetInt("roster_head_v1", 0) != 0) return;
        for (int i = 0; i < list.Count && i < DefaultNames.Length; i++)
        {
            var p = list[i];
            if (p.gender == 0 && p.name == DefaultNames[i]) { DefaultHead(p, i); p.Sanitize(); }
        }
        PlayerPrefs.SetInt("roster_head_v1", 1);
    }

    // u40: quần hợp tên cho đô vật mặc định (nữ bỏ qua). Loại: 1 Bó-xì, 2 Bó-ngắn, 3 Bó-giữa đùi, 4 Bó-qua gối, 5 Bó-dài,
    // 6 Rộng-ngắn, 7 Rộng-giữa đùi, 8 Rộng-qua gối, 9 Rộng-dài. Màu: Main / Trim (viền) / Detail (sọc bên).
    static void DefaultPants(WrestlerProfile p, int i)
    {
        if (p.gender != 0) return;
        switch (i)
        {
            // u41: kiểu quần, màu chính, chất liệu, hoạ tiết 1 + màu, hoạ tiết 2 + màu
            case 0: p.SetPants(2, "#1A3A8C", "Plain", "Kawada", "#FFD000"); break;                        // Thần Sấm: bó ngắn xanh đậm, sọc vàng
            case 1: p.SetPants(1, "#151515", "Stripe", "Square", "#E07010"); break;                       // Hắc Hổ: quần xì đen vằn, cam
            case 2: p.SetPants(8, "#3A4A5A", "Jeans", "Wing", "#C8D0D8"); break;                          // Bão Táp: rộng qua gối jeans xám xanh, cánh bạc
            case 3: p.SetPants(9, "#5A4030", "Jeans"); break;                                             // Gấu Xám: rộng dài jeans nâu
            case 4: p.SetPants(5, "#B01010", "Flame", "Kawada", "#FFD000"); break;                        // Rồng Lửa: bó dài đỏ lửa, sọc vàng
            case 5: p.SetPants(3, "#C8CCD2", "Plain", "Eagle", "#2060D0", "Kawada", "#151515"); break;    // Mặt Nạ Bạc: bạc, đại bàng xanh + sọc đen
            case 6: p.SetPants(7, "#101010", "Military", "Square", "#FFD000"); break;                     // Sói Đêm: rộng giữa đùi rằn ri đen, vàng
            case 7: p.SetPants(4, "#F2F2F2", "Plain", "Eagle", "#D4A020", "Wing", "#8A5A20"); break;      // Đại Bàng: trắng, đại bàng vàng đồng + cánh nâu
            case 8: p.SetPants(6, "#4A4E54", "Japan", "Kawada", "#C02020"); break;                        // Thiết Quyền: rộng ngắn xám thép Japan, sọc đỏ
        }
    }

    // Roster đã lưu từ trước u41: gán quần MỘT LẦN cho đô vật nam còn tên mặc định (u41: cờ mới v2 - chất liệu + hoạ tiết)
    static void MigratePants()
    {
        if (PlayerPrefs.GetInt("roster_pants_v2", 0) != 0) return;
        for (int i = 0; i < list.Count && i < DefaultNames.Length; i++)
        {
            var p = list[i];
            if (p.gender == 0 && p.name == DefaultNames[i]) { DefaultPants(p, i); p.Sanitize(); Debug.Log("[Roster] " + p.name + ": quần mặc định " + CharacterPants.Names[p.pants]); }
        }
        PlayerPrefs.SetInt("roster_pants_v2", 1);
    }

    // ----- Lựa chọn người vào trận -----
    static void LoadPicks()
    {
        Picks.Clear();
        string s = PlayerPrefs.GetString(PicksKey, "0:0,1:1");
        foreach (var part in s.Split(','))
        {
            var kv = part.Split(':');
            int idx, col;
            if (kv.Length != 2 || !int.TryParse(kv[0], out idx) || !int.TryParse(kv[1], out col)) continue;
            if (idx < 0 || idx >= list.Count || ColOf(idx) >= 0 || Picks.Count >= MaxInMatch) continue;
            Picks.Add(new Pick { idx = idx, col = Mathf.Clamp(col, 0, Columns - 1) });
        }
        PlayerIdx = PlayerPrefs.GetInt(PlayerKey, 0);
        FixPlayer();
    }

    public static void SavePicks()
    {
        var parts = new List<string>();
        foreach (var p in Picks) parts.Add(p.idx + ":" + p.col);
        PlayerPrefs.SetString(PicksKey, string.Join(",", parts));
        PlayerPrefs.SetInt(PlayerKey, PlayerIdx);
        PlayerPrefs.Save();
    }

    // Cột (đội) của đô vật idx; -1 = chưa được chọn
    public static int ColOf(int idx)
    {
        foreach (var p in Picks) if (p.idx == idx) return p.col;
        return -1;
    }

    // Bấm tên trong roster: chưa chọn thì thêm vào cột col, đã chọn thì bỏ ra. Trả về lời nhắn lỗi (null = được).
    public static string Toggle(int idx, int col)
    {
        for (int i = 0; i < Picks.Count; i++)
            if (Picks[i].idx == idx) { Picks.RemoveAt(i); FixPlayer(); SavePicks(); return null; }
        if (Picks.Count >= MaxInMatch) return "Tối đa " + MaxInMatch + " người trong một trận";
        Picks.Add(new Pick { idx = idx, col = Mathf.Clamp(col, 0, Columns - 1) });
        FixPlayer();
        SavePicks();
        return null;
    }

    public static void SetPlayer(int idx)
    {
        if (ColOf(idx) < 0) return;
        PlayerIdx = idx;
        SavePicks();
    }

    // Người chơi phải là một trong những người được chọn; không thì lấy người chọn đầu tiên
    static void FixPlayer()
    {
        if (Picks.Count == 0) return;
        if (ColOf(PlayerIdx) < 0) PlayerIdx = Picks[0].idx;
    }

    // Đội (cột) có người, theo thứ tự cột
    public static List<int> UsedColumns()
    {
        var cols = new List<int>();
        for (int c = 0; c < Columns; c++)
            foreach (var p in Picks) if (p.col == c) { cols.Add(c); break; }
        return cols;
    }

    // Kiểm tra trước khi vào trận. teamMode = thể thức Tornado / Tag. Trả về lỗi hoặc null.
    public static string Validate(bool teamMode)
    {
        if (Picks.Count < 2) return "Chọn ít nhất 2 đô vật";
        if (teamMode && UsedColumns().Count < 2) return "Cần ít nhất 2 đội có người";
        return null;
    }
}
