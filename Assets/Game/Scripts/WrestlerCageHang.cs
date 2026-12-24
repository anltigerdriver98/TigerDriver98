using System.Collections;
using UnityEngine;

// u58 (24/12/2026, batch 59): BÁM VÁCH LỒNG (Blender\Fx: basic_cagemove_v1, fx_cagepunch_*, fx_cagelegsweep_*, fx_cagefall_v1; export_new33.py).
//   Z ở vách (lồng thép: từ apron · Hell in a Cell: từ ngoài lồng) = nhảy bám rồi ĐỨNG YÊN. Mũi tên lên / xuống / trái / phải = leo từng vòng (0.6 m / 0.3 m). Tới đỉnh mà vẫn giữ lên = trèo qua / lên mái.
//   Xuống hết mà vẫn giữ xuống, hoặc bấm Z = rời vách. Hai người bám cạnh nhau: A = đấm, S = Russian leg sweep (cả hai rơi).
//   Toạ độ clip: vách z = 0, người ở z < 0, mặt đài y 0.52. Leo từ sàn ngoài (Hell in a Cell): hạ cả clip 0.52 m.
public partial class Wrestler
{
    const float HangLow = 2.22f, HangStep = 0.6f, HangZ = -0.31f, SteelTop = 4.02f, HiacTop = 5.22f;
    [System.NonSerialized] public bool cageHang;       // đang ở thế bám (đánh trúng được, đấm nhau được)
    Vector3 hangN; float hangAlong, hangH; bool hangHiac, hangMoving, hangZ, hangDown;
    int hangAct;                                       // nút vừa bấm: 1 = A, 2 = S
    float hangJoltT = -9f, hangPairT = -9f, aiHangT;
    Wrestler hangLockBy;                               // đang bị người bám cạnh ra đòn: người đó điều khiển hoạt ảnh của mình
    bool HangLocked => hangLockBy != null && Time.time - hangLockBy.hangPairT < 0.15f;
    bool HangHittable => cageHang && hangH < 3.3f;     // người đứng dưới với tới

    Quaternion HangR => Quaternion.LookRotation(hangHiac ? -hangN : hangN);
    Vector3 HangPelvis(float along, float h) => Flat(Side(hangN, hangHiac ? Cage.HiacE : Cage.SteelE, along)) + HangR * new Vector3(0f, 0f, HangZ)
        + Vector3.up * (h - (hangHiac ? GroundY : 0f) - (1f - baked.Scale) * 0.95f);
    // người bám đi sang PHẢI của mình thì toạ độ dọc vách tăng (+1) hay giảm (-1)
    float HangRightSign { get { Vector3 r = HangR * Vector3.right; return Mathf.Sign(Mathf.Abs(hangN.x) > 0.5f ? r.z : r.x); } }
    float HangLimit => hangHiac ? 6.2f : 4.3f;
    bool HangSpotOk(float along)
    {
        if (Mathf.Abs(along) > HangLimit) return false;
        float door = hangHiac ? 1.35f : Tune.CageDoorHalf + 0.45f;
        return !(Mathf.Abs(hangN.x) > 0.5f && Mathf.Abs(along) < door);
    }

    void HangReset() { cageHang = false; hangLockBy = null; hangAct = 0; hangZ = false; topStun = false; roofFalling = false; ropeOn = false; }

    void HangApply(BakedMove bm, float f, Vector3 pelvis)
    {
        baked.frame = f;
        baked.correctionIn = true; baked.correctionStart = -1f; baked.correctionEnd = 0f;
        baked.correction = Vector3.zero;
        baked.correction = pelvis - baked.BakedPelvisWorld();
        transform.position = new Vector3(pelvis.x, Mathf.Max(0f, pelvis.y - bm.h0 * baked.Scale), pelvis.z);
    }

    // true = bắt đầu được (có đủ hoạt ảnh)
    bool StartCageHang(Vector3 n, float along, bool hiac)
    {
        if (baked == null || BakedMove.Load("BsCageMove") == null) return false;
        hangN = n; hangHiac = hiac; hangDown = false;
        along = Mathf.Clamp(along, -HangLimit, HangLimit);
        if (!HangSpotOk(along)) along = (along >= 0f ? 1f : -1f) * (hiac ? 1.4f : Tune.CageDoorHalf + 0.5f);
        StartCoroutine(CageHangRoutine(along, HangLow, true));
        return true;
    }

