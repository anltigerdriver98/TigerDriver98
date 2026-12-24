using UnityEngine;

// Thông tin một đô vật: tên, ngoại hình, chỉ số, đòn tủ. Lưu trong máy bằng PlayerPrefs.
[System.Serializable]
public class WrestlerProfile
{
    public const int TotalPoints = 300;   // (cũ, đợt 1 đã bỏ giới hạn tổng) mỗi chỉ số nhập tự do 50-100, mặc định 75
    public const int MinStat = 50;
    public const int MaxStat = 100;
    public const int StatStep = 1;   // đợt 1: nhập số trực tiếp, bước 1 (cũ 5)
    const string SaveKey = "player_profile_v1";

    public string name = "Thần Sấm";
    public int gender = 0, hairStyle = 6;
    // u32: 4 dáng người (blendshape của nhân vật nam), 0-1, mặc định 0. Hồ sơ cũ thiếu thì tự là 0.
    // u44 (20/12): CHỈ còn dùng để đổi hồ sơ cũ sang 3 trục (Chiều cao · Cân nặng · Cơ bắp). 4 blendshape tính từ weight / muscle (ShapeValues).
    public float shapeThin, shapeMuscular, shapeFat, shapeObese;
    // u44: Cân nặng -1 (gầy nhất) .. 0 (bình thường) .. +1 (rất béo); Cơ bắp 0..1
    public float weight, muscle;
    public int buildVer;   // 0 = hồ sơ cũ (chưa đổi sang 3 trục)
    public int skin = 1, trunks = 0, boots = 0, hair = 1;
    public int height = 2, bulk = 1;
    public int strength = 75, speed = 75, stamina = 75, skill = 75;
    public int finisher = 0;   // (cũ, không còn dùng)
    public int finisherMove = -1;   // Đòn tủ (Finisher): chỉ số trong MoveDef.All; -1 = chưa chọn
    public int[] moves;
    public int[] rearMoves;    // [hướng*3 + nút] -> MoveDef.AllRear
    public bool groundV2;      // u56: đã chia đòn khoá mới cho nút Z / X
    public int[] groundMoves;  // [phía*3 + ô]   -> MoveDef.AllGround
    public int bigAttack;      // MoveDef.AllBig (S + A)
    public int runningAttack = -1;   // MoveDef.AllRunning (chạy + A). -1 = hồ sơ cũ, tự chuyển trong Sanitize
    public int counterMove;    // MoveDef.AllCounter
    public int groundStrike;   // MoveDef.AllGroundStrike (A cạnh đối thủ nằm)
    public int topDown;        // MoveDef.AllTopDown (từ góc đài, đối thủ nằm)
    public int topStand;       // MoveDef.AllTopStand (từ góc đài, đối thủ đứng)
    public int topGrab = -1;   // u58: từ trên cao + S, đối thủ đứng -> MoveDef.AllTopGrab (-1 = hồ sơ cũ: tự chuyển)
    public int cornerStand;    // u34: Đ dựa góc, A khi đứng gần -> MoveDef.AllCornerStand (hồ sơ cũ thiếu = 0)
    public int runDown;        // u57: chạy + A khi đối thủ NẰM -> MoveDef.AllRunDown (hồ sơ cũ thiếu = 0 Running Leg Drop)
    public string specialStrike = "";   // u57: đòn strike Special, lưu theo TÊN (trống = lấy theo ô Big)
    public int outDive;        // u53: chạy + Z + A, Đ đứng ngoài đài -> MoveDef.AllOutDive (hồ sơ cũ thiếu = 0 Suicide Dive)
    public int cornerRun;      // u34: Đ dựa góc, chạy + A -> MoveDef.AllCornerRun
    // u38: bộ phận đầu (nhân vật NAM). headVer 0 = hồ sơ trước u38 -> Sanitize chuyển tóc cũ sang kiểu mới.
    public int headVer;
    public int hair2;            // CharacterHead.HairNames: Trọc, Đầu đinh, Mohawk, Vuốt ngược, Dựng ngắn, Rẽ ngôi, Dài vuốt, Dreadlocks
    public int tail;             // CharacterHead.TailNames
    public int beard;            // CharacterHead.BeardNames
    public string hairHex = "", hairTipHex = "#E8E8E8", beardHex = "";
    public float faceAged;       // mặt già 0-1
    public int eyeType;          // CharacterHead.EyeNames (6 = None)
    public string irisHex = "#5A3A22";
    public int mask1, mask2;     // CharacterHead.MaskNames (0 = không)
    public string mask1Main = CharacterHead.MaskMainDef, mask1Trim = CharacterHead.MaskTrimDef, mask1Detail = CharacterHead.MaskDetailDef;
    public string mask2Main = CharacterHead.MaskMainDef, mask2Trim = CharacterHead.MaskTrimDef, mask2Detail = CharacterHead.MaskDetailDef;
    public string mask1Color4 = "#FFFFFF", mask2Color4 = "#FFFFFF";   // u51: màu 4 (chỉ Paint - Flame)
    // CŨ (u50): face paint riêng. u51 gộp vào mask1 / mask2; Sanitize tự chuyển hồ sơ cũ rồi đặt về 0.
    public int facePaint;
    public string paint1 = "#FFFFFF", paint2 = "#FFFFFF", paint3 = "#FFFFFF", paint4 = "#FFFFFF";
    public int cornerTop = -1; // u39: Đ dựa góc + S = đưa lên cột rồi ra 1 đòn -> MoveDef.AllCornerTop (-1 = hồ sơ cũ: lấy ô A cũ)
    public int finisherRear = -1;   // u39: đòn tủ SAU LƯNG -> MoveDef.AllRear (-1 = chưa chọn)
    // u40: quần nam (CharacterPants.Names, 0 = không mặc quần rời: dùng màu quần vẽ trên da như cũ)
    // u41: màu chính + chất liệu (tên ảnh MAT_xxx) + 2 ô hoạ tiết (tên ảnh PAT_xxx) + màu hoạ tiết. Lưu theo TÊN (thêm ảnh mới không lệch).
    public int pants;
    public string pantsMain = CharacterPants.DefHex;
    // u49: áo + giày nam (CharacterWear), 0 = không mặc; chỉ màu chính
    public int top = 0, bootType = 0;   // ("boots" cũ = màu giày khối cũ, không dùng)
    public string topHex = CharacterWear.DefHex, bootsHex = CharacterWear.DefHex;
    // u52: phụ kiện tay (2 ô) và chân (2 ô), đeo cả 2 bên: CharacterWear.ArmNames / LegNames (0 = None); màu chính + màu miếng đệm
    public int arm1, arm2, leg1, leg2;
    public string arm1Hex = CharacterWear.DefHex, arm2Hex = CharacterWear.DefHex, leg1Hex = CharacterWear.DefHex, leg2Hex = CharacterWear.DefHex;
    public string arm1Pad = CharacterWear.PadHex, arm2Pad = CharacterWear.PadHex, leg1Pad = CharacterWear.PadHex, leg2Pad = CharacterWear.PadHex;
    // u53: phụ kiện thân trên + đầu, lưu theo TÊN món (CharacterWear.Slots); accHex = 7 ô x 3 màu
    public string accArmor = "None", accNeck = "None", accBack = "None", accHead = "None", accEars = "None", accEyes = "None", accMouth = "None";
    public string[] accHex = new string[21];   // null / sai = màu mặc định (Sanitize)
    public string GetAcc(int s) => (s == 0 ? accArmor : s == 1 ? accNeck : s == 2 ? accBack : s == 3 ? accHead : s == 4 ? accEars : s == 5 ? accEyes : accMouth) ?? "None";
    public void SetAcc(int s, string v)
    {
        switch (s) { case 0: accArmor = v; break; case 1: accNeck = v; break; case 2: accBack = v; break; case 3: accHead = v; break; case 4: accEars = v; break; case 5: accEyes = v; break; default: accMouth = v; break; }
    }
    public string topPat2 = "None", topPat2Hex = "#FFFFFF", topPat3 = "None", topPat3Hex = "#FFFFFF";   // u57: ô 2, ô 3 (tô chồng lên ô 1)
    public string topPat = "None", topPatHex = "#FFFFFF";   // u56: hoạ tiết áo (CharacterWear.TopPats)
    public int tattooChest;    // u54: CharacterHead.ChestTattoos (0 = None)
    public string tattooChestHex = CharacterHead.TattooDef;
    public string pantsMat = CharacterPants.MatDef;
    public string pantsPat1 = CharacterPants.PatNone, pantsPat2 = CharacterPants.PatNone;
    public string pantsPat1Hex = CharacterPants.PatDefHex, pantsPat2Hex = CharacterPants.PatDefHex;
    public int runGrabRear;    // u58: chạy + S khi đối thủ quay lưng -> MoveDef.AllRunGrabRear (hồ sơ cũ thiếu = 0 Face Plant)
    public int runGrab = 1;    // u37: chạy + S -> MoveDef.AllRunGrab (mặc định Running - Hurricanrana; hồ sơ cũ thiếu = 0 Cross Body)
    public int[] cornerMoves;  // Đ ngồi trên dây góc: [A, Z, X] -> MoveDef.AllCornerTop   // bộ đòn vật trước mặt: [hướng*3 + nút] -> chỉ số trong MoveDef.All

