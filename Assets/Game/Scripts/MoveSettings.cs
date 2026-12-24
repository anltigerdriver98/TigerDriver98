using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// Bảng đòn nằm NGOÀI code: StreamingAssets/MoveSettings.txt (mở bằng Notepad để sửa).
// Mỗi dòng: Tên đòn | Sát thương | Các đòn dùng để counter (cách nhau bằng dấu ;) | Độ dễ bị counter A | Mô tả | Ném ra (true/false)
// Sửa file rồi bấm R (đấu lại) hoặc VÀO TRẬN là có hiệu lực, không cần build lại.
public static class MoveSettings
{
    public const string FileName = "MoveSettings.txt";
    public static string FilePath => Path.Combine(Application.streamingAssetsPath, FileName);

    static readonly string[] GroupNames =
    {
        "TRƯỚC MẶT (có cột counter)", "SAU LƯNG (có cột counter)", "NẰM SÀN - khoá (sát thương = máu mất mỗi giây) và đòn quật (sát thương 1 lần)", "BIG ATTACK",
        "ĐẬP ĐỐI THỦ NẰM", "TỪ GÓC ĐÀI / APRON", "ĐỐI THỦ NGỒI TRÊN DÂY", "ĐỐI THỦ DỰA GÓC (đứng gần / chạy tới)",
        "RUNNING GRAPPLE - chạy + S (có cột counter)", "LAO RA NGOÀI ĐÀI - chạy + Z + A (đối thủ đứng ở sàn ngoài)",
        "RUNNING GRAPPLE TỪ SAU LƯNG - chạy + S khi đối thủ quay lưng"
    };

    static MoveDef[] Cat(MoveDef[] a, MoveDef[] b)
    {
        var r = new MoveDef[a.Length + b.Length];
        a.CopyTo(r, 0);
        b.CopyTo(r, a.Length);
        return r;
    }

    static MoveDef[][] Groups()
    {
        return new[]
        {
            FrontOnly(MoveDef.All), MoveDef.AllRear, MoveDef.AllGround, Uniq(Cat(MoveDef.AllBig, MoveDef.AllRunning)), Cat(MoveDef.AllGroundStrike, MoveDef.AllRunDown),
            Cat(MoveDef.AllTopDown, MoveDef.AllTopStand), MoveDef.AllCornerTop, Cat(MoveDef.AllCornerStand, MoveDef.AllCornerRun), MoveDef.AllRunGrab, MoveDef.AllOutDive, MoveDef.AllRunGrabRear
        };
    }

    static MoveDef[] FrontOnly(MoveDef[] a)
    {
        var l = new List<MoveDef>();
        foreach (var m in a) if (!m.rearOnly) l.Add(m);
        return l.ToArray();
    }

    // bỏ đòn trùng (Clothesline có trong cả Big strike lẫn Running strike)
    static MoveDef[] Uniq(MoveDef[] a)
    {
        var l = new List<MoveDef>();
        foreach (var m in a) if (!l.Contains(m)) l.Add(m);
        return l.ToArray();
    }

