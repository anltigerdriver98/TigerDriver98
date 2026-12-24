using System.Collections;
using UnityEngine;

// ĐỢT 2 - F: nằm sàn.
// Nằm thì Thăng bằng hồi dần. Hết thời gian nằm tối thiểu (stateTimer) VÀ Thăng bằng đầy = "SẴN SÀNG":
//   mũi tên = lăn sang bên (né đòn đè), A hoặc Z = đứng dậy, không bấm = nằm tiếp để nhử (tự đứng sau 5 giây).
// Chưa đầy Thăng bằng thì không lăn được. Nằm nhử vẫn bị đè / dẫm bình thường.
public partial class Wrestler
{
    [System.NonSerialized] public bool downReady;      // đang "sẵn sàng" (xem trên)
    [System.NonSerialized] public float crushIncomingT = -99f;   // lúc có người bắt đầu dẫm / nhảy đè mình (AI dùng để lăn né)
    float readyT, nextRollT, rollUntil;
    bool rolling;

    public bool DownReady => State == WState.Down && downReady && !rolling;
    public bool CrushIncoming => Time.time - crushIncomingT < 0.6f;

    void TickDown(float dt)
    {
        if (rolling && Time.time > rollUntil + 0.15f) rolling = false;   // lăn bị cắt ngang (bị đè, bị vật...)
        if (scripted || rolling) return;
        // nằm: hồi Thăng bằng
        float mb = MaxBalance;
        // u34: hồi chậm lại theo máu còn lại (thấp nhất x Tune.DownRegenMinHp)
        balance = Mathf.Min(mb, balance + mb * (Tune.DownBalanceRegen + stamina * Tune.DownBalancePerStamina) * Mathf.Max(Tune.DownRegenMinHp, HPPercent) * dt);
        bool canStand = stateTimer <= 0f && !MatchOver && !koHold && !(onApron && !edgeSafe);
        bool full = balance >= mb - 0.5f;
        // u46: Thăng bằng từ 30% tới chưa đầy: mũi tên = bò (FxCrawl)
        if (isPlayer && canStand && (!full || !Tune.RollEnabled) && balance >= mb * Tune.CrawlMinBalance && moveInput.sqrMagnitude > 0.3f && TryCrawl(new Vector3(moveInput.x, 0f, moveInput.y))) return;
        downReady = canStand && full;
        if (!downReady) { readyT = 0f; return; }
        readyT += dt;
        // người chơi: mũi tên = lăn (A / Z = đứng dậy: xem ButtonMove)
        if (isPlayer && moveInput.sqrMagnitude > 0.3f) TryRoll(new Vector3(moveInput.x, 0f, moveInput.y));
        // không bấm gì: tự đứng dậy sau 5 giây
        if (readyT >= Tune.ReadyAutoGetUp) GetUpNow();
    }

    // A / Z khi nằm (hoặc AI quyết định): đứng dậy nếu đã sẵn sàng
    public bool GetUpNow()
    {
        if (!DownReady) return false;
        downReady = false;
        readyT = 0f;
        StartCoroutine(GetUp());
        return true;
    }

    // Lăn sang bên theo hướng mũi tên (vuông góc với thân người đang nằm)
    public bool TryRoll(Vector3 worldDir)
    {
        if (!DownReady || Time.time < nextRollT) return false;
        if (!Tune.RollEnabled && onTable == null) return false;   // u58: tạm tắt lăn (GameTuning.RollEnabled)
        Vector3 head = LyingHeadDir(); head.y = 0f;
        if (head.sqrMagnitude < 0.001f) head = transform.forward;
        Vector3 side = Vector3.Cross(Vector3.up, head.normalized).normalized;
        worldDir.y = 0f;
        float sgn = Vector3.Dot(worldDir, side);
        if (Mathf.Abs(sgn) < 0.05f) sgn = Random.value < 0.5f ? -1f : 1f;
        if (onTable != null) { StartCoroutine(RollOffTableRoutine(side * Mathf.Sign(sgn))); return true; }   // u36: nằm trên bàn: lăn xuống sàn
        StartCoroutine(RollRoutine(side * Mathf.Sign(sgn)));
        return true;
    }

    IEnumerator RollRoutine(Vector3 dir)
    {
        // u34: có hoạt ảnh lăn làm trong Blender (FxRollSupine / FxRollProne) thì dùng hoạt ảnh
        var fxRoll = baked != null ? BakedMove.Load(prone ? "FxRollProne" : "FxRollSupine") : null;
        if (fxRoll != null) { yield return RollFxRoutine(fxRoll, dir); yield break; }
        rolling = true;
        rollUntil = Time.time + Tune.RollTime;
        readyT = 0f;
        Vector3 a = transform.position;
        Vector3 b = a + dir * Tune.RollDist;
        bool flipped = false;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Tune.RollTime)
        {
            if (State != WState.Down) break;   // bị đè / bị vật giữa chừng
            transform.position = Vector3.Lerp(a, b, t);
            if (!flipped && t >= 0.5f) { prone = !prone; flipped = true; }   // lăn nửa vòng: ngửa <-> úp
            ClampToRing();
            yield return null;
        }
        if (State == WState.Down) { transform.position = b; ClampToRing(); }
        rolling = false;
        nextRollT = Time.time + Tune.RollCooldown;
    }
}