    public static readonly Color[] Skins =
    {
        new Color(1f, 0.86f, 0.74f), new Color(0.93f, 0.74f, 0.6f), new Color(0.8f, 0.6f, 0.45f),
        new Color(0.62f, 0.44f, 0.31f), new Color(0.45f, 0.3f, 0.2f), new Color(0.3f, 0.2f, 0.14f)
    };
    public static readonly Color[] Outfit =
    {
        new Color(0.85f, 0.12f, 0.12f), new Color(0.12f, 0.12f, 0.4f), new Color(0.15f, 0.45f, 0.95f),
        new Color(0.1f, 0.6f, 0.25f), new Color(0.95f, 0.8f, 0.15f), new Color(0.95f, 0.5f, 0.1f),
        new Color(0.55f, 0.2f, 0.75f), new Color(0.95f, 0.4f, 0.7f), new Color(0.08f, 0.08f, 0.08f),
        new Color(0.92f, 0.92f, 0.92f)
    };
    public static readonly string[] OutfitNames = { "Đỏ", "Xanh đậm", "Xanh dương", "Xanh lá", "Vàng", "Cam", "Tím", "Hồng", "Đen", "Trắng" };
    public static readonly Color[] Hairs =
    {
        new Color(0.05f, 0.05f, 0.05f), new Color(0.35f, 0.2f, 0.1f), new Color(0.95f, 0.8f, 0.2f),
        new Color(0.75f, 0.15f, 0.1f), new Color(0.85f, 0.85f, 0.85f), new Color(0.2f, 0.5f, 0.95f), new Color(0.9f, 0.4f, 0.75f)
    };
    public static readonly string[] HairNames = { "Đen", "Nâu", "Vàng", "Đỏ", "Bạc", "Xanh", "Hồng" };
    public static readonly string[] SkinNames = { "Rất sáng", "Sáng", "Trung bình", "Ngăm", "Nâu", "Nâu đậm" };
    public static readonly string[] HeightNames = { "Rất thấp", "Thấp", "Vừa", "Cao", "Rất cao" };
    public static readonly float[] HeightScale = { 0.88f, 0.94f, 1f, 1.06f, 1.12f };
    public static readonly string[] BulkNames = { "Gầy", "Vừa", "Lực lưỡng", "Khổng lồ" };
    public static readonly float[] BulkScale = { 0.86f, 1f, 1.13f, 1.27f };

