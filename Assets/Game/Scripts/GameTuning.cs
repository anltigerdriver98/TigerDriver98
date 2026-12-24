using UnityEngine;

// =====================================================================
//  HẰNG SỐ CHỈNH GAME (đợt 1 - 12/2026). Sửa số ở đây rồi lưu, Unity tự biên dịch lại.
// =====================================================================
public static class Tune
{
    // ----- A1. Thoát khỏi thế vật (Grappled) / thế giữ (Held) -----
    public const float GrabEscapeMult = 0.6f;    // điểm giãy mỗi lần bấm x0.6 (cũ x1)
    public const float GrabEscapeLock = 1.5f;    // 1.5 giây đầu bị giữ: bấm không có tác dụng (cũ 0)
    public const float AiMashSpeed = 0.7f;       // AI giãy nhanh x0.7 (khoảng cách giữa 2 lần bấm chia 0.7)

    // ----- A2. Giữ thế lâu (stall) -----
    public const float StallBonusPerSec = 0.10f; // +10% sát thương mỗi giây giữ (cũ +15%)
    public const float StallBonusMaxSec = 6f;    // tối đa 6 giây = +60% (cũ 3 giây = +45%)
    public const float AiStallMult = 1.5f;       // AI giữ thế lâu hơn x1.5

    // ----- A3. Máu -----
    public const float HpMult = 5f;                             // u51: nhân máu tối đa của mọi đô vật (trận dài hơn). 1 = như cũ
    public const float HpBase = 100f, HpPerPower = 2f;   // máu tối đa = (100 + 2 x Sức mạnh) x HpMult

    // ----- A4. Thăng bằng -----
    public const float BalanceBase = 150f;       // Thăng bằng tối đa = 150 + Sức mạnh (cũ 100 + Sức mạnh)

    // ----- A5. Apron -----
    public const float ApronPushDot = 0.5f;      // hướng đòn "ra ngoài đài" = cos góc với hướng ra mép > 0.5 (dùng cho Big / Running strike sát dây)

    // ----- C. HUD -----
    public const int FinisherStockMax = 3;       // số lượt Finisher tích tối đa (đầy thanh Aura = +1 lượt)
    public const float AuraRingWidth = 5f;       // độ dày vòng Aura (px)

    // ===================== ĐỢT 2 =====================
    // ----- E. Đòn đánh đứng: trúng / hụt (tính ở khung đánh trúng) -----
    public const float StrikeRange = 1.3f;       // tầm (m) (cũ: đấm 1.35, đá 1.55)
    public const float StrikeHitAngle = 70f;     // góc trước mặt người đánh (±độ)
    public const float StrikeSnapDeg = 40f;      // lúc bắt đầu đánh được xoay ngay tối đa 40° về mục tiêu (cũ: xoay hết ngay lập tức)
    public const float StrikeTurnBase = 150f;    // rồi xoay tiếp trong lúc lấy đà: 150 + 3 x Tốc độ (độ/giây)
    public const float StrikeTurnPerSpeed = 3f;
    public const float StrikeMissRecover = 0.3f; // hụt: hở thêm 0.3 giây
    public const float StrikeMissBalance = 12f;  // hụt: tự tụt Thăng bằng
    // ----- E. Crush (dẫm / nhảy đè đối thủ nằm) -----
    public const float CrushMissRadius = 1.0f;   // đối thủ lăn ra khỏi vòng 1 m quanh điểm rơi = hụt
    public const float CrushMissSelfDmg = 3f;    // hụt: tự mất máu
    public const float CrushMissStun = 0.8f;     // hụt: choáng 0.8 giây
    public const float TopMissSelfDmg = 8f;      // nhảy từ trên dây / apron mà hụt: mất máu nhiều hơn
    public const float TopMissBalance = 80f;     //   ... tụt Thăng bằng nhiều
    public const float TopMissDown = 1.6f;       //   ... và nằm lại (giây)

