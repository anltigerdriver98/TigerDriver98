using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// u57 (24/12/2026): NỐI KHOÁ (batch 55, Blender\\KhoaNoi, export_new31.py -> Moves/Chain_*.txt, Lctr_*.txt; bảng nối Moves/LockMap.txt do lockmap31.py tính).
//   Vòng siết chung cho khoá nằm sàn (SubmissionRoutine) và khoá đứng (StandLockRoutine) nằm ở LockCore.
//   Cuối mỗi vòng siết tung 1 lần: Tune.LockChainChance người khoá chuyển đòn (vai giữ nguyên), Tune.LockCounterChance người bị khoá counter (ĐỔI VAI).
//   Không giới hạn số lần. Lúc phát clip nối: không mất máu, không tính bấm thoát, không xét chạm dây / Tap-out; người thứ 3 vẫn phá được.
//   Thử: Tune.LockTest hoặc bấm F8 trong Editor (chế độ thử đi lần lượt từng cặp).
public partial class Wrestler
{
    class LockLink { public string clip, file, lockFile; public int frame; public float yaw, dx, dz; public bool swap; }
    static List<LockLink> lockLinks;
    static List<LockLink> LockLinks()
    {
        if (lockLinks != null) return lockLinks;
        lockLinks = new List<LockLink>();
        var ta = Resources.Load<TextAsset>("Moves/LockMap");
        if (ta == null) { Debug.LogWarning("[Nối khoá] Thiếu Resources/Moves/LockMap.txt - không chuyển đòn / counter khoá"); return lockLinks; }
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var raw in ta.text.Split('\n'))
        {
            var c = raw.Trim().Split(' ');
            if (c.Length != 8 || raw.StartsWith("#")) continue;
            lockLinks.Add(new LockLink { clip = c[0], file = c[1], frame = int.Parse(c[2], ci), yaw = float.Parse(c[3], ci), dx = float.Parse(c[4], ci), dz = float.Parse(c[5], ci), swap = c[6] == "1", lockFile = c[7] });
        }
        return lockLinks;
    }

    static MoveDef LockByFile(string f)
    {
        if (f == MoveDef.LkFigureFourRev.baked) { MoveDef.LkFigureFourRev.damage = MoveDef.FigureFour.damage; return MoveDef.LkFigureFourRev; }
        foreach (var arr in new[] { MoveDef.AllGround, MoveDef.All, MoveDef.AllRear })
            foreach (var m in arr) if (m.submission && m.baked == f) return m;
        return null;
    }
    static MoveDef LockPinByFile(string f) { foreach (var m in MoveDef.LockPins) if (m.baked == f) return m; return null; }
    static MoveDef MoveByFile(string f) { foreach (var m in MoveDef.CounterPool) if (m.baked == f && !m.submission) return m; return null; }

    static int lockTestIx;
    // Chọn đều giữa các CLIP hợp lệ, rồi chọn đều giữa các đòn của họ đích
    static LockLink PickLockLink(MoveDef m, bool swap)
    {
        var clips = new List<string>(); var rows = new List<LockLink>();
        foreach (var l in LockLinks())
        {
            if (l.lockFile != m.baked || l.swap != swap || BakedMove.Load(l.clip) == null || BakedMove.Load(l.file) == null) continue;
            if (LockByFile(l.file) == null && LockPinByFile(l.file) == null && MoveByFile(l.file) == null) continue;
            rows.Add(l);
            if (!clips.Contains(l.clip)) clips.Add(l.clip);
        }
        if (clips.Count == 0) return null;
        string pick = clips[Tune.LockTest != 0 ? lockTestIx++ % clips.Count : Random.Range(0, clips.Count)];
        rows.RemoveAll(l => l.clip != pick);
        return rows[Random.Range(0, rows.Count)];
    }

    LockLink RollLockLink(MoveDef m)
    {
        if (MatchOver) return null;
        if (Tune.LockTest != 0)
        {
            bool ctr = Tune.LockTest == 2 || (Tune.LockTest == 3 && Random.value < 0.5f);
            return PickLockLink(m, ctr) ?? (Tune.LockTest == 3 ? PickLockLink(m, !ctr) : null);
        }
        float r = Random.value;
        if (r < Tune.LockChainChance) return PickLockLink(m, false);
        if (r < Tune.LockChainChance + Tune.LockCounterChance) return PickLockLink(m, true);
        return null;
    }

    float lockLinkT = -99f;
    bool LockLinking => Time.time - lockLinkT < 0.1f;      // đang phát clip nối (người bị khoá không giãy được)

    // Cả hai đã ở đầu vòng siết của m (hoạt ảnh đang phát, mốc = transform của người khoá)
    IEnumerator LockCore(MoveDef m, Wrestler v)
    {
        submitting = true;
        holdTime = 0f;
        if (v.isPlayer) Say("BẤM LIÊN TỤC ĐỂ THOÁT KHOÁ!");
        else if (isPlayer) Say("Đang khoá! (S = buông)");
        Crowd.Excite();
        var bm = BakedMove.Load(m.baked);
        float t = 0f, tap = 0f, period = Mathf.Max(1f, m.bakedEnd - m.bakedHold);
        int lap = 0;
        bool tapped = false, ropes = false;
        while (true)
        {
            if (v.State != WState.Held || State != WState.Attacking) { StandLockAbort(v); yield break; }
            float dt = Time.deltaTime;
            t += dt;
            int l = (int)(t * bm.fps / period);
            if (l > lap)
            {
                lap = l;
                var link = subRelease || t > 9f || v.escapeMeter >= 100f ? null : RollLockLink(m);
                if (link != null)
                {
                    SetBakedFrame(v, m.bakedHold);     // khung đầu clip nối = khung đầu vòng siết
                    if (link.swap)
                    {
                        submitting = false;
                        v.StartCoroutine(v.LockCounterRoutine(this, link, m));
                        yield break;
                    }
                    var next = LockByFile(link.file);
                    Debug.Log("[Nối khoá] " + displayName + " chuyển đòn: " + m.name + " -> " + link.clip + " -> " + next.name + " (khoá " + v.displayName + ")");
                    yield return LockClip(this, v, link, true);
                    if (!lockClipOk) { StandLockAbort(v); yield break; }
                    LockEnter(this, this, v, link, next);
                    m = next; bm = BakedMove.Load(m.baked);
                    period = Mathf.Max(1f, m.bakedEnd - m.bakedHold);
                    t = 0f; lap = 0;
                    Say(m.name.ToUpper() + "!");
                    yield return null;
                    continue;
                }
            }
            SetBakedFrame(v, m.bakedHold + (t * bm.fps) % period);
            v.Damage(m.damage * DamageMult * dt);
            v.escapeMeter = Mathf.Max(0f, v.escapeMeter - dt * 12f);
            tap += dt * (6f + 40f * (1f - v.HPPercent)) * Mathf.Lerp(1.2f, 0.75f, v.stamina / 100f);
            if (v.escapeMeter >= 100f) break;
            if (tap >= 100f && v.HPPercent < 0.5f && MatchRules.TapOut) { tapped = true; break; }
            if (subRelease || t > 9f || MatchOver || (m.standLock && v.HP <= 0f)) break;
            if (v.TouchingRopes()) { ropes = true; break; }   // u41: rope break
            yield return null;
        }
        submitting = false;
        if (tapped)
        {
            Say(v.displayName + " ĐẬP TAY XIN THUA!");
            MatchManager.Instance.SubmissionWin(this, v);
            if (MatchOver) yield break;
            if (m.standLock) StandLockEnd(m, v, false); else FinishBaked(m, v);   // u58: trận còn tiếp: buông khoá, đánh tiếp tại chỗ
            if (v.State == WState.Down) v.stateTimer = Tune.FallLieTime;
            yield break;
        }
        bool escaped = v.escapeMeter >= 100f;
        if (ropes)
        {
            Debug.Log("[Rope break] " + v.displayName + " chạm dây lúc bị " + displayName + " khoá " + m.name + " - buông khoá");
            MatchManager.Big("ROPE BREAK!");
            Crowd.Excite();
        }
        else if (escaped) Say(v.displayName + " thoát khoá!");
        Debug.Log("[Khoá] " + displayName + " " + m.name + " -> " + v.displayName + ": " + (escaped ? "thoát" : ropes ? "chạm dây" : v.HP <= 0f ? "hết máu" : "buông") + " sau " + t.ToString("0.0") + " s");
        if (m.standLock) StandLockEnd(m, v, escaped);
        else FinishBaked(m, v);
    }

    bool lockClipOk;
    // Phát 1 clip nối. a = người đang khoá (mốc = transform của a), v = người bị khoá. Chạy trên người gọi (this); kết quả ở lockClipOk.
    IEnumerator LockClip(Wrestler a, Wrestler v, LockLink l, bool keepMeter)
    {
        lockClipOk = false;
        var bm = BakedMove.Load(l.clip);
        float esc = v.escapeMeter, last = bm.frames - 1;
        // u58: dời gốc cho hông người khoá ở đầu clip trùng chỗ đang đứng (thế siết mới có thể lệch vài cm so với clip nối)
        Vector3 p0 = bm.SamplePelvis(0, 0f) * a.baked.Scale;
        Vector3 off = Flat(a.baked.BakedPelvisWorld()) - Flat(a.transform.position + a.transform.rotation * new Vector3(p0.x, 0f, p0.z));
        if (off.magnitude < 0.5f) a.transform.position += off;
        a.PlaceBakedVictim(v);
        a.baked.Play(bm, 0, a.transform, 0.06f);
        v.baked.Play(bm, 1, a.transform, 0.06f);
        a.SetBakedFrame(v, 0f);
        Sfx.Whoosh();
        for (float f = 0f; f < last; f += Time.deltaTime * bm.fps)
        {
            if (a.State != WState.Attacking || v.State != WState.Held) yield break;
            a.lockLinkT = v.lockLinkT = Time.time;
            v.escapeMeter = keepMeter ? esc : 0f;
            a.SetBakedFrame(v, f);
            yield return null;
        }
        a.SetBakedFrame(v, last);
        lockClipOk = true;
    }

    // Vào đòn tiếp theo đúng khung trong LockMap. a = người đang làm mốc của clip; p / d = người ra đòn / người chịu đòn mới
    static void LockEnter(Wrestler a, Wrestler p, Wrestler d, LockLink l, MoveDef next)
    {
        Quaternion R = a.transform.rotation;
        Vector3 np = a.transform.position + R * new Vector3(l.dx, 0f, l.dz) * p.baked.Scale;
        p.transform.SetPositionAndRotation(np, R * Quaternion.Euler(0f, l.yaw, 0f));
        var nb = BakedMove.Load(next.baked);
        p.baked.Play(nb, 0, p.transform, 0.06f);
        d.baked.Play(nb, 1, p.transform, 0.06f);
        p.PlaceBakedVictim(d);
        p.SetBakedFrame(d, l.frame);
    }

    // Chạy trên người BỊ KHOÁ (this) vừa counter; a = người đang khoá
    IEnumerator LockCounterRoutine(Wrestler a, LockLink l, MoveDef old)
    {
        opponent = a; a.opponent = this;
        MoveDef lk = LockByFile(l.file), pin = lk == null ? LockPinByFile(l.file) : null, mv = lk == null && pin == null ? MoveByFile(l.file) : null;
        var next = lk ?? pin ?? mv;
        Say(displayName + " PHẢN KHOÁ!");
        Crowd.Excite();
        AddFinisher(FinGainCounter);
        Debug.Log("[Nối khoá] " + displayName + " counter " + old.name + " của " + a.displayName + " -> " + l.clip + " -> " + next.name + " (người ra đòn mới: " + displayName + ")");
        yield return LockClip(a, this, l, false);
        if (!lockClipOk)      // bị người khác phá giữa chừng
        {
            if (a.baked.Current != null && a.baked.Current == BakedMove.Load(l.clip)) a.baked.Stop(0.2f);
            if (baked.Current == BakedMove.Load(l.clip)) baked.Stop(0.2f);
            if (a.State == WState.Attacking) { a.attackKind = 0; a.State = WState.Idle; }
            if (State == WState.Held) { scripted = false; State = WState.Idle; }
            yield break;
        }
        // đổi vai
        a.attackKind = 0; a.submitting = false; a.running = false;
        a.knockVel = Vector3.zero; knockVel = Vector3.zero;
        a.escapeMeter = 0f; escapeMeter = 0f;
        a.throwTilt = 0f; throwTilt = 0f; leanTilt = 0f;
        a.StopAllCoroutines();
        scripted = false;
        animSerial++;
        if (mv != null)       // vào họ đòn: chạy tiếp như counter đòn vật
        {
            LockEnter(a, this, a, l, mv);
            a.scripted = false;
            a.State = WState.Grappled;
            State = WState.Grappling;
            grappleRear = false;
            Say(displayName + " phản đòn: " + mv.name);
            keepFacing = true;
            yield return RunBakedMove(mv, BakedMove.Load(mv.baked), false, true, 1f, l.frame);
            yield break;
        }
        a.State = WState.Held; a.scripted = true;
        State = WState.Attacking; attackKind = 4;
        subRelease = false;
        LockEnter(a, this, a, l, next);
        Say(next.name.ToUpper() + "!");
        if (lk != null) { yield return LockCore(lk, a); yield break; }
        if (MatchRules.Pin && !MatchOver) { yield return InstantPinHold(pin, a); yield break; }
        // luật không có Pin: chạy nốt clip, hai người tách ra
        yield return PinRelease(pin, a, pin.pinFrame + pin.pinLoop);
    }

    // Diễn nốt đoạn buông của clip pin rồi kết thúc như đòn thường
    IEnumerator PinRelease(MoveDef m, Wrestler v, float f0)
    {
        var bm = BakedMove.Load(m.baked);
        for (float f = f0; f < m.bakedEnd; f += Time.deltaTime * bm.fps)
        {
            if (State != WState.Attacking || v.State != WState.Held) { StandLockAbort(v); yield break; }
            SetBakedFrame(v, f);
            yield return null;
        }
        SetBakedFrame(v, m.bakedEnd);
        FinishBaked(m, v);
    }
}