    IEnumerator CageHangRoutine(float along, float h, bool jump)
    {
        var bm = BakedMove.Load("BsCageMove");
        State = WState.Climbing;
        attackKind = 0; animSerial++;
        scripted = true; running = false; knockVel = Vector3.zero;
        hangAlong = along; hangH = h; hangMoving = false; hangZ = false; hangAct = 0; hangLockBy = null; aiHangT = Time.time + Random.Range(0.4f, 1f);
        if (fxAnchor == null) fxAnchor = new GameObject(name + "_FxAnchor").transform;
        Quaternion R = HangR;
        fxAnchor.SetPositionAndRotation(Flat(HangPelvis(along, h)), R);
        transform.rotation = R;
        if (jump)
        {
            if (isPlayer) Say("Mũi tên: leo · A: đấm · S: vật · Z: xuống");
            Debug.Log("[Lồng] " + displayName + " bám vách lồng");
            Vector3 at = transform.position + Vector3.up * bm.h0 * baked.Scale, e = bm.SamplePelvis(0, 29f), s = bm.SamplePelvis(0, 0f);
            Vector3 off = at - (HangPelvis(along, h) + R * (s - e));
            baked.Play(bm, 0, fxAnchor, 0.15f);
            fxBm = bm;
            for (float t = 0f; t < 29f; t += Time.deltaTime * bm.fps * Tune.CageMoveRate)
            {
                fxTickT = Time.time;
                HangApply(bm, t, HangPelvis(along, h) + R * (bm.SamplePelvis(0, t) - e) + off * (1f - Mathf.Clamp01(t / 12f)));
                yield return null;
            }
        }
        cageHang = true;
        int mode = 0; float f = 29f, fs = 29f, fe = 77f;
        while (true)
        {
            if (State != WState.Climbing || MatchOver) { cageHang = false; yield break; }
            fxTickT = Time.time;
            if (HangLocked) { mode = 0; hangMoving = false; f = fs = 29f; fe = 77f; hangAct = 0; yield return null; continue; }
            if (baked.Current != bm) { baked.Play(bm, 0, fxAnchor, 0.12f); mode = 0; f = fs = 29f; fe = 77f; }
            fxBm = bm;
            f += Time.deltaTime * bm.fps * (mode == 0 ? 1f : Tune.CageMoveRate);
            if (mode != 0 && f >= fe)      // xong một vòng: tay chân nằm đúng ô lưới
            {
                if (mode == 1) hangAlong += HangRightSign * 0.3f;
                else if (mode == 2) hangAlong -= HangRightSign * 0.3f;
                else hangH += mode == 3 ? HangStep : -HangStep;
                mode = 0; f = fs = 29f; fe = 77f;
            }
            if (mode == 0)
            {
                if (f > 77f) f -= 48f;
                hangMoving = false;
                if (hangAct != 0)
                {
                    int act = hangAct; hangAct = 0;
                    var v = HangMate(out int side);
                    if (v != null)
                    {
                        yield return HangPair(v, side, act == 2);
                        if (act == 2) yield break;     // leg sweep: cả hai đã rơi xuống
                        continue;
                    }
                    if (isPlayer) Say("Chưa có ai bám cạnh");
                }
                Vector2 inp = isPlayer ? moveInput : AiHang();
                if (hangZ) { yield return HangDrop(bm); yield break; }
                int go = 0;
                if (Mathf.Abs(inp.y) > 0.45f && Mathf.Abs(inp.y) >= Mathf.Abs(inp.x)) go = inp.y > 0f ? 3 : 4;
                else if (Mathf.Abs(inp.x) > 0.45f)
                {
                    // vách trước / sau: theo màn hình; hai vách bên: theo người đang bám
                    float want = Mathf.Abs(hangN.z) > 0.5f ? Mathf.Sign(inp.x) * Mathf.Sign((R * Vector3.right).x) : Mathf.Sign(inp.x);
                    if (HangSpotOk(hangAlong + want * HangRightSign * 0.3f) && !HangTaken(hangAlong + want * HangRightSign * 0.3f)) go = want > 0f ? 1 : 2;
                }
                if (go == 3 && hangH >= (hangHiac ? HiacTop : SteelTop) - 0.05f)
                {
                    cageHang = false;
                    yield return HangOverTop();
                    yield break;
                }
                if (go == 4 && hangH <= HangLow + 0.05f) { yield return HangDrop(bm); yield break; }
                if (go != 0) { mode = go; hangMoving = true; f = fs = go == 1 ? 79f : go == 2 ? 119f : go == 3 ? 159f : 199f; fe = fs + 18f; }
            }
            Vector3 jolt = Vector3.zero;
            float jt = Time.time - hangJoltT;
            if (jt < 0.35f) jolt = R * new Vector3(0f, -0.03f, -0.14f) * Mathf.Sin(jt / 0.35f * Mathf.PI);
            HangApply(bm, f, HangPelvis(hangAlong, hangH) + R * (bm.SamplePelvis(0, f) - bm.SamplePelvis(0, fs)) + jolt);
            yield return null;
        }
    }