    // ----- F. Nằm sàn: hồi Thăng bằng, sẵn sàng, lăn, nhử -----
    public const float DownBalanceRegen = 0.30f; // nằm: hồi (0.30 + Sức bền/500) x Thăng bằng tối đa mỗi giây (Sức bền 75 ~ 2.2 giây đầy)
    public const float DownBalancePerStamina = 1f / 500f;
    public const float ReadyAutoGetUp = 5f;      // sẵn sàng mà không bấm gì: tự đứng dậy sau 5 giây
    public const float RollDist = 1.3f;          // lăn sang bên (m)
    public const float RollTime = 0.45f;
    public const float RollCooldown = 0.6f;
    public const float AiLieWaitChance = 0.35f;  // AI: 35% nằm chờ (nhử)
    public const float AiLieWaitMin = 0.5f, AiLieWaitMax = 2f;
    public const float AiRollChance = 0.55f;     // AI: thấy đối thủ bắt đầu nhảy / dẫm thì lăn với xác suất này

    // ===================== u33 (apron / Big strike) =====================
    public const float ApronMoveBalanceMult = 2f;   // đòn vật tiếp đất trên apron: Thăng bằng tụt = sát thương x 2 (trong đài: không tụt)
    public const float BigStrikeBalanceMult = 3f;   // Big / Running strike: Thăng bằng tụt = sát thương x 2 x 3; còn Thăng bằng thì không ngã
    public const float BigStrikeStagger = 0.5f;     // còn Thăng bằng: choáng 0.5 giây
    public const float BigStrikeKnockback = 3f;     //   ... và bị đẩy lùi (m/giây lúc đầu)
    public const float RopeEdgeDist = 0.9f;         // đứng cách dây dưới 0.9 m + hết Thăng bằng vì Big / Running strike hướng ra ngoài = bay ra apron

    // ----- H. Running strike (chạy + A) vs Big strike (S + A) -----
    // danh sách đòn: xem MoveDef.AllRunning / MoveDef.AllBig trong WrestlerMoves.cs

    // ===================== u34 (14/12) =====================
    // ----- Thăng bằng -----
    public const float DownRegenMinHp = 0.2f;       // nằm: tốc độ hồi Thăng bằng x máu còn lại (%), thấp nhất x0.2 (cũ: không phụ thuộc máu)
    public const float ApronLowHpPct = 0.5f;        // đòn vật tiếp đất trên apron khi đối thủ còn dưới 50% máu: Thăng bằng về 0 (lăn xuống sàn)
    // ----- Đòn pin tức thì (Small Package, Schoolboy, Crucifix...) -----
    public const float InstantPinMeterMult = 1f;    // điểm giãy ban đầu của người bị đè x1 (giống đè thường). Nhỏ hơn = khó thoát hơn
    // ----- Đòn góc đài (đối thủ dựa góc) -----
    public const float CornerStandRange = 1.7f;     // A khi đứng cách đối thủ dựa góc dưới 1.7 m = đòn "Góc - đứng gần"
    public const float CornerRunRange = 6f;         // chạy + A trong vòng 6 m = đòn "Góc - chạy tới"
    public const float CornerRunSpeed = 6.5f;       // tốc độ chạy tới điểm bắt đầu đòn (m/giây)
    // ----- Hiệu ứng di chuyển (fx_*) -----
    public const float RollOffSpeed = 1.3f;         // tốc độ phát hoạt ảnh lăn từ apron xuống sàn (x1.3)
    public const float RollAnimSpeed = 1.6f;        // tốc độ phát hoạt ảnh lăn khi nằm (x1.6 = khoảng 0.6 giây)
    public const float WhipFxTrigger = 0.75f;       // Irish Whip: cách dây 0.75 m thì bắt đầu hoạt ảnh bật dây
    public const float WhipFxSpeed = 1.2f;          //   ... tốc độ phát
    public const float SpringboardRange = 3.5f;     // Springboard: lúc bật khỏi dây, đối thủ trong 3.5 m thì ra đòn "từ góc / apron"
    public const float SpringboardLaunchFrame = 26f;//   ... khung bật khỏi dây (khung 27 trong Blender)

