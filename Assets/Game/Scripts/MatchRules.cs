using UnityEngine;

// Luật trận chọn trước khi vào đấu (lưu bằng PlayerPrefs). Mặc định = cách chơi cũ.
public static class MatchRules
{
    // u39: luật Outside (thay Count out cũ None / Win / Eliminate)
    public static readonly string[] CountOutNames = { "None", "Eliminate", "10 count", "20 count" };
    public const int OutNone = 0, OutEliminate = 1, OutCount10 = 2, OutCount20 = 3;
    public static readonly string[] TeamNames = { "Single", "Tornado", "Tag" };
    public static readonly bool[] TeamEnabled = { true, true, true };       // Tornado: các đội cùng trong đài · Tag: mỗi đội 1 người trong đài, đồng đội chờ ngoài apron (tối đa 4 đội)
    public static readonly string[] ScoreNames = { "First fall", "2-3", "Ironman", "None" };
    public static readonly int[] TimeLimits = { 0, 180, 300, 600, 900, 1800 };   // giây, 0 = không giới hạn

    const int ScoreFirstFall = 0, ScoreTwoOfThree = 1, ScoreIronman = 2, ScoreNone = 3;

    static bool GetB(string k, bool def) { return PlayerPrefs.GetInt(k, def ? 1 : 0) == 1; }
    static void SetB(string k, bool v) { PlayerPrefs.SetInt(k, v ? 1 : 0); PlayerPrefs.Save(); }
    static int GetI(string k, int def, int max) { return Mathf.Clamp(PlayerPrefs.GetInt(k, def), 0, max); }
    static void SetI(string k, int v) { PlayerPrefs.SetInt(k, v); PlayerPrefs.Save(); }

    // Thắng bằng
    public static bool Pin { get { return GetB("rule_pin", true); } set { SetB("rule_pin", value); } }
    public static bool TapOut { get { return GetB("rule_tap", true); } set { SetB("rule_tap", value); } }
    public static bool RopeBreak { get { return GetB("rule_ropebreak", true); } set { SetB("rule_ropebreak", value); } }   // u41
    // Knock-out: hết máu = thua fall ngay / hết máu + nằm sàn thì đếm 10
    public static bool KoNoHealth { get { return GetB("rule_ko_hp", false); } set { SetB("rule_ko_hp", value); } }
    public static bool KoTenCount { get { return GetB("rule_ko_10", false); } set { SetB("rule_ko_10", value); } }
    // Outside: 0 none · 1 eliminate (bị ném / rơi ra sàn ngoài = bị loại) · 2 đếm 10 · 3 đếm 20 (đếm đủ = thua fall)
    // Luật cũ (rule_countout: 0 none, 1 win, 2 eliminate) tự chuyển: none -> none, còn lại -> 10 count
    public static int CountOut
    {
        get
        {
            if (!PlayerPrefs.HasKey("rule_outside"))
            {
                int old = GetI("rule_countout", 1, 2);
                SetI("rule_outside", old == 0 ? OutNone : OutCount10);
            }
            return GetI("rule_outside", OutCount10, 3);
        }
        set { SetI("rule_outside", Mathf.Clamp(value, 0, 3)); }
    }
    public static int OutLimit => CountOut == OutCount20 ? 20 : 10;               // số đếm ra ngoài
    public static int OutWarn => CountOut == OutCount20 ? 15 : 7;                 // AI bắt đầu chạy về đài
    public static bool OutCounting => CountOut == OutCount10 || CountOut == OutCount20;