    public static readonly string[] CpuNames = { "Hắc Hổ", "Bão Táp", "Gấu Xám", "Rồng Lửa", "Mặt Nạ Bạc", "Sói Đêm", "Đại Bàng", "Thiết Quyền" };

    public int PointsLeft => TotalPoints - strength - speed - stamina - skill;

    public Color SkinColor => Skins[skin];
    public Color TrunksColor => Outfit[trunks];
    public Color BootsColor => Outfit[boots];
    public Color HairColor => Hairs[hair];
    public Color HairColorM => CharacterHead.Hex(hairHex, Hairs[hair]);   // u38: màu tóc nam (HEX)

    public void Save()
    {
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
    }

    public static WrestlerProfile Load()
    {
        string s = PlayerPrefs.GetString(SaveKey, "");
        if (!string.IsNullOrEmpty(s))
        {
            try
            {
                var p = JsonUtility.FromJson<WrestlerProfile>(s);
                if (p != null) { p.Sanitize(); return p; }
            }
            catch { }
        }
        return new WrestlerProfile();
    }

    public void Sanitize()
    {
        if (string.IsNullOrWhiteSpace(name)) name = "Thần Sấm";
        skin = Wrap(skin, Skins.Length);
        trunks = Wrap(trunks, Outfit.Length);
        boots = Wrap(boots, Outfit.Length);
        hair = Wrap(hair, Hairs.Length);
        gender = Mathf.Clamp(gender, 0, 1);
        hairStyle = Wrap(hairStyle, CharacterModel.HairNames.Length);
        SanitizeHead();
        // u44: hồ sơ cũ: Cân nặng = clamp(0.5·Fat + Obese, 0, 1) - Thin; Cơ bắp = Muscular. Bỏ "Vóc dáng" (coi như bình thường).
        if (buildVer < 1)
        {
            float t0 = Mathf.Clamp01(shapeThin), m0 = Mathf.Clamp01(shapeMuscular), f0 = Mathf.Clamp01(shapeFat), o0 = Mathf.Clamp01(shapeObese);
            if (t0 + m0 + f0 + o0 > 0f)
            {
                weight = Mathf.Clamp(Mathf.Clamp01(0.5f * f0 + o0) - t0, -1f, 1f);
                muscle = m0;
            }
            buildVer = 1;
        }
        shapeThin = shapeMuscular = shapeFat = shapeObese = 0f;
        weight = Mathf.Clamp(weight, -1f, 1f);
        muscle = Mathf.Clamp01(muscle);
        height = Wrap(height, HeightScale.Length);
        bulk = 1;   // u44: bỏ Vóc dáng
        finisher = Wrap(finisher, Finisher.All.Length);
        if (finisherMove < 0) finisherMove = Mathf.Max(0, System.Array.IndexOf(MoveDef.All, MoveDef.Powerbomb));
        finisherMove = Wrap(finisherMove, MoveDef.All.Length);
        if (MoveDef.All[finisherMove].rearOnly) finisherMove = Mathf.Max(0, System.Array.IndexOf(MoveDef.All, MoveDef.Powerbomb));   // đòn tủ phải là đòn trước mặt
        if (moves == null || moves.Length != 15) moves = MoveDef.DefaultIndices();
        var defFront = MoveDef.DefaultIndices();
        for (int i = 0; i < moves.Length; i++)
        {
            moves[i] = Wrap(moves[i], MoveDef.All.Length);
            if (MoveDef.All[moves[i]].rearOnly) moves[i] = defFront[i];   // Backdrop đã chuyển sang sau lưng
        }
        if (rearMoves == null || rearMoves.Length != 15) rearMoves = MoveDef.DefaultRear();
        for (int i = 0; i < rearMoves.Length; i++) rearMoves[i] = Wrap(rearMoves[i], MoveDef.AllRear.Length);
        if (groundMoves == null || groundMoves.Length != 12) groundMoves = MoveDef.DefaultGround();
        var defGround = MoveDef.DefaultGround();
        for (int i = 0; i < groundMoves.Length; i++)
        {
            groundMoves[i] = Wrap(groundMoves[i], MoveDef.AllGround.Length);
            if (MoveDef.AllGround[groundMoves[i]].groundPos != i / 3) groundMoves[i] = defGround[i];   // u56: đòn không đúng thế (vd Camel Clutch đổi sang Đầu - Úp)
        }
        if (!groundV2)
        {
            // hồ sơ trước u56: 3 nút của một thế trùng 1 đòn (hồi đó mỗi thế chỉ có 1 đòn) -> nút Z, X lấy đòn mới. Chỉ làm 1 lần.
            groundV2 = true;
            for (int r = 0; r < 4; r++)
                if (groundMoves[r * 3] == groundMoves[r * 3 + 1] && groundMoves[r * 3] == groundMoves[r * 3 + 2])
                    for (int b = 1; b < 3; b++) groundMoves[r * 3 + b] = defGround[r * 3 + b];
        }
        if (runningAttack < 0)
        {
            // hồ sơ trước đợt 2: một ô Big Attack dùng chung -> chia sang hai ô mới, giữ đòn cũ nếu có trong danh sách
            var old = MoveDef.OldBigList[Wrap(bigAttack, MoveDef.OldBigList.Length)];
            int ri = System.Array.IndexOf(MoveDef.AllRunning, old), bi = System.Array.IndexOf(MoveDef.AllBig, old);
            runningAttack = ri >= 0 ? ri : 0;
            bigAttack = bi >= 0 ? bi : 0;
        }
        bigAttack = Wrap(bigAttack, MoveDef.AllBig.Length);
        runningAttack = Wrap(runningAttack, MoveDef.AllRunning.Length);
        if (MoveDef.Hidden(MoveDef.AllRunning, runningAttack)) runningAttack = 0;   // u40: Cross Body bỏ khỏi chạy + A -> Spear
        counterMove = Wrap(counterMove, MoveDef.AllCounter.Length);
        groundStrike = Wrap(groundStrike, MoveDef.AllGroundStrike.Length);
        if (MoveDef.Hidden(MoveDef.AllGroundStrike, groundStrike)) groundStrike = 0;   // u52: đòn cũ đã bỏ -> Elbow Drop
        topDown = Wrap(topDown, MoveDef.AllTopDown.Length);
        topStand = Wrap(topStand, MoveDef.AllTopStand.Length);
        int tg = System.Array.IndexOf(MoveDef.AllTopGrab, MoveDef.AllTopStand[topStand]);   // u58: đòn vật đang ở ô đánh -> chuyển sang ô vật
        if (tg >= 0) { topStand = 0; if (topGrab < 0) topGrab = tg; }
        topGrab = topGrab < 0 ? 0 : Wrap(topGrab, MoveDef.AllTopGrab.Length);
        if (cornerMoves == null || cornerMoves.Length != 3) cornerMoves = MoveDef.DefaultCorner();
        for (int i = 0; i < 3; i++) cornerMoves[i] = Wrap(cornerMoves[i], MoveDef.AllCornerTop.Length);
        if (cornerTop < 0) cornerTop = cornerMoves[0];
        cornerTop = Wrap(cornerTop, MoveDef.AllCornerTop.Length);
        if (finisherRear < 0) finisherRear = Mathf.Max(0, System.Array.IndexOf(MoveDef.AllRear, MoveDef.GermanSuplex));
        finisherRear = Wrap(finisherRear, MoveDef.AllRear.Length);
        cornerStand = Wrap(cornerStand, MoveDef.AllCornerStand.Length);
        runDown = Wrap(runDown, MoveDef.AllRunDown.Length);   // u57
        if (MoveDef.SpecialIndex(specialStrike) < 0) specialStrike = MoveDef.AllBig[bigAttack].name;
        outDive = Wrap(outDive, MoveDef.AllOutDive.Length);   // u53
        cornerRun = Wrap(cornerRun, MoveDef.AllCornerRun.Length);
        runGrabRear = Wrap(runGrabRear, MoveDef.AllRunGrabRear.Length);   // u58
        runGrab = Wrap(runGrab, MoveDef.AllRunGrab.Length);
        // hồ sơ cũ (thang 1-10) -> chuyển về mặc định thang mới
        if (strength < MinStat || speed < MinStat || stamina < MinStat || skill < MinStat) strength = speed = stamina = skill = 75;
        strength = Mathf.Clamp(strength, MinStat, MaxStat);
        speed = Mathf.Clamp(speed, MinStat, MaxStat);
        stamina = Mathf.Clamp(stamina, MinStat, MaxStat);
        skill = Mathf.Clamp(skill, MinStat, MaxStat);
        // đợt 1: bỏ giới hạn tổng 300 điểm
    }