    // ===================== u35 (15/12) =====================
    // ----- Thoát khỏi góc đài (bị ép vào góc) -----
    // Thanh thoát góc 0 -> 100 thì bước ra. Cũ: 12 + Sức bền x2 mỗi giây (Sức bền 75 = 162/giây, ~0.6 giây) do công thức từ thang 1-10.
    public const float CornerRecBase = 12f;         // tự hồi mỗi giây
    public const float CornerRecPerStam10 = 2f;     // + (Sức bền/10) x 2 mỗi giây  => Sức bền 75: 27/giây, ~3.7 giây
    public const float CornerMashAdd = 8f;          // mỗi lần bấm giãy
    public const float CornerHitLoss = 25f;         // bị đánh trong góc: lùi lại

    // ===================== u36 (15/12): ĐỒ VẬT (số liệu chính ở StreamingAssets/PropSettings.txt) =====================
    public const float ChairPickRange = 1.1f;       // X+Z: ghế cách dưới 1.1 m thì nhặt được
    public const float TablePickRange = 0.8f;       // X+Z: đứng cách mép bàn dưới 0.8 m thì khiêng được
    public const float PropPickTime = 0.45f;        // thời gian nhặt / đặt đồ (giây)
    public const float ChairSwingTime = 0.9f;       // một lần vung ghế (giây, x tốc độ), trúng ở 62% thời gian
    public const float TableClimbRange = 0.9f;      // Z: cách mép bàn dưới 0.9 m thì trèo lên được
    public const float TableClimbTime = 0.8f;
    public const float TableWalkMult = 0.5f;        // đi trên bàn: x0.5 tốc độ
    public const float TableBalanceMult = 1.5f;     // đứng trên bàn bị đánh: Thăng bằng tụt x1.5
    public const float TableKickRange = 1.7f;       // trên bàn + A: đá người đứng dưới trong 1.7 m
    public const float TableKickBalanceMult = 2f;   //   ... Thăng bằng người bị đá tụt thêm sát thương x2
    public const float TableDiveRange = 4f;         // trên bàn + A: nhảy đè / nhảy tới người trong 4 m
    public const float TablePullRange = 1.6f;       // S cạnh người đứng trên bàn: kéo chân
    public const float TablePlaceRange = 1.6f;      // đang vật + đúp mũi tên: bàn cách dưới 1.6 m thì đặt Đ lên bàn
    public const float TablePlaceTime = 0.6f;
    public const float TablePlaceDown = 1.8f;       // nằm trên bàn tối thiểu (giây)
    public const float TableLieMargin = 1.0f;       // người nằm trên bàn được lệch khỏi mép bàn tối đa 1 m (thân dài hơn bàn)
    public const float TableBrokenStay = 1.2f;      // bàn sập nằm yên 1.2 giây ...
    public const float TableFadeTime = 1.5f;        //   ... rồi mờ dần trong 1.5 giây
    public const float AiChairChance = 0.25f;       // AI: có ghế gần (< 5 m) thì trung bình 25% mỗi giây đi nhặt (DQ bật: không bao giờ)
    public const float AiTableChance = 0.5f;        // AI: đang vật sát bàn thì 50% đặt Đ lên bàn

    // ===================== u37 (15/12) =====================
    // ----- Phá thế (trận >= 3 người) -----
    public const float HoldOrphanTime = 0.3f;       // người giữ mình không còn giữ quá 0.3 giây thì tự thoát (chống đơ)
    public const float HoldBreakDownTime = 0.8f;    // bị thả giữa chừng: nằm thêm 0.8 giây (+ theo máu) rồi đứng dậy
    // ----- Running grapple (chạy + S) -----
    public const float RunGrabRange = 2.3f;         // Đ trong 2.3 m phía trước (cũ 1.7)
    public const float RunGrabAngle = 60f;          //   ... lệch hướng chạy tối đa 60 độ (cũ 75)
    public const int RunGrabMaxStartFrame = 10;     // gần quá thì bỏ bớt đoạn chạy đầu clip (tối đa tới khung 10, trước khi bật nhảy)
    // ----- Bàn trong đài / ném bàn qua dây -----
    public const float RingTableEdge = 0.75f;       // bàn trong đài: tâm bàn cách dây ít nhất 0.75 m
    public const float TableThrowFloorGap = 1.2f;   // ném vào đài: đứng ở sàn ngoài cách mép đài tối đa 1.2 m
    public const float TableThrowRopeGap = 1.3f;    // ném ra ngoài: đứng trong đài cách dây tối đa 1.3 m
    // ----- Màn chuẩn bị trận -----
    public const float RulesBoxLeftPad = 110f;      // hộp giải thích luật: cách giữa màn hình 110 (tránh panel trái rộng 1040)

