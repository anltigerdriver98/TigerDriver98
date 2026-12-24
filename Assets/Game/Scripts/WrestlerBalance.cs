using UnityEngine;

// THĂNG BẰNG (defense): đòn đánh (đấm / đá) làm tụt thanh này, về 0 thì mới ngã.
// Không bị đánh một lúc thì tự hồi. Ngã xong đứng dậy với nửa thanh.
// Đánh từ phía sau: sát thương x1.25, tụt thanh x2, và đối thủ không có vùng counter.
public partial class Wrestler
{
    const float BalanceLossPerDmg = 2f;      // mỗi 1 sát thương đòn đánh = 2 Thăng bằng
    const float BackDamageMult = 1.25f, BackBalanceMult = 2f;
    const float BalanceRegenDelay = 2f;      // giây không bị đánh thì bắt đầu hồi

    [System.NonSerialized] public float balance = 175f;
    [System.NonSerialized] public float lastBalanceHitT = -99f;

    public float MaxBalance => Tune.BalanceBase + strength;   // 150 + Sức mạnh (Tune.cs)
    public float BalancePct => MaxBalance > 0f ? Mathf.Clamp01(balance / MaxBalance) : 0f;

    void ResetBalance() { balance = MaxBalance; lastBalanceHitT = -99f; }
    bool HeldState => State == WState.Grappled || State == WState.Held || State == WState.Pinned || State == WState.GroundHeld;

    void TickBalance(float dt)
    {
        if (balance > MaxBalance) balance = MaxBalance;
        if (State == WState.Down || State == WState.GettingUp || MatchOver) return;
        if (Time.time - lastBalanceHitT < BalanceRegenDelay) return;
        balance = Mathf.Min(MaxBalance, balance + (8f + stamina * 0.1f) * dt);
    }

    // Trúng đòn đánh. Trả về true nếu ngã (hết Thăng bằng, hoặc đang đứng trên góc đài).
    public bool TakeStrike(float dmg, Vector3 dir, bool fromBehind, bool counter)
    {
        float loss = dmg * BalanceLossPerDmg * (fromBehind ? BackBalanceMult : 1f) * (counter ? 1.5f : 1f);
        if (onApron && HeldState) loss = 0f;   // bị giữ (vật / đè / khoá) trên apron: Thăng bằng không tụt
        bool rope = RopeCrossing;                                   // u58: đang chui dây: chỉ choáng, không ngã
        if (OnPost) loss = Tune.TopStunBalance;                      // u58: đứng trên cột
        if (onTable != null && State == WState.OnTop) loss *= Tune.TableBalanceMult;   // u36: đứng trên bàn dễ mất thăng bằng (x1.5)
        balance = Mathf.Max(0f, balance - loss);
        lastBalanceHitT = Time.time;
        bool down = balance <= 0.01f && !rope;
        TakeHit(dmg, dir, down);
        return down;
    }
}