    public static int Wrap(int v, int len) => ((v % len) + len) % len;

    // u38: kiểu tóc cũ (Quaternius) -> kiểu mới gần nhất. Cũ: 0 Trọc,1 Đầu đinh,2 Rẽ ngôi,3 Tóc dài,4 Búi tóc,5-7 (như 1-3) + râu, 8 Trọc + râu
    static readonly int[] OldHairToNew = { 0, 1, 5, 6, 3, 1, 5, 6, 0 };
    void SanitizeHead()
    {
        if (headVer < 1)
        {
            int o = Wrap(hairStyle, OldHairToNew.Length);
            hair2 = OldHairToNew[o];
            beard = o >= 5 ? 1 : 0;
            tail = 0;
            hairHex = CharacterHead.ToHex(Hairs[Wrap(hair, Hairs.Length)]);
            beardHex = hairHex;
            headVer = 1;
        }
        hair2 = Wrap(hair2, CharacterHead.HairNames.Length);
        tail = Wrap(tail, CharacterHead.TailNames.Length);
        beard = Wrap(beard, CharacterHead.BeardNames.Length);
        eyeType = Wrap(eyeType, CharacterHead.EyeNames.Length);
        MoveOldPaint();
        mask1 = Wrap(mask1, CharacterHead.MaskNames.Length);
        mask2 = Wrap(mask2, CharacterHead.MaskNames.Length);
        faceAged = Mathf.Clamp01(faceAged);
        string Fix(string v, string def) => CharacterHead.ValidHex(v) ? (v.StartsWith("#") ? v : "#" + v).ToUpperInvariant() : def;
        hairHex = Fix(hairHex, CharacterHead.ToHex(Hairs[Wrap(hair, Hairs.Length)]));
        hairTipHex = Fix(hairTipHex, "#E8E8E8");
        beardHex = Fix(beardHex, hairHex);
        irisHex = Fix(irisHex, "#5A3A22");
        mask1Main = Fix(mask1Main, CharacterHead.MaskMainDef); mask1Trim = Fix(mask1Trim, CharacterHead.MaskTrimDef); mask1Detail = Fix(mask1Detail, CharacterHead.MaskDetailDef);
        mask2Main = Fix(mask2Main, CharacterHead.MaskMainDef); mask2Trim = Fix(mask2Trim, CharacterHead.MaskTrimDef); mask2Detail = Fix(mask2Detail, CharacterHead.MaskDetailDef);
        mask1Color4 = Fix(mask1Color4, "#FFFFFF"); mask2Color4 = Fix(mask2Color4, "#FFFFFF");   // u51
        pants = Wrap(pants, CharacterPants.Names.Length);   // u40
        pantsMain = Fix(pantsMain, CharacterPants.DefHex);
        top = Wrap(top, CharacterWear.TopNames.Length); bootType = Wrap(bootType, CharacterWear.BootNames.Length);   // u49
        arm1 = Wrap(arm1, CharacterWear.ArmNames.Length); arm2 = Wrap(arm2, CharacterWear.ArmNames.Length);   // u52
        leg1 = Wrap(leg1, CharacterWear.LegNames.Length); leg2 = Wrap(leg2, CharacterWear.LegNames.Length);
        arm1Hex = Fix(arm1Hex, CharacterWear.DefHex); arm2Hex = Fix(arm2Hex, CharacterWear.DefHex); leg1Hex = Fix(leg1Hex, CharacterWear.DefHex); leg2Hex = Fix(leg2Hex, CharacterWear.DefHex);
        arm1Pad = Fix(arm1Pad, CharacterWear.PadHex); arm2Pad = Fix(arm2Pad, CharacterWear.PadHex); leg1Pad = Fix(leg1Pad, CharacterWear.PadHex); leg2Pad = Fix(leg2Pad, CharacterWear.PadHex);
        for (int s = 0; s < CharacterWear.Slots.Length; s++) SetAcc(s, CharacterWear.Slots[s].items[CharacterWear.UpIndex(s, GetAcc(s))]);   // u53: tên lạ -> None
        if (accHex == null) accHex = new string[0];
        if (accHex.Length != CharacterWear.Slots.Length * 3) System.Array.Resize(ref accHex, CharacterWear.Slots.Length * 3);
        for (int i = 0; i < accHex.Length; i++) accHex[i] = Fix(accHex[i], CharacterWear.UpHex[i % 3]);
        tattooChest = Wrap(tattooChest, CharacterHead.ChestTattoos.Length);   // u54
        tattooChestHex = Fix(tattooChestHex, CharacterHead.TattooDef);
        if (System.Array.IndexOf(CharacterWear.TopPats, topPat) < 0) topPat = "None";   // u56
        topPatHex = Fix(topPatHex, "#FFFFFF");
        if (System.Array.IndexOf(CharacterWear.TopPats, topPat2) < 0) topPat2 = "None";   // u57
        if (System.Array.IndexOf(CharacterWear.TopPats, topPat3) < 0) topPat3 = "None";
        topPat2Hex = Fix(topPat2Hex, "#FFFFFF"); topPat3Hex = Fix(topPat3Hex, "#FFFFFF");
        topHex = Fix(topHex, CharacterWear.DefHex); bootsHex = Fix(bootsHex, CharacterWear.DefHex);
        pantsMat = CharacterPants.FixMat(pantsMat);   // u41
        if (pantsPat1 == "Misawa") pantsPat1 = "Square";   // u47: đổi tên hoạ tiết
        if (pantsPat2 == "Misawa") pantsPat2 = "Square";
        pantsPat1 = CharacterPants.FixPat(pantsPat1); pantsPat2 = CharacterPants.FixPat(pantsPat2);
        pantsPat1Hex = Fix(pantsPat1Hex, CharacterPants.PatDefHex); pantsPat2Hex = Fix(pantsPat2Hex, CharacterPants.PatDefHex);
    }