    // ===================== u38 (16/12) bộ phận đầu nam =====================
    public const float FaceAgedDarken = 0.55f;      // mặt già: da tối đi tối đa 55% theo ảnh nếp nhăn
    public const float EyeGlow = 0.6f;              // mắt Red / Demon: độ phát sáng (theo mask tròng)

    // ===================== u39 (16/12) =====================
    // ----- Luật Outside -----
    public const float SelfOutGrace = 1.5f;         // Eliminate: ra sàn ngoài trong 1.5 giây sau khi TỰ bước / nhảy ra thì không bị loại
    // ----- Irish Whip -----
    public const float WhipSpeed = 6.5f;            // tốc độ chạy khi bị quăng
    public const float WhipCornerZone = 1.1f;       // quăng chéo: tới cách cả 2 dây dưới 1.1 m (đang lao về góc) = đập vào góc, gục ở góc
    public const float WhipCornerDamage = 5f;       //   ... sát thương (nhân Power người quăng / 50)
    // ----- Góc đài -----
    public const float CornerTopDelay = 0.6f;       // S đặt Đ lên cột: giữ 0.6 giây rồi tự ra đòn "Góc - trên cột"
    // ----- Phá thế (AI) -----
    public const float AiBreakChance = 0.6f;        // AI thấy người khác đang đè / khoá: 60% sẽ vào phá (luật có tính fall: 95%)
    public const float AiBreakChanceScoring = 0.95f;
    public const float AiBreakDelayMin = 0.5f, AiBreakDelayMax = 1.5f;   // trễ trước khi lao vào
    public const float AiBreakGiveUp = 4f;          // quá 4 giây chưa tới thì bỏ
    public const float GrabBreakRange = 1.5f;       // bấm S cạnh người đang đè / khoá = phá thế

    // ===================== u41 (18/12) =====================
    // ----- Rope break -----
    public const float RopeBreakEdge = 3.85f;       // đầu / tay / chân / hông người bị đè / khoá ra quá 3.85 m tính từ tâm đài (dây ở 4.28) = chạm dây
    // ----- Ném ra ngoài trúng bàn -----
    public const float ThrowOutTableRange = 2f;     // đòn "Ném ra": có bàn (còn nguyên, sàn ngoài) cách chỗ rơi dưới 2 m thì rơi thẳng lên bàn, bàn vỡ
    // ----- Quần (chất liệu + hoạ tiết) -----
    public const int PantsTexSize = 1024;           // ảnh màu quần tính sẵn 1024 x 1024 (ảnh gốc 2048)
    public const int PantsCacheMax = 24;            // giữ tối đa 24 bộ màu quần đã tính

    // ===================== u42 (20/12) đồ vật đợt 2 =====================
    public const float StepsUseRange = 0.6f;        // đứng cách bậc thép dưới 0.6 m + Z = bước lên bậc rồi lên apron
    public const float StepsStepTime = 0.17f;       // thời gian mỗi bậc (4 bậc)

    // ===================== u46 (22/12) hiệu ứng đợt 2 =====================
    public const float CrawlMinBalance = 0.3f;      // nằm sàn: Thăng bằng từ 30% (chưa đầy) thì mũi tên = bò
    public const float OverRopeBalanceKeep = 0.3f;  // lộn qua dây đứng trên apron: Thăng bằng hồi tối thiểu 30%

