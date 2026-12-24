using System.Collections;
using UnityEngine;

// FINISHER: thanh nạp dần khi gây / chịu sát thương và khi counter thành công.
// u58: phím D (hoặc bấm hình tròn Finisher ở góc màn hình) = tốn 1 lượt, bật chế độ Finisher trong Tune.FinModeTime giây.
//   Lúc đang bật: vật rồi bấm S (không giữ mũi tên) = đòn tủ; bấm đúng nút của đòn Special = Special. Trúng 1 đòn là hết; hụt / bị counter thì thử lại được khi còn giờ.
// Đòn tủ: sát thương ×2, vùng counter chỉ còn 1/3, đối thủ nằm lâu hơn và dễ bị đè 3 trong 10 giây.
// Cũng chứa KO "10 count": hết máu mà nằm sàn thì bị đếm, bấm liên tục để gượng dậy.
public partial class Wrestler
{
    public const float FinisherMax = 100f;
    const float FinGainDealt = 1.2f, FinGainTaken = 0.6f, FinGainCounter = 15f;
    public const float FinDamageMult = 2f;

    [System.NonSerialized] public MoveDef finisherMove;
    [System.NonSerialized] public MoveDef finisherRearMove;   // u39: đòn tủ sau lưng
    [System.NonSerialized] public float finisherMeter, finisherStunT;
    [System.NonSerialized] public bool finishing;
    [System.NonSerialized] public int finisherStock;   // số lượt Finisher đang có (Tune.FinisherStockMax)
    public bool FinisherReady { get { return finisherStock > 0; } }
    public bool AuraFull => finisherStock >= Tune.FinisherStockMax;   // đủ lượt tối đa: vòng Aura đầy và nhấp nháy

    // ----- KO 10 count -----
    [System.NonSerialized] public bool koHold;
    float koMash;
    const float KoMashNeed = 14f;

    bool regenOn;

    void TickFinisher(float dt)
    {
        if (finisherStunT > 0f) finisherStunT -= dt;
        if (finModeT > 0f && !MatchOver)
        {
            // đang giữ thế / đang ra đòn / đang leo thì đồng hồ dừng; bị đánh, bị giữ, nằm sàn thì vẫn chạy
            bool busy = finishing || State == WState.Attacking || State == WState.Grappling || State == WState.Setup || State == WState.GroundGrab || State == WState.Climbing;
            if (!busy) finModeT -= dt;
            if (finModeT <= 0f) { finModeT = 0f; Say(displayName + ": hết giờ Finisher"); }
        }
        TickBalance(dt);
        // W3D.V1.1: hồi máu chỉ khi máu < 10% (đến 30%), tốc độ 1 x (100 + Sức bền)/100 mỗi giây
        if (!MatchOver && HP > 0f && !koHold)
        {
            float pct = HPPercent;
            if (pct < 0.10f) regenOn = true; else if (pct >= 0.30f) regenOn = false;
            // tốc độ nhân theo máu tối đa / (100 + Sức mạnh) để thời gian hồi 30% máu như cũ
            if (regenOn) HP = Mathf.Min(maxHP * 0.30f, HP + (100f + stamina) / 100f * (maxHP / (100f + strength)) * dt);
        }
        if (finishing && State != WState.Attacking && State != WState.Setup && State != WState.Grappling && !DiveTurning) finishing = false;
    }

    void ResetFinisher()
    {
        finisherMeter = 0f; finisherStock = 0; finisherStunT = 0f; finishing = false; finModeT = 0f;
        koHold = false; koMash = 0f; regenOn = false;
        ResetBalance();
    }

    // Gọi từ Damage(): nạp thanh cho người chịu đòn và người ra đòn
    void OnDamaged(float d)
    {
        if (d <= 0f || MatchOver) return;
        var atk = FindAttacker();
        lastAttacker = atk; lastAttackedT = Time.time;
        if (isPlayer && atk != null && atk != opponent) SetTarget(atk, "bị đánh");   // trận nhiều người: quay sang người đang đánh mình
        if (atk != null && atk.finishing) return;   // đòn tủ không nạp thanh
        AddFinisher(d * FinGainTaken);
        if (atk != null) atk.AddFinisher(d * FinGainDealt);
    }

    void AddFinisher(float v)
    {
        if (MatchOver || finishing || v <= 0f) return;
        bool was = FinisherReady;
        int before = finisherStock;
        finisherMeter += v;
        // đầy thanh Aura = +1 lượt Finisher, thanh quay về 0 (đủ lượt tối đa thì thanh giữ đầy)
        while (finisherMeter >= FinisherMax && finisherStock < Tune.FinisherStockMax) { finisherStock++; finisherMeter -= FinisherMax; }
        if (finisherStock >= Tune.FinisherStockMax) finisherMeter = FinisherMax;
        finisherMeter = Mathf.Clamp(finisherMeter, 0f, FinisherMax);
        if (was && finisherStock > before) Say(displayName + ": thêm 1 lượt Finisher (" + finisherStock + ")");
        if (!was && FinisherReady)
        {
            Say(displayName + ": FINISHER SẴN SÀNG!");
            Crowd.Excite();
        }
    }

    // ----- u58: chế độ Finisher -----
    [System.NonSerialized] public float finModeT;
    public bool FinMode => finModeT > 0f;
    public float FinModePct => Mathf.Clamp01(finModeT / Tune.FinModeTime);
    public bool StartFinMode()
    {
        if (MatchOver || waiting || FinMode || finishing) return false;
        if (!FinisherReady) { if (isPlayer) Say("Chưa có lượt Finisher"); return false; }
        if (!(IsFree || State == WState.OnTop || State == WState.Grappling || State == WState.GroundGrab)) return false;
        finisherStock--;
        if (finisherMeter >= FinisherMax) finisherMeter = 0f;
        finModeT = Tune.FinModeTime;
        MatchManager.Big("FINISHER!");
        Crowd.Excite();
        Debug.Log("[Finisher] " + displayName + " bật Finisher " + Tune.FinModeTime + " giây (còn " + finisherStock + " lượt)");
        return true;
    }
    // đòn tủ / Special vừa trúng v
    void FinLand(Wrestler v) { v.finisherStunT = 10f; finModeT = 0f; }

    // true = đã ra đòn tủ
    public bool TryFinisher()
    {
        if (!FinMode || finishing || State != WState.Grappling || opponent == null) return false;
        var m = grappleRear ? finisherRearMove : finisherMove;   // u39: giữ sau lưng = đòn tủ sau lưng
        if (m == null || m.baked == null) return false;
        StartCoroutine(FinisherRoutine(m));
        return true;
    }

    IEnumerator FinisherRoutine(MoveDef m)
    {
        finishing = true;
        Say(displayName + ": " + m.name);
        Crowd.Excite();
        yield return RunMove(m);
        finishing = false;
    }

    void KoMash()
    {
        koMash += 1f;
        hitPop = 0.3f;
        if (koMash < KoMashNeed) return;
        koHold = false;
        koMash = 0f;
        HP = Mathf.Max(HP, maxHP * 0.08f);
        stateTimer = 0f;
        Say(displayName + " gượng dậy!");
    }
}