    // u40: quần ngẫu nhiên (~85% có quần; nữ bỏ qua). u41: chất liệu ~50% Plain; hoạ tiết ô 1 ~40%, ô 2 ~15%.
    static readonly System.Random pantsRng = new System.Random();
    public void RandomizePants()
    {
        var r = pantsRng;
        string Col() => CharacterHead.ToHex(Outfit[r.Next(Outfit.Length)]);
        pants = r.NextDouble() < 0.85 ? 1 + r.Next(CharacterPants.Names.Length - 1) : 0;
        pantsMain = Col();
        var ms = CharacterPants.MatNames; var ps = CharacterPants.PatNames;
        pantsMat = r.NextDouble() < 0.5 || ms.Length < 2 ? CharacterPants.MatDef : ms[1 + r.Next(ms.Length - 1)];
        string Pat() => ps.Length < 2 ? CharacterPants.PatNone : ps[1 + r.Next(ps.Length - 1)];
        string PatCol() => r.NextDouble() < 0.4 ? "#FFFFFF" : Col();
        pantsPat1 = r.NextDouble() < 0.4 ? Pat() : CharacterPants.PatNone;
        pantsPat2 = r.NextDouble() < 0.15 ? Pat() : CharacterPants.PatNone;
        if (pantsPat2 == pantsPat1) pantsPat2 = CharacterPants.PatNone;
        pantsPat1Hex = PatCol(); pantsPat2Hex = PatCol();
    }