    // ===================== u47 (22/12) arena mới + lồng =====================
    public const int CageDoorHpSteel = 6;           // lồng thép: số cú đấm phá cửa (đá = 2)
    public const int CageDoorHpHiac = 10;           // Hell in a Cell: số cú đấm phá cửa (đá = 2)
    public const float CageDoorHalf = 0.6f;         // nửa bề rộng cửa (lồng thép 1.2 m; HIAC 1.6 m dùng chung vùng bấm)
    public const float CageDoorReach = 0.9f;        // đứng cách vách cửa tối đa bao xa thì đánh trúng cửa
    public const float CageSteelHeight = 4.6f;      // chiều cao lồng thép tính từ mặt đài
    public const float CageClimbTime = 3.0f;        // thời gian leo lên đỉnh lồng thép (nhân theo Tốc độ)

    // ===================== u48 (22/12) =====================
    public const float EdgeHoldTime = 0.4f;         // giữ mũi tên ở mép (dây / apron / mép đài) bao lâu thì tự ra / vào đài
    public const float EdgeHoldHitGrace = 0.6f;     // vừa bị đánh trong khoảng này thì không tính
    public const float ArenaColorMul = 1.6f;        // arena mới: màu sáng hơn trong game (màu * Mul + Add)
    public const float ArenaColorAdd = 0.05f;
    public const float ArenaMetalMax = 0.25f;       // arena mới: giới hạn độ kim loại

    // ===================== u49 (22/12) =====================
    public const string BootSoleHex = "#2A2A2A";   // màu đế giày (cố định)
    public const float GrabStartRange = 1.6f;      // grab mới: bắt đầu vươn tay khi Đ cách tối đa bao xa (hoạt ảnh tự tiến ~0.6 m)
    public const float GrabCatchRange = 1.45f;     // ở khung rẽ nhánh (7) Đ cách tối đa bao xa thì bắt được, xa hơn = chộp hụt
    public const float GrabPushDot = 0.85f;        // u51: giữ thế, bấm gần thẳng về phía Đ (trong ~30 độ) = đẩy Đ; các hướng khác P đi trước, kéo Đ theo sau
    public const float PaintOuterScale = 1.03f;    // u51: face paint ở ô ngoài (Mask 2) nới to quanh đầu để nằm trên mặt nạ trong (~3 mm)
    public const float GrabTurnSpeed = 140f;       // giữ thế + mũi tên: tốc độ xoay cả hai (độ / giây)

    // ===================== u52 (23/12) =====================
    public const float PunchRate = 1.35f;          // tốc độ phát đấm phải / móc trái / chop (1 = như Blender)
    public const float PunchComboWindow = 1.0f;    // bấm A tiếp trong bấy nhiêu giây (tính từ lần bấm trước) thì ra cú kế tiếp
    public const float PunchLunge = 0.3f;          // lúc lấy đà tự bước tới tối đa bấy nhiêu m để cú đấm chạm người
    public const float StompRate = 1.3f;           // tốc độ phát dẫm
    public const float RunAnimMaxRate = 1.8f;      // hoạt ảnh chạy phát nhanh tối đa x bao nhiêu (cao hơn = chân ít trượt hơn nhưng guồng nhanh)
    public const float CageClimbAnimRate = 1.4f;   // tốc độ leo lồng (1 = 8.7 giây cả lên và xuống)
    public const float CounterClipRate = 1f;       // tốc độ clip chuyển giao khi phản đòn (24 khung = 0.8 giây)

