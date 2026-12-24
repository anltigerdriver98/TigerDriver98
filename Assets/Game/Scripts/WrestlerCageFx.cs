using System.Collections;
using UnityEngine;

// u58 (24/12/2026, batch 59): ĐẬP VÀO VÁCH LỒNG (fx_headsmash_v1, fx_whipcage_floor_v1) + MÁI HELL IN A CELL VỠ (fx_cellroof_fallthrough_v1). Luật mái: Cage.RoofHit (ArenaCage.cs).
public partial class Wrestler
{
    // Vách gần nhất theo hướng d: Hell in a Cell (cả 2 phía) và tường gạch ban công. dist = từ p tới vách, n = hướng tới vách
    static bool WallAhead(Vector3 p, Vector3 d, bool outside, float feetY, out Vector3 n, out float dist)
    {
        n = Vector3.zero; dist = 99f;
        Vector3 ax = Mathf.Abs(d.x) >= Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));
        if (Vector3.Dot(d, ax) < 0.7f) return false;
        float a = Vector3.Dot(p, ax), side = Mathf.Abs(ax.x) > 0.5f ? p.z : p.x;
        if (Cage.Type == Cage.Hiac && Mathf.Abs(side) < Cage.HiacE - 0.2f && feetY < 1f)
        {
            float w = outside ? -Cage.HiacE : Cage.HiacE;      // ở ngoài thì đập vào mặt ngoài: vách phía trước là vách gần mình (toạ độ âm theo hướng đi vào)
            if (w > a && w - a < 3f)
            {
                bool door = Mathf.Abs(ax.x) > 0.5f && Mathf.Abs(side) < Tune.CageDoorHalf + 0.5f && Cage.DoorBroken(outside ? -ax.x : ax.x);
                if (!door) { n = ax; dist = w - a; return true; }
            }
        }
        if (ArenaLayout.Loaded && ax.x < -0.5f && p.x < -16.2f && Mathf.Abs(p.z) < 6.8f) { n = ax; dist = p.x + 19.62f; return dist > 0f; }   // tường gạch ban công
        return false;
    }

    // Đang giữ TRƯỚC MẶT + đúp mũi tên về phía vách (Đ cách vách dưới Tune.WallSmashDist) = đập đầu vào vách
    static readonly MoveDef headSmashDef = new MoveDef { name = "Đập đầu vào vách", kind = MoveKind.Instant, baked = "FxHeadSmash", bakedHold = 0f, bakedImpact = 26f, bakedEnd = 79f, bakedSway = 0f, faceEnd = true, downTime = 1.6f, shake = 0.3f };
    bool TryHeadSmash(Vector3 d)
    {
        var v = opponent;
        if (grappleRear || v == null || !onFloor || onRoof || baked == null || v.baked == null || BakedMove.Load("FxHeadSmash") == null) return false;
        Vector3 vp = Flat(v.transform.position);
        if (!WallAhead(vp, d, outCell, transform.position.y, out var n, out float dist) || dist >= Tune.WallSmashDist) return false;
        Say("ĐẬP ĐẦU VÀO VÁCH!");
        StartCoroutine(HeadSmashRoutine(v, n, vp + n * dist));
        return true;
    }

    IEnumerator HeadSmashRoutine(Wrestler v, Vector3 n, Vector3 wall)
    {
        var bm = BakedMove.Load("FxHeadSmash");
        State = WState.Attacking; attackKind = 4; animSerial++;
        running = false; scripted = true;
        v.StopAllCoroutines();
        v.State = WState.Held; v.opponent = this;
        v.scripted = true; v.whipped = false; v.knockVel = Vector3.zero; v.escapeMeter = 0f; v.throwTilt = 0f;
        baked.Play(bm, 0, transform, 0.12f);
        v.baked.Play(bm, 1, transform, 0.12f);
        Vector3 a = transform.position, anchor = wall - n * 1.6f * baked.Scale; anchor.y = a.y;
        Quaternion r0 = transform.rotation, R = Quaternion.LookRotation(n);
        bool hit = false, stand = false;
        Sfx.Whoosh();
        for (float f = 0f; f < bm.frames - 1; f += Time.deltaTime * bm.fps)
        {
            if (!stand && v.State != WState.Held || State != WState.Attacking) { scripted = false; StandLockAbort(v); yield break; }
            float k = Mathf.SmoothStep(0f, 1f, f / 13f);
            transform.SetPositionAndRotation(Vector3.Lerp(a, anchor, k), Quaternion.Slerp(r0, R, k));
            if (!stand) { PlaceBakedVictim(v); SetBakedFrame(v, f); } else baked.frame = f;
            if (!hit && f >= 26f)
            {
                hit = true;
                v.Damage(Tune.WallSmashDmg * DamageMult);
                v.balance = Mathf.Max(0f, v.balance - Tune.WallSmashBalance);
                v.lastBalanceHitT = Time.time;
                v.hitPop = 1f;
                Sfx.Hit(); Sfx.Cage();
                CameraRig.Shake(0.3f);
                Crowd.Excite();
                Cage.Dent(wall + Vector3.up * (a.y + 1.5f), n);
                Debug.Log("[Lồng] " + displayName + " đập đầu " + v.displayName + " vào vách, Thăng bằng còn " + Mathf.RoundToInt(v.balance));
            }
            if (!stand && f >= 41f && v.balance > 0.01f)      // còn Thăng bằng: đứng choáng tại chỗ
            {
                stand = true;
                Vector3 vf = v.baked.FacingFlat();
                v.transform.position = v.PlaceInZone(v.baked.BakedPelvisWorld(), 2);
                if (vf.sqrMagnitude > 0.1f) v.transform.rotation = Quaternion.LookRotation(vf);
                v.scripted = false;
                v.State = WState.Stunned; v.stateTimer = Tune.WallSmashStun;
                v.baked.Stop(0.3f);
            }
            yield return null;
        }
        scripted = false;
        if (stand) FinishBakedSolo(headSmashDef); else FinishBaked(headSmashDef, v);
    }

    // Đang bị quăng chạy ở sàn ngoài, tới gần vách Hell in a Cell: xoay lưng đập vào vách
    bool TryWhipCage(Vector3 p, Vector3 go)
    {
        var bm = BakedMove.Load("FxWhipCage");
        if (bm == null || baked == null || Cage.Type != Cage.Hiac) return false;
        if (!WallAhead(p, go, outCell, transform.position.y, out var n, out float dist) || dist > 2.0f * baked.Scale || p.x < -12f) return false;
        StartCoroutine(WhipCageRoutine(bm, n, dist));
        return true;
    }
    IEnumerator WhipCageRoutine(BakedMove bm, Vector3 n, float dist)
    {
        State = WState.Held;                     // đang đập vách: không bị vật chen ngang
        scripted = true; whipped = false; knockVel = Vector3.zero;
        Quaternion R = Quaternion.LookRotation(n);
        float f0 = 0f, best = 1e9f, mult = lastAttacker != null ? lastAttacker.DamageMult : 1f;
        for (int i = 0; i <= 10; i++) { float e = Mathf.Abs(-bm.SamplePelvis(0, i).z * baked.Scale - dist); if (e < best) { best = e; f0 = i; } }
        Vector3 wall = Flat(transform.position) + n * dist;
        bool hit = false;
        Vector3 y0 = Vector3.up * transform.position.y;
        Vector3 tgt = wall + R * new Vector3(0f, 0f, bm.SamplePelvis(0, bm.frames - 1).z * baked.Scale) + y0;
        yield return FxPlay(bm, R, 0f, 0f, true, tgt, f0, bm.frames - 1, 1f, f =>
        {
            if (!hit && f >= 21f)
            {
                hit = true;
                Damage(Tune.WhipWallDamage * mult);
                balance = Mathf.Max(0f, balance - Tune.WhipWallBalance);
                lastBalanceHitT = Time.time;
                hitPop = 1f;
                Sfx.Hit(); Sfx.Cage();
                CameraRig.Shake(0.3f);
                Crowd.Excite();
                Say("ĐẬP VÀO VÁCH LỒNG!");
                Debug.Log("[Irish Whip] " + displayName + " đập vào vách Hell in a Cell");
                Cage.Dent(wall + y0 + Vector3.up * 1.2f, n);
            }
            return f >= 31f && balance > 0.01f;
        }, false);
        if (fxAborted)                            // còn Thăng bằng: loạng choạng ra khỏi vách
        {
            transform.position = PlaceInZone(transform.position, 2);
            scripted = false;
            State = WState.Stunned; stateTimer = 0.8f;
            if (!TryStaggerFx(true, Quaternion.LookRotation(-n))) baked.Stop(0.2f);
            yield break;
        }
        LandFromFx(bm, 2, true, 1.5f);
    }

    // ---------- Mái Hell in a Cell ----------
    [System.NonSerialized] public bool roofFalling;    // đang rơi xuyên mái: đòn của người kia không điều khiển mình nữa

    // Người ra đòn gọi lúc Đ đập xuống mái (hip = hông Đ)
    void RoofImpact(Wrestler v, Vector3 hip)
    {
        if (v == null || !v.onRoof || v.roofFalling || MatchOver) return;
        int r = Cage.RoofHit(hip);
        if (r == 0) return;
        v.StopAllCoroutines();
        v.StartCoroutine(v.RoofThroughRoutine(r == 2 ? 9f : 0f, DamageMult));
    }

    // f0 = 0: vừa làm vỡ ô · 9: rơi vào lỗ có sẵn. Clip: gốc = tâm ô, mái y 6, sàn đài y 0.52
    IEnumerator RoofThroughRoutine(float f0, float mult)
    {
        var bm = BakedMove.Load("FxRoofFallThrough");
        roofFalling = true;
        State = WState.Held; attackKind = 0; animSerial++;
        scripted = true; whipped = false; running = false; throwTilt = 0f; knockVel = Vector3.zero; forcedZone = -1;
        Vector3 pel = baked.Current != null ? baked.BakedPelvisWorld() : transform.position, hd0 = baked.HeadDirFlat();
        Vector3 c = Cage.RoofCenter(pel), at = c + new Vector3(Mathf.Clamp(pel.x - c.x, -0.6f, 0.6f), 0f, Mathf.Clamp(pel.z - c.z, -0.6f, 0.6f));
        MatchManager.Big("XUYÊN MÁI LỒNG!");
        Say(displayName + " RƠI XUYÊN MÁI!");
        Crowd.Excite();
        Debug.Log("[Mái lồng] " + displayName + (f0 > 0f ? " rơi vào lỗ thủng" : " làm vỡ mái, rơi xuống đài"));
        if (fxAnchor == null) fxAnchor = new GameObject(name + "_FxAnchor").transform;
        // giữ hướng nằm của đòn vừa rồi: trong clip đầu quay về hướng nào thì xoay gốc cho trùng
        Vector3 hc = bm.SampleRot(0, 0, 45f) * Vector3.up; hc.y = 0f;
        Quaternion R = hd0.sqrMagnitude > 0.1f && hc.sqrMagnitude > 0.1f ? Quaternion.Euler(0f, Vector3.SignedAngle(hc, hd0, Vector3.up), 0f) : transform.rotation;
        fxAnchor.SetPositionAndRotation(c, R);
        baked.Play(bm, 0, fxAnchor, 0.15f);
        fxBm = bm;
        bool land = false;
        for (float f = f0; f < bm.frames - 1; f += Time.deltaTime * bm.fps)
        {
            fxTickT = Time.time;
            float k = Mathf.Clamp01((f - f0) / 8f);
            Vector3 s = bm.SamplePelvis(0, f), q = Vector3.Lerp(new Vector3(pel.x, 0f, pel.z), at, k);
            q.y = s.y - (1f - baked.Scale) * 0.1f;
            HangApply(bm, f, q);
            if (onRoof && f >= 12f) { onRoof = false; onFloor = false; outCell = false; onApron = false; selfOutT = Time.time; }
            if (!land && f >= 41f)
            {
                land = true;
                Damage(Tune.RoofThroughDmg * mult);
                balance = 0f; hitPop = 1f;
                Sfx.Hit(); Sfx.Slam();
                CameraRig.Shake(0.9f);
                Crowd.Excite();
            }
            yield return null;
        }
        roofFalling = false;
        LandFromFx(bm, 0, false, Tune.RoofThroughDown);
    }
}
