using UnityEngine;

// Đối thủ máy: tiến lại gần, đấm, đá, vật và đè người.
public class WrestlerAI : MonoBehaviour
{
    public float reaction = 0.5f;

    Wrestler w;
    float think;
    float grappleWait = -1f;
    float holdTarget = 1f, mashTimer, zoneTimer;
    float downPlan = -1f, downWait, crushHandledT = -99f;

    // Đợt 2 - F: nằm sàn. Chỉ quyết định khi đã "sẵn sàng" (Thăng bằng đầy)
    void AiDown(float dt)
    {
        if (!w.DownReady) { downPlan = -1f; downWait = 0f; return; }
        // đối thủ vừa bắt đầu dẫm / nhảy đè: lăn né theo xác suất
        if (Tune.RollEnabled && w.CrushIncoming && Time.time - crushHandledT > 1f)
        {
            crushHandledT = Time.time;
            if (Random.value < Tune.AiRollChance && w.TryRoll(new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f))))
            {
                Debug.Log("[AI] " + w.displayName + " lăn né đòn đè");
                downPlan = -1f;
                return;
            }
            Debug.Log("[AI] " + w.displayName + " không lăn né");
        }
        if (downPlan < 0f)
        {
            downPlan = Random.value < Tune.AiLieWaitChance ? Random.Range(Tune.AiLieWaitMin, Tune.AiLieWaitMax) : 0f;
            downWait = 0f;
            if (downPlan > 0f) Debug.Log("[AI] " + w.displayName + " nằm nhử " + downPlan.ToString("0.0") + " giây");
        }
        downWait += dt;
        if (downWait >= downPlan && w.GetUpNow()) downPlan = -1f;
    }
    Vector2 move;
    float outDiveT;   // u53
    float pickTimer;

    void Awake() { w = GetComponent<Wrestler>(); }

    void Update()
    {
        var mm = MatchManager.Instance;
        if (mm == null || mm.Frozen || w.opponent == null || w.waiting) { w.SetMove(Vector2.zero); return; }
        float dt = Time.deltaTime;
        if (mm.Fighters.Count > 2) PickTarget(mm, dt);
        if (mm.IsTag && AiTag(mm, dt)) return;
        if (mm.Fighters.Count > 2 && AiBreakHold(mm, dt)) return;   // u39: chủ động vào phá thế
        if (AiRoof(mm, dt)) return;                                  // u56: mái Hell in a Cell
        if (AiOutsideReturn(mm, dt)) return;                         // u39: sắp bị đếm ra ngoài thì chạy về đài

        // Đang giữ thế: giữ một lúc rồi ra đòn (càng ít máu càng giữ ngắn)
        if (w.InSetup)
        {
            if (w.HoldTime > holdTarget) w.PressS();
            return;
        }
        holdTarget = Random.Range(0.3f, 0.6f + 1.4f * w.HPPercent) * Tune.AiStallMult;
        if (AiTopStun(dt)) return; // u58: đối thủ choáng trên cột
        if (AiTop(dt)) return;     // u57: leo cột / nhảy từ trên cao
        if (AiProps(dt)) return;   // u36: ghế / bàn
        // Bị giữ / bị vật: giãy
        var oz = w.opponent;
        // khác tầng / đang ở apron: di chuyển về phía đối thủ và dùng nút chuyển vị trí
        if (w.IsFree && (w.onApron || w.onFloor != oz.onFloor))
        {
            // u53: trong đài, đối thủ đứng ở sàn ngoài: thỉnh thoảng chạy lao ra
            if (!w.onApron && !w.onFloor && oz.onFloor)
            {
                outDiveT -= dt;
                if (outDiveT <= 0f)
                {
                    outDiveT = 1f;
                    if (Random.value < Tune.AiOutDiveChance && w.AiOutDive())
                    {
                        outDiveT = Tune.AiOutDiveCool;
                        Debug.Log("[AI] " + w.displayName + " chạy lao ra ngoài đài");
                        return;
                    }
                }
            }
            zoneTimer -= dt;
            Vector3 p = w.transform.position; p.y = 0f;
            Vector3 op = oz.transform.position; op.y = 0f;
            Vector3 n = Mathf.Abs(p.x) >= Mathf.Abs(p.z) ? new Vector3(Mathf.Sign(p.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(p.z));
            Vector3 want;
            if (w.onApron) want = oz.onFloor ? n : -n;
            else if (w.onFloor) want = -n;
            else want = (op - p).normalized;
            w.SetMove(new Vector2(want.x, want.z) * 0.8f);
            if (zoneTimer <= 0f)
            {
                zoneTimer = 0.6f;
                if (w.TryTransition(want)) w.SetMove(Vector2.zero);
            }
            return;
        }
        if (w.State == WState.Down) { AiDown(dt); return; }   // đợt 2 - F
        if (w.State == WState.Held || w.State == WState.Grappled || w.State == WState.GroundHeld || (w.State == WState.Stunned && w.inCorner))
        {
            mashTimer -= dt;
            if (mashTimer <= 0f) { mashTimer = Random.Range(0.18f, 0.4f) / Tune.AiMashSpeed; w.PressS(); }
            return;
        }
        if (w.State == WState.Grappling)
        {
            if (grappleWait < 0f) grappleWait = Random.Range(0.5f, 1.1f);
            grappleWait -= dt;
            if (grappleWait <= 0f)
            {
                grappleWait = -1f;
                float r = Random.value;
                // Chọn ngẫu nhiên một ô trong bộ đòn (hướng + S/P/T)
                int dir = Random.Range(0, 5);
                Vector2 v = dir == 1 ? Vector2.up : dir == 2 ? Vector2.down : dir == 3 ? Vector2.left : dir == 4 ? Vector2.right : Vector2.zero;
                // u36: sát bàn thì có lúc đặt đối thủ nằm lên bàn
                if (Random.value < Tune.AiTableChance && w.AiPlaceOnTable()) { Debug.Log("[AI] " + w.displayName + " đặt đối thủ lên bàn"); return; }
                if ((w.FinMode || w.FinisherReady) && Random.value < Tune.AiFinisherChance) { w.StartFinMode(); w.SetMove(Vector2.zero); if (w.TryFinisher()) return; }   // u58
                w.SetMove(v);
                if (r < 0.15f) w.DoubleTap(v == Vector2.zero ? new Vector2(transform.forward.x, transform.forward.z) : v);
                else if (r < 0.5f) w.PressS();
                else if (r < 0.8f) w.PressP();
                else w.PressT();
                w.SetMove(Vector2.zero);
            }
            return;
        }
        grappleWait = -1f;

        think -= dt;
        if (think > 0f) { w.SetMove(move); return; }
        think = reaction * Random.Range(0.6f, 1.4f);
        move = Vector2.zero;

        if (!w.IsFree) { w.SetMove(move); return; }

        var o = w.opponent;
        Vector3 to = o.transform.position - transform.position;
        to.y = 0f;
        float d = to.magnitude;
        Vector2 toDir = d > 0.001f ? new Vector2(to.x, to.z) / d : Vector2.zero;

        // u57: có lượt Finisher: dùng đòn strike Special · chạy đà vào người nằm
        if (w.FinisherReady && !w.FinMode && w.HPPercent > 0f && Random.value < Tune.AiSpecialChance * 0.5f) w.StartFinMode();   // u58
        if (w.FinMode && Random.value < Tune.AiSpecialChance * 1.6f && w.TrySpecial(3)) return;
        if (o.State == WState.Down && d > 1.8f && d < Tune.RunDownRange - 0.2f && Random.value < 0.15f)
        {
            transform.rotation = Quaternion.LookRotation(to);
            if (w.TryRunDown(null)) { Debug.Log("[AI] " + w.displayName + ": chạy đà vào người nằm"); return; }
        }
        if (o.State == WState.Down)
        {
            float rr = Random.value;
            if (d < 1.6f && o.HPPercent < 0.7f && rr < 0.25f) w.PressG();          // khoá nằm sàn
            else if (d < 1.6f && rr < (o.HPPercent > 0.6f ? 0.15f : 0.5f)) w.PressGrab();
            else if (d > 1.2f) move = toDir;
        }
        else if (o.State == WState.GettingUp || o.State == WState.Pinned || o.State == WState.BeingThrown)
        {
            // chờ
        }
        else if (o.inCorner && d > 2.5f && d < Tune.CornerRunRange && Random.value < 0.35f && w.TryCornerAttack(true))
        {
            Debug.Log("[AI] " + w.displayName + ": đối thủ dựa góc, chạy tới ra đòn góc");   // u34
        }
        else if (o.inCorner && d <= Tune.CornerStandRange && Random.value < 0.5f && w.TryCornerAttack(false))
        {
            Debug.Log("[AI] " + w.displayName + ": đối thủ dựa góc, ra đòn góc đứng gần");   // u34
        }
        else if (d > 1.3f && d < Tune.RunGrabRange && Random.value < (Vector3.Dot(o.transform.forward, to) > 0.3f * d ? 0.3f : 0.08f) && w.AiRunGrab())
        {
            Debug.Log("[AI] " + w.displayName + ": lao tới running grapple " + (w.runGrabMove != null ? w.runGrabMove.name : ""));   // u37
        }
        else if (d > 1.9f && d < 3.2f && Random.value < 0.12f && w.TryBigAttack(w.running))
        {
            // big attack từ xa
        }
        else if (d > 1.15f)
        {
            move = toDir;
        }
        else
        {
            float r = Random.value;
            if (r < 0.38f) w.PressPunch();
            else if (r < 0.58f) w.PressPunch();
            else if (r < 0.82f) w.PressGrab();
            else move = -toDir * 0.6f;
        }
        w.SetMove(move);
    }

    // ---------- u36: AI dùng đồ vật ----------
    Prop aiPropGoal; float aiPropGiveUp, aiTableT, aiChairT = 0f; int aiSwings;

    bool AiProps(float dt)
    {
        if (w.onRoof) return false;   // u56
        var o = w.opponent;
        // 1. đứng trên bàn: nhảy đè / đá / xuống
        if (w.OnTableTop)
        {
            aiTableT += dt;
            think -= dt;
            if (think > 0f) return true;
            think = reaction * Random.Range(0.5f, 1.1f);
            bool targetGood = o != null && o.Alive && (o.State == WState.Down || o.CanBeHit);
            if (targetGood && (aiTableT > 0.5f || o.State == WState.Down)) { Debug.Log("[AI] " + w.displayName + " ra đòn từ trên bàn"); w.PressS(); aiTableT = 0f; }
            else if (aiTableT > 3f) { w.TryTransition(Vector3.zero); aiTableT = 0f; }
            return true;
        }
        aiTableT = 0f;
        // 2. đang cầm ghế: lại gần rồi vung, vung vài lần rồi thả
        if (w.HoldingChair && w.IsFree)
        {
            aiChairT += dt;
            if (o == null || !o.Alive || aiChairT > 12f || aiSwings >= 3) { w.PressInteract(); aiSwings = 0; aiChairT = 0f; return true; }
            Vector3 to = (o.State == WState.Down ? o.LyingPelvis() : o.transform.position) - transform.position; to.y = 0f;
            if (to.magnitude < w.HeldWeaponRange - 0.2f && (o.CanBeHit || o.State == WState.Down) && o.onFloor == w.onFloor)
            {
                w.SetMove(Vector2.zero);
                w.PressS();
                aiSwings++;
                Debug.Log("[AI] " + w.displayName + " vung " + (w.heldProp != null ? w.heldProp.DisplayName : "đồ"));
            }
            else if (o.onFloor != w.onFloor) { w.PressInteract(); }   // khác tầng: thả ghế rồi đi tìm đối thủ
            else w.SetMove(new Vector2(to.x, to.z).normalized);
            return true;
        }
        if (w.HoldingCarry && w.IsFree) { w.PressInteract(); return true; }   // u42: khiêng bàn / thùng rác: đặt xuống
        if (!w.IsFree) { aiPropGoal = null; return false; }
        aiChairT = 0f; aiSwings = 0;
        // 3. đối thủ nằm trên bàn: lên apron rồi nhảy xuống (apron ngay cạnh lối đi ngoài đài)
        if (o != null && o.onTable != null && o.State == WState.Down)
        {
            Vector3 tv = o.transform.position - transform.position; tv.y = 0f;
            if (w.onApron)
            {
                if (w.PressSDive()) { Debug.Log("[AI] " + w.displayName + " nhảy từ apron xuống người nằm trên bàn"); return true; }
                w.SetMove(new Vector2(tv.x, tv.z).normalized);   // đi dọc apron lại gần
                return true;
            }
            if (w.onFloor)
            {
                if (tv.magnitude > 1.6f) { w.SetMove(new Vector2(tv.x, tv.z).normalized); return true; }
                w.SetMove(Vector2.zero);
                if (w.TryTransition(Vector3.zero)) Debug.Log("[AI] " + w.displayName + " leo lên cao để nhảy xuống người nằm trên bàn");
                return true;
            }
        }
        // 4. đối thủ nằm sàn ngay cạnh một cái bàn: trèo lên bàn để nhảy đè
        if (o != null && w.onFloor && o.onFloor && o.State == WState.Down && o.onTable == null && Random.value < 0.01f)
        {
            var tb = PropManager.NearestTable(transform.position, Tune.TableClimbRange);
            if (tb != null && (tb.transform.position - o.LyingPelvis()).magnitude < 3f && w.TryTransition(Vector3.zero))
            {
                Debug.Log("[AI] " + w.displayName + " trèo lên bàn");
                return true;
            }
        }
        // 5. đi nhặt ghế (DQ bật thì không)
        if (aiPropGoal != null)
        {
            aiPropGiveUp -= dt;
            if (aiPropGoal.holder != null || aiPropGoal.broken || aiPropGiveUp <= 0f || aiPropGoal.zone != Zone(w)) { aiPropGoal = null; return false; }
            Vector3 to = aiPropGoal.transform.position - transform.position; to.y = 0f;
            if (to.magnitude < Tune.ChairPickRange - 0.15f) { w.SetMove(Vector2.zero); w.PressInteract(); aiPropGoal = null; return true; }
            w.SetMove(new Vector2(to.x, to.z).normalized);
            return true;
        }
        if (!MatchRules.DQ && o != null && Random.value < Tune.AiChairChance * dt)
        {
            var c = PropManager.NearestWeapon(transform.position, Zone(w), 5f);   // u42: mọi vũ khí
            if (c != null)
            {
                aiPropGoal = c; aiPropGiveUp = 4f;
                Debug.Log("[AI] " + w.displayName + " đi nhặt " + c.DisplayName);
                return true;
            }
        }
        return false;
    }

    static int Zone(Wrestler x) { return x.onRoof ? 3 : x.onFloor ? 2 : x.onApron ? 1 : 0; }

    // Tag team: máu thấp mà đồng đội khoẻ hơn thì chạy về góc đài phe mình rồi đổi người
    float tagGiveUp, tagCool;
    bool AiTag(MatchManager mm, float dt)
    {
        tagCool -= dt;
        if (!w.IsFree || w.onApron || w.onFloor || tagCool > 0f) { tagGiveUp = 0f; return false; }
        var partner = mm.PartnerOf(w);
        if (partner == null || !partner.waiting) return false;
        bool want = w.HPPercent < 0.3f && partner.HPPercent > w.HPPercent + 0.25f;
        if (!want) { tagGiveUp = 0f; return false; }
        if (tagGiveUp <= 0f) { tagGiveUp = 9f; Debug.Log("[Tag] " + w.displayName + " (AI) muốn đổi người, chạy về góc đài"); }
        tagGiveUp -= dt;
        if (tagGiveUp <= 0f) { tagCool = 12f; return false; }   // quá 9 giây không tới được góc: bỏ ý định
        if (mm.TryTag(w)) { tagCool = 20f; tagGiveUp = 0f; return true; }
        Vector3 c = mm.TagCornerInside(w);
        Vector3 to = c - w.transform.position; to.y = 0f;
        w.SetMove(new Vector2(to.x, to.z).normalized);
        return true;
    }

    // Trận nhiều người: chọn mục tiêu theo khoảng cách + máu thấp + người vừa đánh mình (chỉ đổi khi đang rảnh)
    // ----- u39: AI phá thế (trận >= 3 người) -----
    // Mỗi lần có người đè / khoá: chỉ AI GẦN NHẤT (không phải đồng đội người đang giữ) được xét 1 lần,
    // vào phá với xác suất Tune.AiBreakChance (luật có tính fall: Tune.AiBreakChanceScoring), trễ ngẫu nhiên rồi lao tới đánh (A) hoặc xô (S).
    static readonly System.Collections.Generic.HashSet<Wrestler> breakDecided = new System.Collections.Generic.HashSet<Wrestler>();
    Wrestler breakGoal;
    float breakDelay, breakT;

    bool AiBreakHold(MatchManager mm, float dt)
    {
        breakDecided.RemoveWhere(h => h == null || !h.IsHoldingSomeone);
        if (breakGoal != null)
        {
            breakT += dt;
            if (!w.IsFree || !breakGoal.IsHoldingSomeone || breakT > Tune.AiBreakGiveUp)
            {
                if (breakT > Tune.AiBreakGiveUp) Debug.Log("[AI] " + w.displayName + " bỏ ý định phá thế (quá lâu)");
                breakGoal = null;
                return false;
            }
            if (breakDelay > 0f) { breakDelay -= dt; return false; }
            Vector3 to = breakGoal.transform.position - transform.position; to.y = 0f;
            float d = to.magnitude;
            if (d > 1.15f) { w.SetMove(new Vector2(to.x, to.z) / Mathf.Max(d, 0.001f)); return true; }
            w.SetMove(Vector2.zero);
            if (d > 0.001f) transform.rotation = Quaternion.LookRotation(to / d);
            var g = breakGoal;
            breakGoal = null;
            if (Random.value < 0.5f && w.TryBreakByGrab()) { Debug.Log("[AI] " + w.displayName + " xô (S) phá thế của " + g.displayName); return true; }
            w.SetTarget(g, "AI: vào phá thế");
            w.PressS();
            Debug.Log("[AI] " + w.displayName + " đánh (A) phá thế của " + g.displayName);
            return true;
        }
        if (!w.IsFree) return false;
        foreach (var h in mm.Fighters)
        {
            if (h == null || h == w || !h.IsHoldingSomeone || breakDecided.Contains(h)) continue;
            // AI rảnh, gần nhất, không phải người trong cuộc / đồng đội người đang giữ
            WrestlerAI nearest = null; float nd = 1e9f;
            foreach (var c in mm.Fighters)
            {
                if (c == null || c == h || c == h.opponent || !c.Alive || !c.IsFree || c.IsAlly(h)) continue;
                var ai = c.GetComponent<WrestlerAI>();
                if (ai == null || !ai.enabled) continue;
                float dd = (c.transform.position - h.transform.position).magnitude;
                if (dd < nd) { nd = dd; nearest = ai; }
            }
            if (nearest != this) continue;
            breakDecided.Add(h);
            bool scoring = !MatchRules.IsNoScore;
            float chance = scoring ? Tune.AiBreakChanceScoring : Tune.AiBreakChance;
            if (Random.value > chance) { Debug.Log("[AI] " + w.displayName + " để yên thế của " + h.displayName); continue; }
            breakGoal = h;
            breakDelay = Random.Range(Tune.AiBreakDelayMin, Tune.AiBreakDelayMax);
            breakT = 0f;
            Debug.Log("[AI] " + w.displayName + " sẽ vào phá thế của " + h.displayName + " (" + h.State + " " + h.opponent.displayName + ") sau " + breakDelay.ToString("0.0") + " s");
            return false;
        }
        return false;
    }

    // ----- u58: đối thủ đang ngồi choáng trên cột: 60% ra đòn trên cột (S), còn lại đánh tiếp -----
    int stunSeen; bool stunGrab;
    bool AiTopStun(float dt)
    {
        var o = w.opponent;
        if (!w.IsFree || !o.TopStunned || w.onFloor || w.onApron || w.HoldingProp) return false;
        if (stunSeen != o.topStunId) { stunSeen = o.topStunId; stunGrab = Random.value < Tune.AiTopStunGrab; }
        Vector3 to = o.transform.position - transform.position; to.y = 0f;
        if (to.magnitude > 1.3f) { w.SetMove(new Vector2(to.x, to.z).normalized); return true; }
        w.SetMove(Vector2.zero);
        if (stunGrab && w.TryTopStunMove()) return true;
        if (!stunGrab && Random.value < 3f * dt) { transform.rotation = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : transform.forward); w.PressPunch(); }
        return true;
    }

    // ----- u57: đối thủ nằm gần góc -> leo cột nhảy đè; đang trên cột -> chọn lúc nhảy -----
    float topT, topWait = 0.6f, climbT; Vector3 climbC; bool climbing;
    bool AiTop(float dt)
    {
        var o = w.opponent;
        if (w.State == WState.OnTop && !w.OnTableTop)
        {
            climbing = false;
            topT += dt;
            w.SetMove(Vector2.zero);
            if (w.DiveTurning || topT < topWait) return true;
            Vector3 d = o.transform.position - transform.position; d.y = 0f;
            bool ok = d.magnitude > 1.1f && d.magnitude < 4.6f && (o.State == WState.Down || o.State == WState.Stunned || o.CanBeHit && topT > topWait + 0.8f);
            if (ok) { topT = 0f; topWait = Random.Range(0.4f, 0.9f); if (w.FinisherReady && !w.FinMode && Random.value < Tune.AiSpecialChance) w.StartFinMode(); if (!w.TrySpecial(3)) { if (o.State != WState.Down && Random.value < 0.5f) w.PressG(); else w.PressS(); } return true; }
            if (topT > 4f) { topT = 0f; w.TryTransition(Vector3.zero); }
            return true;
        }
        topT = 0f;
        if (!w.IsFree || w.onApron || w.onFloor || w.HoldingProp || o.onFloor || o.onApron) { climbing = false; return false; }
        if (!climbing)
        {
            if (o.State != WState.Down || Random.value > Tune.AiClimbChance * dt) return false;
            Vector3 p = transform.position, op = o.transform.position;
            climbC = new Vector3(Mathf.Sign(p.x) * 4.2f, 0f, Mathf.Sign(p.z) * 4.2f);
            float dp = new Vector2(climbC.x - p.x, climbC.z - p.z).magnitude, dO = new Vector2(climbC.x - op.x, climbC.z - op.z).magnitude;
            if (dp > 3f || dO < 1.6f || dO > 4.4f) return false;
            climbing = true; climbT = 3f;
            Debug.Log("[AI] " + w.displayName + " leo cột để nhảy");
        }
        climbT -= dt;
        if (climbT <= 0f || o.State != WState.Down) { climbing = false; return false; }
        Vector3 to = climbC - transform.position; to.y = 0f;
        if (to.magnitude < 1.05f) { w.SetMove(Vector2.zero); w.TryTransition(Vector3.zero); climbing = false; return true; }
        w.SetMove(new Vector2(to.x, to.z).normalized);
        return true;
    }

    // ----- u56: đối thủ ở trên mái mà mình ở dưới (ngoài lồng) -> leo lên; mình trên mái mà đối thủ ở dưới / sắp bị đếm -> leo xuống -----
    bool AiRoof(MatchManager mm, float dt)
    {
        if (Cage.Type != Cage.Hiac || !w.IsFree || !w.onFloor || !w.outCell || w.opponent == null) return false;
        bool warn = MatchRules.OutCounting && mm.OutCountOf(w) >= MatchRules.OutWarn;
        bool go = w.onRoof ? !w.opponent.onRoof || warn : w.opponent.onRoof && !warn;
        if (!go) return false;
        // u57: đang ở nóc, đối thủ ở ngay bên dưới: thường thì nhảy xuống luôn, xa quá thì leo xuống
        if (w.onRoof && !warn && Random.value < 1.5f * dt && (w.TrySpecial(3) || w.TryRoofDive(null))) return true;
        Vector3 p = w.transform.position; p.y = 0f;
        Vector3 n = Mathf.Abs(p.x) >= Mathf.Abs(p.z) ? new Vector3(Mathf.Sign(p.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(p.z));
        if (w.onRoof && !warn && w.opponent.outCell)   // u57: đi về phía mép có đối thủ bên dưới
        {
            Vector3 q = w.opponent.transform.position;
            n = Mathf.Abs(q.x) >= Mathf.Abs(q.z) ? new Vector3(Mathf.Sign(q.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(q.z));
        }
        Vector3 d = w.onRoof ? n : -n;
        w.SetMove(new Vector2(d.x, d.z));
        float r = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z));
        zoneTimer -= dt;
        bool near = w.onRoof ? r > Wrestler.RoofLim - 0.6f : r < Cage.HiacE + Tune.RoofClimbRange;
        if (near && zoneTimer <= 0f)
        {
            zoneTimer = 1f;
            if (w.HoldingProp) { w.PressInteract(); return true; }
            if (w.TryTransition(d)) { w.SetMove(Vector2.zero); Debug.Log("[AI] " + w.displayName + (w.onRoof ? " leo xuống khỏi mái" : " leo lên mái")); }
        }
        return true;
    }

    // ----- u39: luật 10 / 20 count: đếm tới 7 / 15 thì ưu tiên chạy về đài -----
    float outLogT = -99f;
    bool AiOutsideReturn(MatchManager mm, float dt)
    {
        if (!w.IsFree || !w.onFloor || !MatchRules.OutCounting) return false;
        if (mm.OutCountOf(w) < MatchRules.OutWarn) return false;
        Vector3 p = w.transform.position; p.y = 0f;
        Vector3 n = Mathf.Abs(p.x) >= Mathf.Abs(p.z) ? new Vector3(Mathf.Sign(p.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(p.z));
        w.SetMove(new Vector2(-n.x, -n.z));
        if (w.outCell)   // u55: ở ngoài Hell in a Cell: vòng về cửa đã phá
        {
            Vector3 cp = ArenaLayout.CellPath(p, true);
            w.SetMove(new Vector2(cp.x, cp.z));
            return true;
        }
        if (Time.time - outLogT > 3f) { outLogT = Time.time; Debug.Log("[AI] " + w.displayName + " đếm " + mm.OutCountOf(w) + " - chạy về đài"); }
        zoneTimer -= dt;
        if (zoneTimer <= 0f)
        {
            zoneTimer = 0.5f;
            if (w.TryTransition(-n)) w.SetMove(Vector2.zero);
        }
        return true;
    }

    void PickTarget(MatchManager mm, float dt)
    {
        pickTimer -= dt;
        if (pickTimer > 0f || w.TargetLocked) return;
        pickTimer = Random.Range(0.6f, 1.2f);
        Wrestler best = null; float bs = -1e9f; string why = "";
        foreach (var c in mm.Fighters)
        {
            if (c == w || !c.Alive || w.IsAlly(c)) continue;
            Vector3 d = c.transform.position - w.transform.position; d.y = 0f;
            float s = -d.magnitude + (1f - c.HPPercent) * 3f;
            string r = "gần/máu thấp";
            if (c == w.lastAttacker && Time.time - w.lastAttackedT < 8f) { s += 4f; r = "vừa đánh mình"; }
            if (c.TargetLocked && c.opponent != w) s -= 6f;   // đang bận với người khác
            if (c.onFloor != w.onFloor) s -= 2f;
            if (c == w.opponent) s += 1.5f;                    // giữ mục tiêu cũ, đỡ đổi liên tục
            if (s > bs) { bs = s; best = c; why = r; }
        }
        if (best != null && best != w.opponent) w.SetTarget(best, "AI: " + why);
    }
}