    // Trèo qua đỉnh lồng thép / lên mái: nối vào clip cũ ở khung có cùng độ cao hông
    IEnumerator HangOverTop()
    {
        if (!hangHiac) { yield return CageClimbClip(BakedMove.Load("BsCageClimb"), hangN, hangAlong, 91f); yield break; }
        var up = BakedMove.Load("FxCellUp");
        float best = 1e9f; int k = 0;
        for (int i = 40; i < 132; i++) { float e = Mathf.Abs(up.SamplePelvis(0, i).y - (hangH - GroundY)); if (e < best) { best = e; k = i; } }
        yield return RoofClimbRoutine(up, true, hangN, hangAlong, k);
    }

    // Rời vách: rơi xuống chỗ xuất phát (apron / sàn ngoài)
    IEnumerator HangDrop(BakedMove bm)
    {
        cageHang = false; hangZ = false;
        fxBm = null;
        Vector3 a = transform.position, b = Side(hangN, hangHiac ? ArenaLayout.CellOut : ApronD, hangAlong);
        b.y = hangHiac ? 0f : GroundY;
        baked.correction = Vector3.zero;
        baked.Stop(0.25f);
        float dur = Mathf.Max(0.3f, Mathf.Sqrt(2f * Mathf.Max(0f, a.y - b.y) / 9.8f));
        for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
        {
            Vector3 q = Vector3.Lerp(a, b, t); q.y = Mathf.Lerp(a.y, b.y, t * t);
            transform.position = q;
            yield return null;
        }
        transform.position = b;
        onApron = !hangHiac; onFloor = hangHiac; outCell = hangHiac;
        edgeSafe = true;
        scripted = false;
        State = WState.Idle;
    }

    Wrestler HangMate(out int side)
    {
        side = 1;
        var mm = MatchManager.Instance;
        if (mm == null) return null;
        Wrestler best = null; float bd = Tune.HangReach;
        foreach (var c in mm.Fighters)
        {
            if (c == null || c == this || !c.cageHang || c.hangMoving || c.HangLocked || c.hangHiac != hangHiac || (c.hangN - hangN).sqrMagnitude > 0.01f || IsAlly(c)) continue;
            float d = c.hangAlong - hangAlong;
            if (Mathf.Abs(c.hangH - hangH) > 0.65f || Mathf.Abs(d) > bd || Time.time - c.hangPairT < 0.15f) continue;
            bd = Mathf.Abs(d); best = c; side = d * HangRightSign >= 0f ? 1 : -1;
        }
        return best;
    }
    bool HangTaken(float along)
    {
        var mm = MatchManager.Instance;
        if (mm == null) return false;
        foreach (var c in mm.Fighters)
            if (c != null && c != this && c.cageHang && c.hangHiac == hangHiac && (c.hangN - hangN).sqrMagnitude < 0.01f && Mathf.Abs(c.hangH - hangH) < 1.2f
                && Mathf.Abs(c.hangAlong - along) < 0.6f && Mathf.Abs(c.hangAlong - along) < Mathf.Abs(c.hangAlong - hangAlong)) return true;
        return false;
    }
    Vector2 AiHang()
    {
        if (Time.time > aiHangT && HangMate(out _) != null) { aiHangT = Time.time + Random.Range(0.8f, 1.8f); hangAct = Random.value < 0.7f ? 1 : 2; return Vector2.zero; }
        return new Vector2(0f, hangDown ? -1f : 1f);
    }