    // Mô tả mặc định (ghi vào file lần đầu; sau đó sửa trong file là đủ)
    static readonly Dictionary<string, string> DefaultDesc = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "Diving - Missile Dropkick", "Bật từ góc đài, đá hai chân vào ngực đối thủ đang đứng." },
        { "Diving - Flying Clothesline", "Lao từ góc đài, quét cánh tay ngang cổ đối thủ đang đứng." },
        { "Diving - Shoulder Tackle", "Lao từ góc đài, húc vai vào người đối thủ đang đứng." },
        { "Diving - Spear", "Phóng từ góc đài, đâm vai vào bụng và đè đối thủ ngã ngửa." },
        { "Diving - Flying Forearm", "Bay từ góc đài, đập cẳng tay vào mặt đối thủ đang đứng." },
        { "Diving - European Uppercut", "Bay từ góc đài, hất cẳng tay lên cằm đối thủ đang đứng." },
        { "Diving - Knee", "Bay từ góc đài, thúc gối vào mặt đối thủ đang đứng." },
        { "Diving - Spinning Heel Kick", "Nhảy từ góc đài, xoay người quét gót chân vào đầu đối thủ." },
        { "Diving - Flying Headbutt", "Bay từ góc đài, húc trán vào ngực đối thủ đang đứng." },
        { "Diving - Moonsault (Standing)", "Quay lưng vào đài, lộn ngược rồi đè ngã đối thủ đang đứng." },
        { "Diving - Hurricanrana", "Nhảy từ góc đài kẹp cổ đối thủ bằng hai chân rồi quăng họ đi." },
        { "Diving - Tornado DDT", "Nhảy từ góc đài kẹp cổ, xoay nửa vòng rồi cắm đầu đối thủ xuống sàn." },
        { "Diving - Blockbuster", "Lộn qua đầu đối thủ, ôm cổ kéo họ ngã ngửa xuống sàn." },
        { "Diving - Bulldog", "Nhảy vào sau lưng đối thủ, ôm đầu dập mặt họ xuống sàn." },
        { "Diving - Cutter", "Nhảy từ góc đài, khoá đầu trên vai rồi dập mặt đối thủ xuống sàn." },
        { "Diving - Double Knee Facebreaker", "Nhảy từ góc đài, kéo mặt đối thủ đập vào hai đầu gối." },
        { "Diving - Seated Senton", "Nhảy ngồi lên vai đối thủ, đè họ ngã ngửa." },
        { "Diving - Sunset Flip", "Lộn qua lưng đối thủ, ôm eo kéo họ ngã ngửa rồi ghim luôn." },
        { "Diving - Code Red", "Nhảy qua lưng đối thủ, ôm bụng lộn tới kéo họ đập lưng rồi ghim luôn." },
        { "Diving - Canadian Destroyer", "Nhảy qua lưng đối thủ, ôm bụng lộn một vòng cắm đầu họ xuống sàn." },
        // u58
        { "Super Powerbomb", "Nhấc đối thủ khỏi đỉnh cột lên vai rồi dập lưng họ từ trên cao xuống sàn." },
        { "Super Code Red", "Từ trên cột nhảy qua lưng, ôm bụng lộn tới kéo đối thủ rơi xuống rồi ghim luôn." },
        { "Super Spanish Fly", "Ôm đối thủ trên đỉnh cột, cả hai cùng lộn ngược một vòng, đập lưng họ xuống sàn." },
        { "Muscle Buster", "Kê đối thủ dốc ngược trên vai từ cột góc, bước ra rồi ngồi dập xuống sàn." },
        { "Curb Stomp", "Đối thủ quỳ úp, đạp gáy cho mặt họ đập xuống sàn." },
        { "Deadlift Powerbomb", "Ôm hai chân nhấc bổng đối thủ từ dưới sàn lên vai rồi dập lưng họ xuống." },
        { "Deadlift Suplex", "Kẹp cổ nhấc đối thủ từ dưới sàn lên thẳng rồi ngả ra sau quật xuống." },
        { "Deadlift German", "Ôm eo nhấc đối thủ úp từ dưới sàn rồi bật ngửa ra sau quật xuống." },
        { "Catapult", "Kẹp hai chân, ngả ra sau hất đối thủ bay úp mặt xuống sàn." },
        { "Spine Kick", "Dựng đối thủ ngồi dậy rồi đá thẳng vào lưng." },
        { "Front Headlock - Elevated DDT", "Kẹp cổ từ phía trước, nhấc đối thủ lên cao rồi cắm đầu xuống sàn." },
        { "Front Headlock - Underhook DDT", "Kẹp cổ, luồn khoá hai tay đối thủ rồi cắm đầu họ xuống sàn." },
        { "Front Headlock - Elevated Underhook DDT", "Khoá hai tay, nhấc đối thủ dốc ngược rồi cắm đầu xuống sàn." },
        { "Front Headlock - Front Flip DDT", "Kẹp cổ, lộn một vòng về trước kéo đầu đối thủ cắm xuống sàn." },
        { "Rear Running - Face Plant", "Chạy tới từ sau lưng, ấn gáy đối thủ úp mặt xuống sàn." },
        { "Rear Running - Leapfrog", "Chạy tới chống tay nhảy qua lưng đối thủ, đè họ úp xuống sàn." },
        { "Rear Running - Leg Bulldog", "Chạy tới gác chân lên gáy, dập mặt đối thủ xuống sàn." },
        { "Rear Running - Reverse Cross Body", "Chạy tới phóng ngang người vào lưng đối thủ, đè họ úp xuống." },
        { "Rear Running - Reverse Lariat", "Chạy tới vung tay quét vào gáy đối thủ từ phía sau." },
        { "Rear Running - Front Flip Facebuster", "Chạy tới lộn qua vai đối thủ, ôm đầu dập mặt họ xuống sàn." },
        { "Rear Running - TAW DDT", "Bám cổ đu một vòng quanh người đối thủ rồi cắm đầu họ xuống sàn." },
        { "Rear Running - TAW Takedown", "Bám cổ đu một vòng quanh người rồi kéo đối thủ ngã ngửa." },
        { "Rear Running - TAW Hurricanrana", "Đu một vòng quanh người, kẹp chân vào cổ rồi quăng đối thủ đi." },
        { "Rear Running - TAW Reverse DDT", "Đu một vòng quanh người, khoá đầu ngược rồi cắm gáy đối thủ xuống sàn." },
        { "Rear Running - TAW Falling Reverse DDT", "Đu một vòng quanh người, khoá đầu ngược rồi ngã người đập gáy đối thủ xuống sàn." },
        { "Elbow Drop", "Bật lên giáng khuỷu tay vào ngực đối thủ nằm." },
        { "Body Splash", "Bật lên rồi đè cả thân người xuống đối thủ nằm." },
        { "Knee Drop", "Bật lên giáng một đầu gối vào ngực đối thủ nằm." },
        { "Forward Elbow Drop", "Lao người tới, ngực úp, cắm khuỷu tay vào đối thủ nằm." },
        { "Double Knee Drop", "Bật lên giáng cả hai đầu gối vào đối thủ nằm." },
        { "Leg Drop", "Bật lên quật chân ngang cổ đối thủ nằm." },
        { "Fist Drop", "Nhảy xuống giáng nắm đấm vào trán đối thủ nằm." },
        { "Headbutt Drop", "Ngả người húc trán vào đối thủ nằm." },
        { "Senton", "Quay lưng, bật ngả ra sau rơi lưng xuống đối thủ nằm." },
        { "Jumping Double Stomp", "Bật lên giẫm cả hai chân vào bụng đối thủ nằm." },
        { "Standing Moonsault", "Quay lưng, lộn ngược tại chỗ rồi đè xuống đối thủ nằm." },
        { "Standing Shooting Star", "Bật tới, lộn ngược ra sau rồi đè xuống đối thủ nằm." },
        { "Running Leg Drop", "Chạy đà, bật lên quật chân ngang cổ đối thủ nằm." },
        { "Rolling Senton", "Chạy đà lộn một vòng dưới sàn rồi bật lên rơi lưng xuống đối thủ nằm." },
        { "Code Red", "Kẹp đầu đối thủ giữa háng, ôm bụng lộn tới kéo họ đập lưng rồi ghim luôn." },
        { "Canadian Destroyer", "Kẹp đầu đối thủ giữa háng, ôm bụng cùng lộn một vòng cắm đầu họ xuống sàn." },
        { "Running - Code Red", "Chạy tới nhảy qua lưng, ôm bụng lộn kéo đối thủ đập lưng rồi ghim luôn." },
        { "Running - Canadian Destroyer", "Chạy tới nhảy qua lưng, ôm bụng lộn một vòng cắm đầu đối thủ." },
        { "Lock - Bear Hug", "Ôm chặt ngang lưng, nhấc đối thủ khỏi sàn rồi siết." },
        { "Front Headlock - Guillotine", "Kẹp cổ đối thủ dưới nách từ phía trước, siết lên." },
        { "Lock - Choke Lift", "Bóp cổ bằng hai tay rồi nhấc đối thủ lên khỏi sàn." },
        { "Lock - Standing Kimura", "Khoá cổ tay, bẻ cánh tay đối thủ ra sau lưng." },
        { "Lock - Sleeper Hold", "Từ phía sau vòng tay siết cổ cho đối thủ ngủ gục." },
        { "Lock - Cobra Clutch", "Từ phía sau, kéo tay đối thủ vắt ngang cổ chính họ rồi siết." },
        { "Lock - Full Nelson", "Luồn hai tay dưới nách từ phía sau, ấn gáy đối thủ xuống." },
        { "Lock - Torture Rack", "Vác ngửa đối thủ ngang vai, kéo đầu và chân bẻ cong lưng." },
        { "Lock - Abdominal Stretch", "Quấn chân, vặn nghiêng thân đối thủ kéo căng bụng sườn." },
        { "Lock - Gory Special", "Cõng ngược lưng đối vào lưng, kéo căng tay và chân đối thủ." },
        { "Triangle Choke", "Kẹp cổ và một tay đối thủ bằng hai chân thành hình tam giác." },
        { "Rear Naked Choke (Supine)", "Nằm dưới lưng đối thủ, vòng tay siết cổ." },
        { "Kimura", "Khoá cổ tay, bẻ cánh tay đối thủ ngược lên lưng." },
        { "Crossface", "Khoá một tay bằng chân, kéo ngang mặt đối thủ ra sau." },
        { "Rear Naked Choke (Prone)", "Nằm đè trên lưng, vòng tay siết cổ đối thủ úp." },
        { "Sharpshooter", "Bắt chéo hai chân đối thủ, lật úp rồi ngồi ngả ra sau." },
        { "Boston Crab", "Kẹp hai chân, lật úp đối thủ rồi ngồi lên lưng kéo chân." },
        { "STF", "Khoá chân đối thủ, nằm đè lên lưng rồi kéo mặt ra sau." },
        { "Half Crab", "Ngồi lên lưng đối thủ úp, kéo ngược một chân." },
        { "Anaconda Vise", "Khoá cổ kèm một tay đối thủ bằng hai tay, siết sát ngực." },
        { "Lying Dragon Sleeper", "Nằm ngửa, kẹp cổ đối thủ ngửa ra sau." },
        { "Dragon Sleeper", "Quỳ sau lưng, kẹp cổ đối thủ ngửa ra và kéo lên." },
        { "Head Scissors", "Kẹp đầu đối thủ giữa hai chân rồi siết." },
        { "Straitjacket Choke", "Bắt chéo hai tay đối thủ quanh cổ họ rồi kéo từ phía sau." },
        { "Mandible Claw", "Ấn tay vào miệng, giữ hàm ghì đối thủ xuống sàn." },
        { "Rings of Saturn", "Khoá cả hai tay đối thủ úp, bẻ ngược lên." },
        { "Bow and Arrow", "Nằm ngửa, đội đối thủ trên đầu gối và bẻ cong lưng họ." },
        { "Fujiwara Armbar", "Nằm đè lên vai đối thủ úp, kéo thẳng cánh tay lên." },
        { "Texas Cloverleaf", "Đan hai chân đối thủ, lật úp rồi ngồi ngả ra sau." },
        { "Liontamer", "Lật úp đối thủ, chống gối lên lưng và kéo gập hai chân." },
        { "Spinning Toe Hold", "Xoay người quanh chân đối thủ, vặn bàn chân." },
        { "Heel Hook", "Kẹp chân đối thủ, móc gót rồi vặn khớp gối." },
        { "Kneebar", "Ôm thẳng chân đối thủ, đẩy hông bẻ khớp gối." },
        { "Stump Puller", "Ngồi sau vai đối thủ, kéo hai chân họ về phía đầu." },
        { "Muta Lock", "Khoá chân đối thủ úp, ngả ra sau kéo đầu họ." },
        { "Romero Special (Surfboard)", "Khoá chân và tay, ngả ra sau nhấc bổng đối thủ lên trời." },
        { "Calf Crusher", "Kẹp chân đối thủ úp, kéo ép bắp chân." },
        { "Grapevine Ankle Lock", "Quấn chân đối thủ rồi nằm xuống xoắn cổ chân." },
        { "Cattle Mutilation", "Khoá hai tay đối thủ úp, bắc cầu qua lưng kéo ngược lên." },
        { "Rear Waistlock - Rolling Suplex", "Ôm eo từ phía sau, quật German rồi không buông tay, lăn người dậy quật tiếp lần nữa." },
        { "Rear Waistlock - Rolling Pin", "Ôm eo từ phía sau, lăn ngược cuộn đối thủ rồi ghim luôn xuống sàn." },
        { "Rear Waistlock - Facebuster", "Ôm eo nhấc bổng từ phía sau rồi úp mặt đối thủ xuống sàn." },
        { "Rear Waistlock - Sitout Facebuster", "Ôm eo nhấc bổng từ phía sau, ngồi phịch xuống úp mặt đối thủ." },
        { "Electric Chair - Sitout Slam", "Đối thủ ngồi trên vai, hất ra trước rồi ngồi phịch xuống đập lưng họ." },
        { "Electric Chair - Facebuster", "Đối thủ ngồi trên vai, hất ra trước cho họ úp mặt xuống sàn." },
        { "Electric Chair - Sitout Facebuster", "Đối thủ ngồi trên vai, hất ra trước rồi ngồi phịch xuống úp mặt họ." },
        { "Hurricanrana - Pin", "Nhảy lên cổ đối thủ, kẹp chân lật họ xuống rồi ngồi đè ghim luôn." },
        { "Hurricanrana - Driver", "Nhảy lên cổ đối thủ, kẹp chân lật ngược cắm đầu họ xuống sàn." },
        { "Hurricanrana - Seated Senton", "Nhảy ngồi lên vai đối thủ, đè họ ngã ngửa rồi ngồi phịch lên ngực." },
        { "Suicide Dive", "Chạy đà, lao người giữa dây 2 và dây trên cùng, húc vai vào đối thủ đứng ngoài đài." },
        { "Plancha", "Chạy đà, bật qua dây trên cùng, xoay ngang cả thân đè lên đối thủ đứng ngoài đài." },
        { "Tope con Hilo", "Chạy đà, lộn nhào về trước qua dây trên cùng, rơi lưng vào đối thủ đứng ngoài đài." },
        { "Handspring Moonsault", "Chống tay lộn hai vòng lấy đà, moonsault qua dây trên cùng xuống đối thủ đứng ngoài đài." },
        { "Body Slam", "Bế đối thủ ngang người rồi đập lưng xuống sàn. Đòn nền tảng của mọi đô vật." },
        { "Side - Falling Slam", "Kéo đối thủ sang bên hông, nhấc nằm ngang rồi ngã sấp người đập lưng họ xuống sàn (Rock Bottom)." },
        { "Side - Slam", "Kéo đối thủ sang bên hông, nhấc lên rồi đứng quật lưng họ xuống sàn." },
        { "Side - Sitout Slam", "Kéo đối thủ sang bên hông, nhấc lên rồi ngồi phịch xuống quật lưng họ (Side Effect)." },
        { "Side - Suplex", "Kéo đối thủ sang bên hông, nhấc lên rồi ngả người ra sau ném họ lộn qua." },
        { "Side - Moonsault Slam", "Kéo đối thủ sang bên hông rồi cả hai cùng lộn ngược trên không, đập lưng đối thủ xuống sàn." },
        { "Rear Leap - Seated Senton", "Từ sau lưng bật nhảy lên, ngồi phịch lên lưng đối thủ đang gập người, ép họ úp mặt xuống sàn." },
        { "Rear Leap - Reverse Hurricanrana", "Leo lên vai đối thủ từ phía sau, lộn ngược ra sau, dùng hai chân kẹp đầu quật họ xuống." },
        { "Rear Leap - Front Roll Up", "Nhảy ngồi lên vai đối thủ từ phía sau rồi lộn về trước, cuộn đối thủ lăn theo (Victory Roll)." },
        { "Rear Facelock - Suplex", "Khoá đầu ngược từ sau, nhấc đối thủ lộn ngược áp ngực rồi ngả ra sau ném họ." },
        { "Rear Facelock - Falling Slam", "Khoá đầu ngược từ sau, đổ người úp xuống, kéo đối thủ đập lưng xuống sàn." },
        { "Rear Facelock - Sitout Slam", "Khoá đầu ngược, nhấc đối thủ nằm ngang trước ngực rồi ngồi bệt quật xuống." },
        { "Rear Facelock - Rolling Facebuster", "Khoá đầu ngược, cả hai xoay một vòng như bánh xe rồi đập mặt đối thủ xuống sàn." },
        { "Rear Facelock - Inverted DDT", "Khoá đầu ngược, bật ngửa ra sau, cắm gáy và lưng trên của đối thủ xuống sàn." },
        { "Spinning Ripcord - Rainmaker", "Nắm cổ tay giật xoay đối thủ quay lại rồi lao tới vung lariat (Rainmaker)." },
        { "Spinning Ripcord - Rain Trigger", "Giật xoay đối thủ quay lại rồi nhảy lên thúc gối vào mặt (Rain Trigger)." },
        { "Electric Chair - One-Winged Angel", "Nhấc đối thủ ngồi lên vai, khoá đầu gập xuống rồi nhảy ngồi bệt, cắm vai gáy họ xuống sàn." },
        { "Suplex - Snap", "Kẹp cổ rồi giật ngược đối thủ ra sau, nhanh và gọn." },
        { "Belly to belly - Throw", "Ôm bụng đối thủ, hất qua hông ném xuống sàn." },
        { "Suplex - Vertical", "Nhấc đối thủ dốc ngược đầu lên trời, giữ thẳng rồi thả rơi xuống." },
        { "Suplex - Brainbuster", "Dốc ngược đối thủ rồi quật đầu-vai xuống sàn thật mạnh." },
        { "Suplex - Inverted", "Nhấc ngược đối thủ rồi ngả người ra sau quật xuống." },
        { "Powerbomb", "Vác đối thủ lên vai rồi dập mạnh lưng xuống sàn." },
        { "Fireman Carry - Slam", "Vác đối thủ ngang vai kiểu lính cứu hoả, xoay người rồi ném xuống." },
        { "Front Headlock - DDT", "Kẹp đầu đối thủ trước ngực, ngả ra sau cắm đầu xuống sàn (DDT)." },
        { "Snapmare - Facebuster", "Quăng đối thủ qua vai ngồi xuống, rồi đập mặt vào đầu gối." },
        { "Hurricanrana", "Nhảy lên cổ đối thủ, xoay người quăng họ qua đầu bằng hai chân." },
        { "Press - Slam", "Nâng đối thủ thẳng lên đỉnh đầu, đứng giữ vài giây rồi ném xuống." },
        { "Back to belly - Kneeling Driver", "Chui đầu vào háng, nhấc đối thủ dốc ngược sau lưng rồi quỳ gối cắm đầu họ xuống sàn." },
        { "Back to belly - Sitout Driver", "Nhấc đối thủ dốc ngược sau lưng rồi ngồi phịch xuống cắm đầu họ xuống sàn." },
        { "Back to belly - Slam", "Nhấc đối thủ dốc ngược sau lưng rồi quật họ qua đầu, đập lưng xuống sàn." },
        { "Back to belly - Sitout Slam", "Nhấc đối thủ sau lưng, quật qua đầu và ngồi phịch xuống đập lưng họ." },
        { "Backdrop - Suplex", "Ôm eo từ sau, nhấc bổng rồi ngả người ra sau quật đối thủ qua vai." },
        { "Backdrop - Driver", "Ôm eo từ sau, nhấc rồi ngả ra sau cắm đầu đối thủ xuống sàn." },
        { "Backdrop - Spinout Powerbomb", "Ôm eo từ sau, xoay đối thủ lên vai rồi dập lưng họ xuống sàn." },
        { "Backdrop - Spinout Sitout Powerbomb", "Ôm eo từ sau, xoay đối thủ lên vai rồi ngồi phịch xuống dập lưng họ." },
        { "Backdrop - Facebuster", "Ôm eo từ sau, nhấc rồi ném đối thủ về trước đập mặt xuống sàn." },
        { "Backdrop - Sitout Facebuster", "Ôm eo từ sau, nhấc rồi ngồi xuống ném đối thủ đập mặt xuống sàn." },
        { "Headlock - Takedown", "Kẹp đầu bên hông, quỳ xuống kéo đối thủ lộn ngửa xuống sàn." },
        { "Headlock - Bulldog", "Kẹp đầu bên hông, nhảy lệch rồi ngồi xuống kéo mặt đối thủ đập sàn." },
        { "Headlock - Driver", "Kẹp đầu bên hông, ngả người ra sau rồi cắm đầu đối thủ xuống sàn." },
        { "Underhook - Suplex", "Kẹp đầu giữa đùi, nhấc ngược đối thủ rồi hất qua đầu ra sau." },
        { "Underhook - Facebuster", "Kẹp đầu giữa đùi, nhấc ngược rồi quỳ xuống đập mặt đối thủ xuống sàn." },
        { "Underhook - Sitout Facebuster", "Kẹp đầu giữa đùi, nhấc ngược rồi ngồi xuống đập mặt đối thủ xuống sàn." },
        { "Underhook - Kneeling Piledriver", "Kẹp đầu giữa đùi, nhấc ngược rồi quỳ gối cắm đầu đối thủ xuống sàn." },
        { "Underhook - Sitout Piledriver", "Kẹp đầu giữa đùi, nhấc ngược rồi ngồi phịch xuống cắm đầu đối thủ." },
        { "Underhook - Powerbomb", "Kẹp đầu giữa đùi, nhấc đối thủ lên vai rồi dập lưng họ xuống sàn." },
        { "Underhook - Sitout Powerbomb", "Kẹp đầu giữa đùi, nhấc đối thủ lên vai rồi ngồi xuống dập lưng họ." },
        { "Belly to belly - Slam", "Ôm eo, nhấc bổng rồi ngả người đập lưng đối thủ (Spinebuster)." },
        { "Piledriver - Sitout Driver", "Kẹp đầu đối thủ giữa hai chân, ngồi phịch xuống cắm đầu xuống sàn." },
        { "Shoulder - Kneeling Driver", "Vác đối thủ trên vai rồi quỳ gối, dập lưng-cổ xuống đầu gối (Tombstone)." },
        { "Powerbomb - Sitout", "Nhấc đối thủ lên rồi ngồi phịch xuống, quật lưng họ xuống sàn." },
        { "Snapmare - Takedown", "Giật đối thủ qua vai quật ngồi xuống sàn." },
        { "Snapmare - Sitout Jawbreaker", "Quăng đối thủ qua vai, ngồi xuống đập hàm vào đầu gối." },
        { "German Suplex", "Ôm eo từ phía sau, ngả ra sau quật đối thủ qua đầu." },
        { "Electric Chair", "Vác đối thủ ngồi trên vai từ phía sau, rồi đập mạnh xuống." },
        { "Clothesline", "Chạy tới vung cánh tay quét ngang cổ đối thủ." },
        { "Big Boot", "Chạy tới đạp thẳng bàn chân vào mặt đối thủ." },
        { "Front Dropkick", "Bật người lên không, đá hai chân vào ngực đối thủ." },
        { "Cross Body", "Lao người ngang vào đối thủ, ép họ ngã nằm dưới mình." },
        { "Armbar", "Khoá cánh tay đối thủ, kéo thẳng và bẻ ngược khớp khuỷu." },
        { "Ankle Lock", "Kẹp cổ chân đối thủ, xoắn mạnh gây đau khớp." },
        { "Camel Clutch", "Ngồi lên lưng đối thủ, kéo đầu họ ngửa ra sau." },
        { "Figure Four Leglock", "Vắt chân đối thủ thành số 4 rồi ép khớp gối và cổ chân." },
        { "Front Facelock", "Nằm đè lên đầu đối thủ úp, siết đầu họ bằng hai tay." },
        { "Swanton Bomb", "Từ trên cao, lộn ngược về sau rồi rơi bụng xuống đối thủ nằm." },
        { "Moonsault", "Từ trên cao, lộn ngược về sau rồi rơi bụng xuống đối thủ nằm." },
        { "Diving - Elbow Drop", "Bật cao, xoay nghiêng người, cắm khuỷu tay phải vào ngực đối thủ nằm." },
        { "Diving - Frog Splash", "Bật lên gập người trên không rồi bung ra, đè bụng xuống đối thủ." },
        { "Diving - Forward Elbow Drop", "Lao tới ngực úp, tiếp đất bằng hai gối và cắm khuỷu tay vào ngực." },
        { "Diving - Knee Drop", "Nhảy xuống cắm gối phải vào ngực đối thủ." },
        { "Diving - Fist Drop", "Nhảy xuống quỳ một gối, giáng nắm đấm vào trán." },
        { "Diving - Forearm", "Nhảy xuống quỳ một gối, đập ngang cẳng tay vào mặt." },
        { "Diving - Headbutt", "Bay ngang người, lao trán vào ngực đối thủ." },
        { "Diving - Leg Drop", "Nhảy xuống ngồi bệt, quật chân phải ngang cổ đối thủ." },
        { "Diving - Jumping Stomp", "Nhảy xuống giẫm một chân lên ngực rồi bước qua." },
        { "Diving - Jumping Double Stomp", "Nhảy xuống giẫm cả hai chân lên bụng đối thủ." },
        { "Diving - Moonsault", "Quay lưng vào đài, lộn ngược một vòng, đè ngực xuống đối thủ." },
        { "Diving - Corkscrew Moonsault", "Moonsault kèm xoay dọc thân một vòng." },
        { "Diving - Double Rotation Moonsault", "Quay lưng vào đài, lộn ngược gần hai vòng rồi đè xuống." },
        { "Diving - Corkscrew Splash", "Lao tới xoay dọc thân một vòng rồi đè bụng xuống." },
        { "Diving - Shooting Star", "Nhảy tới nhưng lộn ngược ra sau, đè ngực xuống đối thủ." },
        { "Diving - 450 Splash", "Lộn tới hơn một vòng rồi đè bụng xuống đối thủ." },
        { "Diving - Corkscrew Shooting Star", "Shooting Star kèm xoay dọc thân một vòng." },
        { "Diving - Reverse 450", "Quay lưng vào đài, nhảy lùi, lộn tới hơn một vòng rồi đè xuống." },
        { "Diving - Phoenix Splash", "Quay lưng vào đài, xoay nửa vòng rồi lộn tới, đè xuống." },
        { "Diving - Swanton Bomb", "Lao tới lộn vòng, rơi lưng xuống người đối thủ." },
        { "Diving - 630 Senton", "Lộn tới gần hai vòng, rơi lưng xuống người đối thủ." },
        { "Diving - Corkscrew Senton", "Lộn tới kèm xoay dọc thân, rơi lưng xuống đối thủ." },
        { "Diving - Reverse Senton", "Quay lưng vào đài, khoanh tay ngả thẳng ra sau, rơi lưng xuống đối thủ." },
        { "Diving - Reverse Double Rotation Senton", "Quay lưng vào đài, lộn ngược hơn một vòng, rơi lưng xuống đối thủ." },
        { "Missile Dropkick", "Nhảy từ góc đài, đá hai chân vào đối thủ đang đứng." },
        { "Superplex", "Kéo đối thủ ngồi trên dây góc rồi quật cả hai xuống sàn." },
        { "Frankensteiner", "Kẹp cổ đối thủ ngồi trên dây góc bằng hai chân rồi lật họ xuống." },
        { "Body - Sitout Scoop Slam", "Bế đối thủ lên cao ngược chân, ngồi phịch xuống đập lưng họ." },
        { "Body - Fallaway Slam", "Nhấc đối thủ rồi xoay quăng họ ra sau lưng mình." },
        { "Body - Falling Powerslam", "Bế ngang đối thủ rồi ngã thẳng về trước đè lên họ." },
        { "Shoulder - Falling Powerslam", "Vác đối thủ trên một vai rồi ngã thẳng ra, đè họ xuống sàn." },
        { "Shoulder - Sitout Side Powerslam", "Vác đối thủ trên vai, ngồi xuống quăng họ nằm ngửa bên cạnh." },
        { "Shoulder - Sitout Driver", "Vác đối thủ trên vai, ngồi xuống đập họ nằm úp rồi lật ngửa." },
        { "Belly to belly - Overhead Suplex", "Ôm bụng đối thủ, ngả ra sau quăng họ bay qua đầu." },
        { "Belly to belly - Flapjack", "Ôm bụng đối thủ, hất họ lên rồi úp mặt họ xuống sàn." },
        { "Belly to belly - Bridge Suplex", "Ôm bụng, ưỡn người cầu vồng quật đối thủ và giữ họ để ghim." }
    };

    // Đọc file (chưa có thì tạo từ giá trị mặc định trong code). An toàn: lỗi thì giữ giá trị mặc định.
    public static void Load()
    {
        try
        {
            string path = FilePath;
            if (!File.Exists(path)) Write(path);
            Apply(File.ReadAllText(path, Encoding.UTF8), path);
        }
        catch (Exception e)
        {
            Debug.LogWarning("MoveSettings: không đọc được file, dùng giá trị mặc định. " + e.Message);
        }
    }

    static void Apply(string text, string path)
    {
        var byName = new Dictionary<string, MoveDef>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in Groups())
            foreach (var m in g) byName[m.name] = m;
        var front = MoveDef.WithCounterCols();   // trước mặt + sau lưng + running grapple (u37): có cột counter
        var seen = new HashSet<MoveDef>();
        bool needUpgrade = false;   // u33: dòng đòn trước mặt / sau lưng chưa có cột 6 (Ném ra); u40: chưa có cột 7 (Stall)
        byName["Front facelock - Headdrop"] = MoveDef.Ddt; byName["Lock - Standing Guillotine"] = MoveDef.LkGuillotine;   // u58: tên cũ
        byName["Front Waistlock Lift - Slam"] = MoveDef.Spinebuster;   // tên cũ (đã đổi thành Belly to belly - Slam)
        foreach (var kv in byName) { string dd; if (string.IsNullOrEmpty(kv.Value.desc) && DefaultDesc.TryGetValue(kv.Key, out dd)) kv.Value.desc = dd; }

        foreach (var raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#' || line[0] == '[') continue;
            var parts = line.Split('|');
            if (parts.Length < 2) { Debug.LogWarning("MoveSettings: dòng sai định dạng: " + line); continue; }
            string name = parts[0].Trim();
            MoveDef m;
            if (!byName.TryGetValue(name, out m)) { Debug.LogWarning("MoveSettings: không có đòn '" + name + "'"); continue; }
            seen.Add(m);
            float dmg;
            if (float.TryParse(parts[1].Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out dmg)) m.damage = Mathf.Max(0f, dmg);
            else Debug.LogWarning("MoveSettings: sát thương không phải số ở đòn '" + name + "'");

            if (parts.Length >= 5 && parts[4].Trim().Length > 0) m.desc = parts[4].Trim();
            if (parts.Length >= 4)
            {
                float a;
                string at = parts[3].Trim().Replace(',', '.');
                if (at.Length > 0 && float.TryParse(at, NumberStyles.Float, CultureInfo.InvariantCulture, out a)) m.counterEase = Mathf.Max(0f, a);
            }

            if (!front.Contains(m)) continue;
            // cột 6: Ném ra (true/false) - sát dây quay mặt ra ngoài lúc quật thì ném đối thủ ra apron / sàn
            if (parts.Length >= 6)
            {
                string t = parts[5].Trim().ToLowerInvariant();
                if (t == "true" || t == "1" || t == "co" || t == "có") m.throwOut = true;
                else if (t == "false" || t == "0" || t == "khong" || t == "không") m.throwOut = false;
            }
            else needUpgrade = true;
            // u40 cột 7: Stall (true = dừng giữ thế, false = ra đòn liền). Chỉ đổi được đòn làm sẵn (baked).
            if (parts.Length >= 7)
            {
                string t = parts[6].Trim().ToLowerInvariant();
                bool? st = null;
                if (t == "true" || t == "1" || t == "co" || t == "có") st = true;
                else if (t == "false" || t == "0" || t == "khong" || t == "không") st = false;
                if (st.HasValue)
                {
                    var k = st.Value ? MoveKind.Full : MoveKind.Instant;
                    if (k != m.kind)
                    {
                        if (string.IsNullOrEmpty(m.baked)) Debug.LogWarning("MoveSettings: '" + name + "' không đổi được Stall (đòn dựng bằng code)");
                        else m.kind = k;
                    }
                }
            }
            else needUpgrade = true;
            var counters = new List<string>();
            if (parts.Length >= 3)
            {
                foreach (var c in parts[2].Split(';'))
                {
                    string cn = c.Trim();
                    if (cn.Length == 0) continue;
                    MoveDef cm;
                    if (byName.TryGetValue(cn, out cm) && front.Contains(cm)) counters.Add(cm.name);
                    else Debug.LogWarning("MoveSettings: '" + name + "' có đòn counter '" + cn + "' không tồn tại (chỉ dùng đòn nhóm TRƯỚC MẶT / SAU LƯNG)");
                }
            }
            m.counters = counters.ToArray();
        }

        // u33: file cũ chưa có cột Ném ra: lưu bản sao rồi ghi lại cả file (giữ nguyên các số đã sửa)
        if (needUpgrade)
        {
            try
            {
                File.Copy(path, path.Replace(".txt", "_backup_u40.txt"), true);
                Write(path);
                Debug.Log("MoveSettings: đã thêm cột 6 'Ném ra' / cột 7 'Stall' vào file (bản cũ: MoveSettings_backup_u40.txt)");
                return;
            }
            catch (Exception e) { Debug.LogWarning("MoveSettings: không nâng cấp được file: " + e.Message); }
        }

        // Đòn mới thêm vào code mà file chưa có: ghi nối vào cuối file
        var missing = new List<MoveDef>();
        foreach (var g in Groups())
            foreach (var m in g)
                if (!seen.Contains(m)) missing.Add(m);
        if (missing.Count > 0)
        {
            var sb = new StringBuilder();
            sb.Append("\n[ĐÒN MỚI - TỰ THÊM VÀO]\n");
            foreach (var m in missing) sb.Append(Line(m, front.Contains(m))).Append('\n');
            File.AppendAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
    }

    static string Line(MoveDef m, bool isFront)
    {
        string s = m.name + " | " + m.damage.ToString("0.##", CultureInfo.InvariantCulture);
        string d = m.desc;
        if (string.IsNullOrEmpty(d)) DefaultDesc.TryGetValue(m.name, out d);
        string c = "";
        if (isFront)
        {
            string[] names = m.counters != null ? m.counters : MoveDef.DefaultCounterNames(m);
            c = string.Join("; ", names);
        }
        return s + " | " + c + " | " + (isFront ? m.counterEase.ToString("0.##", CultureInfo.InvariantCulture) : "") + " | " + (d ?? "")
            + (isFront ? " | " + (m.throwOut ? "true" : "false") + " | " + (m.kind == MoveKind.Full ? "true" : "false") : "");
    }

    static void Write(string path)
    {
        var sb = new StringBuilder();
        sb.Append("# MoveSettings.txt - BẢNG ĐÒN (sửa bằng Notepad, lưu lại, rồi bấm R trong game)\n");
        sb.Append("# Mỗi dòng:  Tên đòn | Sát thương | Các đòn dùng để counter (cách nhau bằng dấu ;) | Độ dễ bị counter A | Mô tả | Ném ra | Stall\n");
        sb.Append("# - Tên đòn phải đúng như trong game (không phân biệt hoa thường). Dòng bắt đầu bằng # hoặc [ là chú thích.\n");
        sb.Append("# - Sát thương là số gốc (chưa nhân sức mạnh). Đòn khoá nằm sàn và khoá đứng (Lock - ...): máu mất mỗi giây.\n");
        sb.Append("# - Cột counter dùng cho nhóm TRƯỚC MẶT và SAU LƯNG: khi đòn này đang được ra, người bị vật bấm trúng vùng đỏ\n");
        sb.Append("#   thì phản bằng MỘT đòn ngẫu nhiên trong danh sách. Để trống = đòn này không bị counter.\n");
        sb.Append("#   Chỉ dùng được tên các đòn nhóm TRƯỚC MẶT / SAU LƯNG (liệt kê ở cuối file).\n");
        sb.Append("# - Độ dễ bị counter A (cột 4, nhóm TRƯỚC MẶT / SAU LƯNG): 1 = bình thường (độ dài 15), 0 = không bao giờ bị counter, 2 = vùng đỏ rộng gấp đôi.\n");
        sb.Append("#   Vùng đỏ thực tế = A x (Kỹ thuật người phòng thủ / 50) x (0.5 nếu đòn tủ).\n");
        sb.Append("# - Mô tả (cột 5) hiện trong màn tạo đô vật khi chọn đòn.\n");
        sb.Append("# - Ném ra (cột 6, nhóm TRƯỚC MẶT / SAU LƯNG): true = đứng sát dây quay mặt ra ngoài lúc quật thì ném đối thủ ra ngoài\n");
        sb.Append("#   (trong đài: 50% rơi xuống apron, 50% xuống sàn; trên apron quay ra ngoài: xuống sàn; quay vào trong: quật vào đài). false = không.\n");
        sb.Append("# - Stall (cột 7, nhóm TRƯỚC MẶT / SAU LƯNG / CHẠY + S): true = nhấc lên rồi dừng giữ thế (bấm nút mới quật), false = ra đòn liền một mạch.\n");
        sb.Append("#   Đòn chạy + S luôn ra liền. Đòn pin tức thì không nên đổi.\n\n");
        var groups = Groups();
        var front = MoveDef.WithCounterCols();
        for (int i = 0; i < groups.Length; i++)
        {
            sb.Append('[').Append(GroupNames[i]).Append("]\n");
            foreach (var m in groups[i]) sb.Append(Line(m, front.Contains(m))).Append('\n');
            sb.Append('\n');
        }
        sb.Append("# Tên các đòn dùng được trong cột counter (TRƯỚC MẶT + SAU LƯNG):\n");
        foreach (var m in MoveDef.CounterPool) sb.Append("#   ").Append(m.name).Append('\n');
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }
}