    // ===================== u58 (24/12) =====================
    public static readonly bool RollEnabled = false;   // lăn khi nằm: TẠM TẮT (đổi thành true để bật lại)
    public static readonly bool FallContinue = true;   // có điểm mà trận chưa hết: đánh tiếp tại chỗ (false = về vị trí đầu như cũ)
    public const float FallLieTime = 2.5f;         //   ... người thua fall nằm lại bao lâu
    public const float FallNoPin = 4f;             //   ... trong bấy nhiêu giây không bị đè tiếp
    public const float FallMinHp = 0.2f;           //   ... máu thấp hơn mức này (x máu tối đa) thì lên mức này
    public const float AiKickLowHp = 0.45f;        // AI bị đè: mỗi lần gượng mạnh bao nhiêu khi hết máu (1 = như người chơi khoẻ)
    public const float AiKickMin = 0.8f, AiKickMax = 1.45f;   //   ... mỗi lần bị đè nhân ngẫu nhiên trong khoảng này
    public const float CornerCounterMin = 0.45f;   // đòn góc / trên cột: thanh đỏ counter mở ít nhất bấy nhiêu giây
    public const float CageMoveRate = 1.3f;        // bám vách lồng: tốc độ leo (1 = như Blender)
    public const float HangReach = 1.1f;           //   ... hai người bám cách nhau dưới bấy nhiêu m thì đánh nhau được
    public const float CagePunchBalance = 25f;     //   ... đấm trên vách: trừ Thăng bằng
    public const float CageSweepDmg = 18f, CageSweepSelf = 4f;   //   ... Russian leg sweep: người bị / người ra đòn mất máu
    public const float CageFallDmg = 8f;           //   ... bị đấm rơi khỏi vách: thêm sát thương lúc chạm sàn
    public const float WallSmashDist = 1.0f;       // giữ thế + đúp mũi tên về phía vách: đối thủ cách vách dưới bấy nhiêu m = đập đầu, xa hơn = Irish whip
    public const float WallSmashDmg = 8f, WallSmashBalance = 60f, WallSmashStun = 1.2f;
    public const float TopStunTime = 2f;           // bị đánh trên cột: ngồi choáng bao lâu
    public const float TopStunBalance = 35f;       //   ... cú đấm trừ Thăng bằng
    public const float TopStunReach = 2.6f;        //   ... đứng gần bấy nhiêu m thì bấm S ra đòn trên cột
    public const float TopFallDmg = 6f;            //   ... hết Thăng bằng ngã xuống: thêm sát thương
    public const float AiTopStunGrab = 0.6f;       //   ... AI: xác suất ra đòn trên cột
    public const int RoofPanelHits = 2;            // ô mái Hell in a Cell chịu được mấy đòn (đòn cuối = vỡ; 1 = vỡ ngay)
    public const float RoofThroughDmg = 45f, RoofThroughDown = 5f;   // rơi xuyên mái: sát thương (nhân Power / 50), nằm bao lâu
    public const float FinModeTime = 10f;          // D: chế độ Finisher kéo dài bao nhiêu giây
    public const float AiFinisherChance = 0.5f;    // AI đang vật mà có lượt Finisher: xác suất ra đòn tủ
    public const float SpringGrabMin = 1.9f;       // trên apron bấm S: đối thủ trong đài xa hơn bấy nhiêu m = Springboard bằng đòn vật, gần hơn = vật qua dây

    // ===================== u57 (24/12): nối khoá, Diving lên người đứng, Special, nhảy từ nóc lồng =====================
    public const float LockChainChance = 0.08f;    // cuối mỗi vòng siết 0.8 giây: xác suất người khoá CHUYỂN ĐÒN
    public const float LockCounterChance = 0.06f;  //   ... xác suất người bị khoá COUNTER
    public static int LockTest = 0;                // THỬ: 0 = bình thường, 1 = vòng nào cũng chuyển đòn, 2 = vòng nào cũng counter, 3 = xen kẽ (trong Editor bấm F8 để đổi)
    public const float TopHoming = 1.4f;           // Diving lên người đứng: đường bay bám theo đối thủ nhanh bao nhiêu (m/giây)
    public const float TopHomingMax = 0.7f;        //   ... lệch tối đa bao nhiêu m so với lúc bật
    public const float TopTurnSpeed = 540f;        //   ... tốc độ xoay đối thủ cho đúng hướng (độ/giây)
    public const float DropTurnTime = 0.18f;       // Senton / Standing Moonsault: thời gian quay lưng trước khi bật
    public const float RunDownRange = 4.0f;        // chạy + A khi đối thủ nằm: tầm ra đòn
    public const float RoofDiveRange = 4.6f;       // nhảy từ nóc lồng: đối thủ cách bao xa (theo phương ngang)
    public const float RoofDiveMult = 1.6f;        //   ... nhân sát thương
    public const float RoofDiveSelf = 12f;         //   ... người nhảy tự mất máu
    public const float RoofDiveRate = 0.62f;       //   ... tốc độ hoạt ảnh lúc đang rơi (nhỏ = rơi lâu hơn)
    public const float AiClimbChance = 0.12f;      // AI: mỗi giây, đối thủ nằm gần góc thì leo cột để nhảy
    public const float AiSpecialChance = 0.35f;    // AI: có lượt Finisher thì dùng đòn strike Special