    public void SetPants(int type, string main, string mat, string pat1 = CharacterPants.PatNone, string pat1Hex = CharacterPants.PatDefHex, string pat2 = CharacterPants.PatNone, string pat2Hex = CharacterPants.PatDefHex)
    {
        pants = type; pantsMain = main; pantsMat = mat; pantsPat1 = pat1; pantsPat1Hex = pat1Hex; pantsPat2 = pat2; pantsPat2Hex = pat2Hex;
    }

    // u51: hồ sơ lưu ở u50 có face paint riêng -> chuyển vào ô mặt nạ (paint vẫn nằm trong, mặt nạ cũ ra ngoài)
    void MoveOldPaint()
    {
        if (facePaint <= 0) return;
        int t = CharacterHead.PaintFirst + facePaint - 1;
        facePaint = 0;
        if (t >= CharacterHead.MaskNames.Length) return;
        if (mask1 > 0 && mask2 > 0) { Debug.Log("[Bộ phận] " + name + ": đã có 2 mặt nạ, bỏ face paint cũ"); return; }
        if (mask1 > 0) { mask2 = mask1; mask2Main = mask1Main; mask2Trim = mask1Trim; mask2Detail = mask1Detail; }
        mask1 = t; mask1Main = paint1; mask1Trim = paint2; mask1Detail = paint3; mask1Color4 = paint4;
    }