    // ---------- Đấm / leg sweep trên vách: this = người ra đòn, v = người bám bên cạnh (side 1 = bên phải mình) ----------
    IEnumerator HangPair(Wrestler v, int side, bool sweep)
    {
        var bm = BakedMove.Load((sweep ? "FxCageLegsweep" : "FxCagePunch") + (side > 0 ? "R" : "L"));
        if (bm == null) yield break;
        opponent = v;
        float dist = sweep ? 0.6f : 0.75f, dir = side * HangRightSign, h = hangH;
        float a0 = hangAlong, va0 = v.hangAlong, vh0 = v.hangH, va1 = a0 + dir * dist;
        if (!HangSpotOk(va1)) va1 = va0;                        // sát góc / sát cửa: người kia đứng yên, mình dịch lại
        float a1 = va1 - dir * dist;
        v.hangLockBy = this; hangPairT = Time.time;
        Quaternion R = HangR;
        baked.Play(bm, 0, fxAnchor, 0.1f);
        v.baked.Play(bm, 1, v.fxAnchor, 0.1f);
        fxBm = bm; v.fxBm = bm;
        Vector3 s0 = bm.SamplePelvis(0, 0f), s1 = bm.SamplePelvis(1, 0f);
        Sfx.Whoosh();
        Debug.Log("[Lồng] " + displayName + (sweep ? " Russian leg sweep " : " đấm ") + v.displayName + " trên vách lồng");
        if (sweep)
        {
            cageHang = false; v.cageHang = false;      // từ đây không ai đánh trúng được nữa
            hangAlong = a1; v.hangAlong = va1; v.hangH = h;
            v.StopAllCoroutines(); v.State = WState.Climbing; v.opponent = this; v.scripted = true;
            Say("RUSSIAN LEG SWEEP!");
            bool land = false;
            const float A = 24f, B = 49f;
            float rate = HangFallRate(bm, 0, A, B, h);
            for (float f = 0f; f < bm.frames - 1; f += Time.deltaTime * bm.fps * (f > A && f < B ? rate : 1f))
            {
                hangPairT = Time.time; fxTickT = v.fxTickT = Time.time;
                float k = Mathf.SmoothStep(0f, 1f, f / 4.5f);
                HangApply(bm, f, HangFallPelvis(bm, 0, f, A, B, HangPelvis(Mathf.Lerp(a0, a1, k), h)));
                v.HangApply(bm, f, v.HangFallPelvis(bm, 1, f, A, B, v.HangPelvis(Mathf.Lerp(va0, va1, k), Mathf.Lerp(vh0, h, k))));
                if (!land && f >= B)
                {
                    land = true;
                    v.Damage(Tune.CageSweepDmg * DamageMult);
                    HP = Mathf.Max(1f, HP - Tune.CageSweepSelf);
                    v.balance = 0f; v.hitPop = 1f;
                    Sfx.Slam(); CameraRig.Shake(0.6f); Crowd.Excite();
                }
                yield return null;
            }
            v.hangLockBy = null;
            v.LandFromFx(bm, v.hangHiac ? 2 : 0, false, 3f);
            LandFromFx(bm, hangHiac ? 2 : 0, false, 1.2f);
            yield break;
        }
        bool hit = false, fell = false;
        for (float f = 0f; f < bm.frames - 1; f += Time.deltaTime * bm.fps)
        {
            if (State != WState.Climbing || MatchOver) yield break;
            hangPairT = Time.time; fxTickT = Time.time;
            float k = Mathf.SmoothStep(0f, 1f, f / 4.5f);
            HangApply(bm, f, HangPelvis(Mathf.Lerp(a0, a1, k), h) + R * (bm.SamplePelvis(0, f) - s0));
            if (!fell && !v.cageHang) fell = true;                // bị đánh rơi vì lý do khác
            if (!fell)
            {
                v.fxTickT = Time.time;
                v.HangApply(bm, f, v.HangPelvis(Mathf.Lerp(va0, va1, k), Mathf.Lerp(vh0, h, k)) + R * (bm.SamplePelvis(1, f) - s1));
                if (!hit && f >= 10f)
                {
                    hit = true;
                    v.hangAlong = va1; v.hangH = h;
                    v.lastAttacker = this; v.lastAttackedT = Time.time;
                    v.Damage(Random.Range(5f, 8f) * DamageMult);
                    v.balance = Mathf.Max(0f, v.balance - Tune.CagePunchBalance);
                    v.lastBalanceHitT = Time.time;
                    v.hitPop = 1f;
                    Sfx.Hit(); CameraRig.Shake(0.12f);
                    if (v.balance <= 0.01f) { fell = true; v.hangLockBy = null; v.CageFall(3f); }
                }
            }
            yield return null;
        }
        hangAlong = a1;
        if (!fell) { v.hangAlong = va1; v.hangH = h; v.hangLockBy = null; }
        hangPairT = -9f;
    }