    // u39: màn ARENA - đồ vật theo 2 cột (Weapon / Furniture). Thêm loại mới ở CUỐI mỗi danh sách.
    // u42: đồ vật đợt 2. Weapon: Ghế gập, Kendo, Búa, Nắp thùng. Furniture: Bàn gỗ, Bàn kính, Bàn bình luận (tối đa 1), Bậc thép (tối đa 4), Thùng rác, Thang.
    public static readonly string[] WeaponTypes = { "Ghế gập", "Kendo", "Búa", "Nắp thùng" };
    public static readonly string[] FurnitureTypes = { "Bàn gỗ", "Bàn kính", "Bàn bình luận", "Bậc thép", "Thùng rác", "Thang" };
    static readonly int[] WeaponMax = { MaxChairs, 4, 2, 4 };
    static readonly int[] FurnitureMax = { MaxTables, 2, 1, 4, 4, 2 };
    static readonly int[] FurnitureDef = { 0, 1, 1, 2, 0, 0 };   // u47: mặc định 1 bàn kính (ban công), 1 bàn bình luận (gần ramp), 2 bậc thép (giữa 2 cạnh có lối vào)
    // u47: lồng 0 Không · 1 Lồng thép · 2 Hell in a Cell
    public static readonly string[] CageNames = { "Không", "Lồng thép", "Hell in a Cell" };
    public static int Cage { get { return GetI("rule_cage", 0, 2); } set { SetI("rule_cage", Mathf.Clamp(value, 0, 2)); } }
    public static readonly PropKind[] WeaponKinds = { PropKind.Chair, PropKind.Kendo, PropKind.Hammer, PropKind.Lid };
    public static readonly PropKind[] FurnitureKinds = { PropKind.Table, PropKind.GlassTable, PropKind.CommentaryTable, PropKind.Steps, PropKind.TrashCan, PropKind.Ladder };
    public static int ArenaCount(bool weapon, int type)
    {
        if (type == 0) return weapon ? Chairs : Tables;
        int max = ArenaMax(weapon, type);
        return max <= 0 ? 0 : GetI((weapon ? "arena_w_" : "arena_f_") + type, weapon ? 0 : FurnitureDef[type], max);
    }
    public static int ArenaMax(bool weapon, int type)
    {
        var a = weapon ? WeaponMax : FurnitureMax;
        return type >= 0 && type < a.Length ? a[type] : 0;
    }
    public static void SetArenaCount(bool weapon, int type, int v)
    {
        if (type == 0) { if (weapon) Chairs = v; else Tables = v; return; }
        SetI((weapon ? "arena_w_" : "arena_f_") + type, Mathf.Clamp(v, 0, ArenaMax(weapon, type)));
    }
    public static int CountOf(PropKind k)
    {
        int i = System.Array.IndexOf(WeaponKinds, k);
        if (i >= 0) return ArenaCount(true, i);
        i = System.Array.IndexOf(FurnitureKinds, k);
        return i >= 0 ? ArenaCount(false, i) : 0;
    }
    // Các dòng đang hiện trong cột (loại nào có số lượng > 0 luôn hiện)
    public static System.Collections.Generic.List<int> ArenaRows(bool weapon)
    {
        var l = new System.Collections.Generic.List<int>();
        string s = PlayerPrefs.GetString(weapon ? "arena_w_rows" : "arena_f_rows", "0");
        int n = (weapon ? WeaponTypes : FurnitureTypes).Length;
        foreach (var part in s.Split(','))
            if (int.TryParse(part, out int k) && k >= 0 && k < n && !l.Contains(k)) l.Add(k);
        for (int k = 0; k < n; k++) if (ArenaCount(weapon, k) > 0 && !l.Contains(k)) l.Add(k);
        return l;
    }
    public static void SetArenaRows(bool weapon, System.Collections.Generic.List<int> rows)
    {
        PlayerPrefs.SetString(weapon ? "arena_w_rows" : "arena_f_rows", string.Join(",", rows));
        PlayerPrefs.Save();
    }
    // Số người / đội trong trận: chọn ở tab CHỌN ĐÔ VẬT (Roster.Picks), không còn đặt ở đây
    // Team: 0 Single · 1 Tornado · 2 Tag
    public static int Team { get { return GetI("rule_team", 0, 2); } set { SetI("rule_team", value); } }
    public static bool IsTornado { get { return Team == 1; } }
    public static bool IsTag { get { return Team == 2; } }
    // Score: 0 first fall · 1 2-3 · 2 ironman · 3 none
    public static int Score { get { return GetI("rule_score", 0, 3); } set { SetI("rule_score", value); } }
    public static int TimeLimitIndex { get { return GetI("rule_time", 0, TimeLimits.Length - 1); } set { SetI("rule_time", value); } }

    public static bool IsFirstFall { get { return Score == ScoreFirstFall; } }
    public static bool IsTwoOfThree { get { return Score == ScoreTwoOfThree; } }
    public static bool IsNoScore { get { return Score == ScoreNone; } }

    // Ironman mà không đặt giờ thì mặc định 10 phút
    public static int TimeLimitSeconds
    {
        get
        {
            int s = TimeLimits[TimeLimitIndex];
            return s == 0 && Score == ScoreIronman ? 600 : s;
        }
    }

    public static string TimeLimitLabel(int idx)
    {
        int s = TimeLimits[Mathf.Clamp(idx, 0, TimeLimits.Length - 1)];
        return s == 0 ? "Không giới hạn" : (s / 60) + " phút";
    }

    // u36: đồ vật đặt sẵn ngoài đài (mỗi fall đặt lại) + luật DQ (đánh trúng bằng ghế = thua fall)
    public const int MaxChairs = 8, MaxTables = 4;
    public static int Chairs { get { return GetI("rule_chairs", 2, MaxChairs); } set { SetI("rule_chairs", Mathf.Clamp(value, 0, MaxChairs)); } }
    public static int Tables { get { return GetI("rule_tables", 1, MaxTables); } set { SetI("rule_tables", Mathf.Clamp(value, 0, MaxTables)); } }
    public static bool DQ { get { return GetB("rule_dq", false); } set { SetB("rule_dq", value); } }

    public static bool CanEndFall { get { return Pin || TapOut || KoNoHealth || KoTenCount || CountOut != 0; } }
}