    // Đổi mẫu ở ô mặt nạ. Face paint: lấy bộ màu mặc định của mẫu. Mặt nạ: giữ màu đang có,
    // trừ khi màu chính còn mặc định, hoặc vừa đổi từ face paint sang, thì theo mặc định của loại mới (mặt nạ mới: xám #808080; cũ: trắng)
    public void SetMask(int layer, int type)
    {
        type = Wrap(type, CharacterHead.MaskNames.Length);
        int was = layer == 1 ? mask1 : mask2;
        string a = layer == 1 ? mask1Main : mask2Main, b = layer == 1 ? mask1Trim : mask2Trim, c = layer == 1 ? mask1Detail : mask2Detail, d = "#FFFFFF";
        if (CharacterHead.IsPaint(type))
        {
            int k = CharacterHead.PaintOf(type);
            a = CharacterHead.PaintDef(k, 0); b = CharacterHead.PaintDef(k, 1); c = CharacterHead.PaintDef(k, 2); d = CharacterHead.PaintDef(k, 3);
        }
        else
        {
            if (CharacterHead.IsPaint(was)) { a = CharacterHead.MaskMainDef; b = CharacterHead.MaskTrimDef; c = CharacterHead.MaskDetailDef; }
            if (type > 0 && (a == CharacterHead.MaskMainDef || a == CharacterHead.MaskNewDef))
                a = CharacterHead.MaskColors(type) == 1 ? CharacterHead.MaskNewDef : CharacterHead.MaskMainDef;
        }
        if (layer == 1) { mask1 = type; mask1Main = a; mask1Trim = b; mask1Detail = c; mask1Color4 = d; }
        else { mask2 = type; mask2Main = a; mask2Trim = b; mask2Detail = c; mask2Color4 = d; }
    }

    // u38: đầu ngẫu nhiên (bộ ngẫu nhiên riêng, không làm lệch phần khác). Mặt nạ ~15%.
    static readonly System.Random headRng = new System.Random();
    static readonly string[] IrisPalette = { "#5A3A22", "#3B2414", "#2F6FB0", "#3E8A4A", "#7A7A7A", "#B07A2A" };
    public void RandomizeHead()
    {
        var r = headRng;
        string Pick(string[] a) => a[r.Next(a.Length)];
        string Col(Color[] pal) => CharacterHead.ToHex(pal[r.Next(pal.Length)]);
        hair2 = r.Next(CharacterHead.HairNames.Length);
        tail = r.NextDouble() < 0.2 ? 1 + r.Next(2) : 0;
        beard = r.NextDouble() < 0.5 ? 0 : 1 + r.Next(CharacterHead.BeardNames.Length - 1);
        hairHex = Col(Hairs);
        beardHex = r.NextDouble() < 0.8 ? hairHex : Col(Hairs);
        hairTipHex = r.NextDouble() < 0.5 ? "#E8E8E8" : Col(Hairs);
        faceAged = r.NextDouble() < 0.2 ? 0.3f + (float)r.NextDouble() * 0.7f : 0f;
        double e = r.NextDouble();
        eyeType = e < 0.7 ? 0 : e < 0.8 ? 1 : e < 0.86 ? 2 : e < 0.9 ? 3 : e < 0.95 ? 4 : 5;
        irisHex = Pick(IrisPalette);
        mask1 = mask2 = 0;
        // u51: ~15% face paint, ~15% mặt nạ. Có cả hai thì paint ở trong, mặt nạ không trùm kín mặt ở ngoài
        bool pt = r.NextDouble() < Tune.FacePaintChance;
        if (pt) SetMask(1, CharacterHead.PaintFirst + r.Next(CharacterHead.PaintNames.Length - 1));
        int RndMask() { int k; do k = 1 + r.Next(CharacterHead.PaintFirst - 1); while (pt && CharacterHead.MaskFullFace(k)); return k; }
        void Put(int slot)
        {
            SetMask(slot, RndMask());
            if (slot == 1) { mask1Main = Col(Outfit); mask1Trim = Col(Outfit); mask1Detail = Col(Outfit); }
            else { mask2Main = Col(Outfit); mask2Trim = Col(Outfit); mask2Detail = Col(Outfit); }
        }
        if (r.NextDouble() < 0.15)
        {
            if (pt) Put(2);
            else { Put(1); if (r.NextDouble() < 0.25) Put(2); }
        }
        headVer = 1;
    }

    public void SetHead(int hairStyle2, int tailI, int beardI, string hairC, string beardC, float aged, int eye, string iris, int m1 = 0, string m1Main_ = null, string m1Trim_ = null, string m1Detail_ = null, string tip = null)
    {
        hair2 = hairStyle2; tail = tailI; beard = beardI; hairHex = hairC; beardHex = beardC ?? hairC; faceAged = aged; eyeType = eye; irisHex = iris;
        mask1 = m1; mask2 = 0;
        facePaint = 0;
        if (m1Main_ != null) mask1Main = m1Main_;
        if (m1Trim_ != null) mask1Trim = m1Trim_;
        if (m1Detail_ != null) mask1Detail = m1Detail_;
        if (tip != null) hairTipHex = tip;
        headVer = 1;
    }