    // Đường rơi: a = khung buông tay, b = khung chạm sàn. Độ cao tính theo trọng lực từ độ cao thật; Hell in a Cell: quãng ngang rút lại (khe chỉ rộng 2 m)
    Vector3 HangFallPelvis(BakedMove bm, int c, float f, float a, float b, Vector3 basePel)
    {
        Vector3 p = bm.SamplePelvis(c, f), s = bm.SamplePelvis(c, 0f);
        float land = hangHiac ? -GroundY : 0f, y;
        if (f <= a) y = basePel.y + p.y - s.y;
        else if (f >= b) y = p.y + land;
        else
        {
            float ya = basePel.y + bm.SamplePelvis(c, a).y - s.y, yb = bm.SamplePelvis(c, b).y + land, u = (f - a) / (b - a);
            y = ya - (ya - yb) * u * u;
        }
        Vector3 q = basePel + HangR * new Vector3(p.x - s.x, 0f, (p.z - s.z) * (hangHiac ? 0.4f : 1f));
        q.y = y;
        return q;
    }
    float HangFallRate(BakedMove bm, int c, float a, float b, float h)
    {
        float drop = h - (hangHiac ? GroundY : 0f) - (bm.SamplePelvis(c, b).y + (hangHiac ? -GroundY : 0f));
        float time = Mathf.Max(0.25f, Mathf.Sqrt(2f * Mathf.Max(0f, drop) / 9.8f));
        return (b - a) / (time * bm.fps);
    }

    // Bám trên vách mà trúng đòn (người đứng dưới đánh)
    void HangHit(float dmg, bool down)
    {
        Damage(dmg);
        hitPop = 1f;
        if (down) CageFall(0f); else hangJoltT = Time.time;
    }
    void CageFall(float f0)
    {
        StopAllCoroutines();
        cageHang = false; hangLockBy = null;
        StartCoroutine(CageFallRoutine(f0));
    }
    IEnumerator CageFallRoutine(float f0)
    {
        var bm = BakedMove.Load("FxCageFall");
        State = WState.Climbing;
        scripted = true;
        Say(displayName + " RƠI KHỎI LỒNG!");
        Crowd.Excite();
        if (bm == null) { yield return HangDrop(null); GoDown(2f); yield break; }
        baked.Play(bm, 0, fxAnchor, 0.1f);
        fxBm = bm;
        const float A = 21f, B = 46f;
        float rate = HangFallRate(bm, 0, A, B, hangH);
        bool land = false;
        for (float f = f0; f < bm.frames - 1; f += Time.deltaTime * bm.fps * (f > A && f < B ? rate : 1f))
        {
            fxTickT = Time.time;
            HangApply(bm, f, HangFallPelvis(bm, 0, f, A, B, HangPelvis(hangAlong, hangH)));
            if (!land && f >= B)
            {
                land = true;
                Damage(Tune.CageFallDmg * (lastAttacker != null ? lastAttacker.DamageMult : 1f));
                balance = 0f; hitPop = 1f;
                Sfx.Slam(); CameraRig.Shake(0.5f); Crowd.Excite();
            }
            yield return null;
        }
        LandFromFx(bm, hangHiac ? 2 : 0, false, 2.5f);
    }
}