    // ===================== u56 (24/12): leo lên mái Hell in a Cell =====================
    public const float RoofClimbRange = 0.8f;      // đứng ngoài lồng, cách vách dưới bấy nhiêu m + Z = leo lên mái
    public const float RoofClimbRate = 1.25f;      // tốc độ phát hoạt ảnh leo (clip 6.4 giây)
    public const float RoofEdge = 1.3f;            // trên mái, đứng cách mép dưới bấy nhiêu m: bị Big / Running strike hạ gục theo hướng ra ngoài = rơi khỏi mái; Z = leo xuống
    public const float RoofFallDmg = 60f;          // rơi khỏi mái: sát thương (nhân Power người đánh / 50)
    public const float RoofFallDown = 5f;          //   ... nằm lại bao lâu (giây)

    // ===================== u54 (23/12): Irish Whip ngoài đài =====================
    public const float WhipFloorTime = 1.3f;       // chạy theo đà bao lâu (x WhipSpeed 6.5 = ~8.5 m, đủ lên tới gần sân khấu)
    public const float WhipRampAssist = 2.8f;      // lệch giữa ramp / cầu thang dưới bấy nhiêu m thì tự lái vào
    public const float WhipWallDamage = 6f;        // đập vào rào / thành đài / đồ vật: sát thương (nhân Power người quăng / 50)
    public const float WhipWallBalance = 60f;      //   ... tụt Thăng bằng (hết thì ngã)
    public const float WhipWallStun = 1.6f;        //   ... choáng bao lâu (giây)

    // ===================== u53 (23/12): chạy + Z + A = lao ra ngoài đài =====================
    public const float OutDiveMaxOut = 3.0f;       // Đ đứng xa dây quá bấy nhiêu m thì đòn không ra (đánh như thường)
    public const float OutDiveSteer = 0.8f;        // trên không (đã qua dây) tự lái ngang theo Đ tối đa bấy nhiêu m
    public const float OutDiveHitRadius = 0.55f;   // sau khi đã lái mà còn lệch quá bấy nhiêu m = hụt
    public const float OutDiveMaxSlide = 1.3f;     // trúng / rơi cạnh bậc thép, bàn: trượt dọc lối đi tối đa bấy nhiêu m để không nằm xuyên đồ
    public const float OutDiveMissDmg = 12f;       // hụt: tự mất máu
    public const float OutDiveMissDown = 2.8f;     // hụt: nằm lại (giây, nhảy cột hụt là 1.6)
    public const float AiOutDiveChance = 0.12f;    // AI trong đài, Đ đứng ngoài: mỗi giây có bấy nhiêu cơ hội lao ra
    public const float AiOutDiveCool = 20f;        //   ... xong thì nghỉ bấy nhiêu giây
    public const float AccGlassAlpha = 0.38f;      // phụ kiện trong suốt (Flame, tròng kính): độ đậm

    // ===================== u50 (23/12) =====================
    public const float DiveTurnTime = 0.35f;       // đòn nhảy ngược: thời gian quay lưng vào đài trước khi nhảy
    public const float DiveMaxSkew = 40f;          // đường bay lệch khỏi phương vuông góc thân Đ tối đa bao nhiêu độ (0 = luôn vuông góc như Blender)
    public const double FacePaintChance = 0.15;    // ngẫu nhiên: tỉ lệ có face paint
    public const float CommentaryAlong = 3.2f;      // bàn bình luận: vị trí dọc lối đi bên phải (+x), z = 3.2 (cạnh miệng ramp, phía sau)
    public static readonly UnityEngine.Vector3 BalconyTableSpot = new UnityEngine.Vector3(-16.65f, 0f, 3.4f);   // bàn kính trên ban công, sát lan can (x -16.1)
}