    public void RandomizeLooks()
    {
        skin = Random.Range(0, Skins.Length);
        trunks = Random.Range(0, Outfit.Length);
        boots = Random.Range(0, Outfit.Length);
        hair = Random.Range(0, Hairs.Length);
        gender = Random.value < 0.7f ? 0 : 1;
        hairStyle = gender == 0 ? Random.Range(0, CharacterModel.HairNames.Length) : Random.Range(1, 5);
        height = Random.Range(0, HeightScale.Length);
        bulk = 1;   // u44: bỏ Vóc dáng
        finisher = Random.Range(0, Finisher.All.Length);
        RandomizeShapes();
        RandomizeHead();   // u38
        RandomizePants();  // u40
    }

    // u44: dáng người ngẫu nhiên. Cân nặng: 90% trong -0.4..+0.5, 10% rất gầy (-1..-0.7) hoặc rất béo (+0.8..+1).
    // Cơ bắp: đô vật thiên về có cơ (~85% từ 0.3 trở lên). Bộ ngẫu nhiên riêng để không làm lệch phần ngẫu nhiên khác.
    static readonly System.Random shapeRng = new System.Random();
    public void RandomizeShapes()
    {
        float R(float a, float b) => a + (float)shapeRng.NextDouble() * (b - a);
        shapeThin = shapeMuscular = shapeFat = shapeObese = 0f;
        buildVer = 1;
        if (shapeRng.NextDouble() < 0.1) weight = shapeRng.NextDouble() < 0.5 ? R(-1f, -0.7f) : R(0.8f, 1f);
        else weight = R(-0.4f, 0.5f);
        muscle = shapeRng.NextDouble() < 0.15 ? R(0f, 0.3f) : 0.3f + 0.7f * Mathf.Sqrt((float)shapeRng.NextDouble());
    }

    public void SetBuild(float w, float m)
    {
        weight = Mathf.Clamp(w, -1f, 1f); muscle = Mathf.Clamp01(m);
        shapeThin = shapeMuscular = shapeFat = shapeObese = 0f;
        buildVer = 1;
    }

    // u44: 4 giá trị blendshape từ Cân nặng + Cơ bắp (0-1; Unity nhân 100). Thứ tự: Thin, Muscular, Fat, Obese
    public static void ShapeValues(float w, float m, float[] v)
    {
        w = Mathf.Clamp(w, -1f, 1f);
        v[0] = Mathf.Max(0f, -w);
        v[1] = Mathf.Clamp01(m);
        if (w <= 0f) { v[2] = 0f; v[3] = 0f; }
        else if (w <= 0.5f) { v[2] = 2f * w; v[3] = 0f; }
        else { v[2] = 2f * (1f - w); v[3] = 2f * (w - 0.5f); }
    }

    public void RandomizeStats()
    {
        // đợt 1: mỗi chỉ số ngẫu nhiên độc lập trong 50-100 (không còn tổng 300)
        strength = Random.Range(MinStat, MaxStat + 1);
        speed = Random.Range(MinStat, MaxStat + 1);
        stamina = Random.Range(MinStat, MaxStat + 1);
        skill = Random.Range(MinStat, MaxStat + 1);
    }

    public static WrestlerProfile RandomCpu(string avoidName)
    {
        var p = new WrestlerProfile();
        p.RandomizeLooks();
        p.RandomizeStats();
        p.finisherMove = Random.Range(0, MoveDef.All.Length);
        for (int i = 0; i < 10; i++)
        {
            p.name = CpuNames[Random.Range(0, CpuNames.Length)];
            if (p.name != avoidName) break;
        }
        return p;
    }
}

// Danh sách đòn tủ (đòn kết liễu).
public struct Finisher
{
    public string name, desc;
    public float height, duration, endTilt, spin, endForward;

    public static readonly Finisher[] All =
    {
        new Finisher { name = "Búa Sấm", desc = "Nhấc ngược đối thủ rồi cắm thẳng xuống thảm.", height = 1.5f, duration = 1.0f, endTilt = 180f, spin = 0f, endForward = 0.7f },
        new Finisher { name = "Bom Lửa", desc = "Nâng đối thủ lên thật cao rồi nện lưng xuống sàn.", height = 2.7f, duration = 1.0f, endTilt = -90f, spin = 0f, endForward = 1.2f },
        new Finisher { name = "Lốc Xoáy", desc = "Xoay đối thủ hai vòng trên không rồi quật mạnh.", height = 1.9f, duration = 1.1f, endTilt = -90f, spin = 720f, endForward = 1.0f },
        new Finisher { name = "Thiên Thạch", desc = "Cú suplex bay cao, ném đối thủ ra sau lưng.", height = 2.5f, duration = 1.0f, endTilt = 270f, spin = 0f, endForward = -1.1f },
    };
}
