using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// u58 (24/12/2026, batch 58): COUNTER cho đòn góc (Đ dựa góc) và đòn trên cột (Đ ngồi trên dây góc). Clip Cctr_* dùng CHUNG GỐC với đòn của P: Attacker = P, Victim = Đ (người phản).
//   Đ bấm trúng vùng đỏ -> đòn của P chạy tiếp tới khung "at" rồi đổi sang clip counter.
//   link >= 0: tới khung đó Đ đã vào thế của họ đòn fam -> chọn ngẫu nhiên 1 đòn trong họ chạy tiếp (Resources/Moves/CtrMap.txt, dòng Cctr_*), đòn này P phản lại được như thường.
public class CornerCtr
{
    public string file, fam;
    public float at, link = -1f, hit, end, dmg, pin = -1f;
    public bool bothDown, onTop;         // hết clip: cả hai nằm · Đ vẫn đứng trên cột
    public MoveDef dmgOf;                // lấy sát thương của đòn này (null = dmg)
    MoveDef def;
    public MoveDef Def => def ?? (def = new MoveDef { name = file, kind = MoveKind.Instant, baked = file, bakedHold = 0f, bakedImpact = hit, bakedEnd = end, bakedSway = 0f, attackerFalls = bothDown, faceEnd = true, downTime = 1.8f, shake = 0.45f, pinFrame = pin });

    static Dictionary<string, CornerCtr> map;
    public static CornerCtr Of(MoveDef m)
    {
        if (m == null || m.baked == null) return null;
        if (map == null) map = new Dictionary<string, CornerCtr>
        {
            { "CnMountedPunches", new CornerCtr { file = "Cctr_MountedPunches_Powerbomb", at = 41f, link = 43f, hit = 55f, end = 83f, dmgOf = MoveDef.Powerbomb } },
            { "CnShoulderBarge", new CornerCtr { file = "Cctr_ShoulderBarge_SunsetFlip", at = 9f, hit = 23f, end = 69f, dmg = 5f, pin = 44f, bothDown = true } },
            { "CnStingerSplash", new CornerCtr { file = "Cctr_StingerSplash_Spinebuster", at = 6f, hit = 39f, end = 73f, dmgOf = MoveDef.Spinebuster } },
            { "CnHipAttack", new CornerCtr { file = "Cctr_HipAttack_German", at = 7f, link = 44f, hit = 59f, end = 91f, dmgOf = MoveDef.GermanSuplex, bothDown = true } },
            { "CnCannonball", new CornerCtr { file = "Cctr_Cannonball_Powerbomb", at = 12f, link = 33f, hit = 45f, end = 73f, dmgOf = MoveDef.Powerbomb } },
            { "Superplex", new CornerCtr { file = "Cctr_Superplex_SuperCodeRed", at = 7f, hit = 41f, end = 77f, dmgOf = MoveDef.SuperCodeRed } },
            { "Frankensteiner", new CornerCtr { file = "Cctr_Frankensteiner_SuperPowerbomb", at = 10f, hit = 48f, end = 75f, dmgOf = MoveDef.SuperPowerbomb } },
            { "SuperPowerbomb", new CornerCtr { file = "Cctr_SuperPowerbomb_Frankensteiner", at = 39f, hit = 37f, end = 81f, dmgOf = MoveDef.Frankensteiner } },
            { "SuperCodeRed", new CornerCtr { file = "Cctr_SuperCodeRed_Slip", at = 39f, hit = 18f, end = 73f, dmg = 8f } },
            { "SuperSpanishFly", new CornerCtr { file = "Cctr_SuperSpanishFly_Shove", at = 26f, hit = 41f, end = 61f, dmg = 10f, onTop = true } },
            { "SuperMuscleBuster", new CornerCtr { file = "Cctr_MuscleBuster_RearFacelock", at = 43f, link = 35f, hit = 47f, end = 91f, dmgOf = MoveDef.RflSuplex, bothDown = true } },
        };
        return map.TryGetValue(m.baked, out var c) && BakedMove.Load(c.file) != null ? c : null;
    }
}

public partial class Wrestler
{
    bool cornerCtrReq;      // (người ra đòn góc) đối thủ đã bấm trúng vùng đỏ

    // Đòn trên cột của P (this): Đ đang ngồi trên dây góc, gốc đòn = transform của P. Có counter + pin (Super Code Red)
    IEnumerator CornerTopRoutine(MoveDef m, Wrestler v)
    {
        var mb = BakedMove.Load(m.baked);
        var cc = v.cwActive && v.cwFrom == this ? CornerCtr.Of(m) : cornerCtrReq ? CornerCtr.Of(m) : null;
        baked.Play(mb, 0, transform, 0.15f);
        v.baked.Play(mb, 1, transform, 0.15f);
        baked.correction = Vector3.zero; v.baked.correction = Vector3.zero;
        bool pinNow = m.pinFrame > 0f && MatchRules.Pin && !MatchOver, hit = false;
        float f = 0f, stop = pinNow ? m.pinFrame : m.bakedEnd;
        while (f < stop)
        {
            if (v.State != WState.Held || State != WState.Attacking) { StandLockAbort(v); yield break; }
            f += Time.deltaTime * mb.fps;
            if (cc != null && f >= cc.at)
            {
                v.CloseCounter(this);
                if (cornerCtrReq) { SetBakedFrame(v, cc.at); v.StartCoroutine(v.CornerCounterRoutine(this, m, cc)); yield break; }
                cc = null;
            }
            SetBakedFrame(v, f);
            if (!hit && f >= m.bakedImpact)
            {
                hit = true;
                v.Damage(m.damage * DamageMult);
                v.hitPop = 1f;
                Sfx.Slam();
                CameraRig.Shake(0.5f);
                Crowd.Excite();
                Say(m.name.ToUpper() + "!");
            }
            yield return null;
        }
        if (pinNow) { yield return InstantPinHold(m, v); yield break; }
        FinishBaked(m, v);
    }

    // Chạy trên người PHẢN (this = Đ). a = P vừa ra đòn "old", đang ở khung c.at
    IEnumerator CornerCounterRoutine(Wrestler a, MoveDef old, CornerCtr c)
    {
        a.cornerCtrReq = false;
        a.cornerHolding = false; a.cornerBtn = -1;
        a.StopAllCoroutines();
        opponent = a; a.opponent = this;
        Vector3 cp = new Vector3(Mathf.Sign(transform.position.x) * CornerD, 0f, Mathf.Sign(transform.position.z) * CornerD);
        inCorner = false; cornerBm = null; cornerMoveLock = false; cornerMoveBy = null;
        whipped = false; knockVel = Vector3.zero; a.knockVel = Vector3.zero;
        escapeMeter = 0f; a.escapeMeter = 0f;
        State = WState.Attacking; attackKind = 4; animSerial++; scripted = true;
        a.State = WState.Held; a.attackKind = 0; a.scripted = true; a.running = false;
        var bm = BakedMove.Load(c.file);
        a.PlaceBakedVictim(this);
        a.baked.correction = Vector3.zero; baked.correction = Vector3.zero;
        a.baked.Play(bm, 0, a.transform, 0.12f);
        baked.Play(bm, 1, a.transform, 0.12f);
        Sfx.Hit();
        Debug.Log("[Counter góc] " + displayName + " phản " + old.name + " của " + a.displayName + ": " + c.file);
        // đòn nối (nếu có dòng trong CtrMap)
        CtrLink link = null; MoveDef next = null;
        if (c.link >= 0f)
        {
            var rows = CtrLinks().FindAll(l => l.clip == c.file && MoveByFile(l.file) != null && BakedMove.Load(l.file) != null);
            if (rows.Count > 0) { link = rows[Random.Range(0, rows.Count)]; next = MoveByFile(link.file); }
        }
        bool pinNow = c.pin > 0f && MatchRules.Pin && !MatchOver, hit = false;
        float stop = link != null ? c.link : pinNow ? c.pin : c.end;
        for (float f = 0f; f < stop; )
        {
            if (a.State != WState.Held || State != WState.Attacking) { StandLockAbort(a); scripted = false; yield break; }
            a.SetBakedFrame(this, f);
            if (link == null && !hit && f >= c.hit)
            {
                hit = true;
                a.Damage((c.dmgOf != null ? c.dmgOf.damage : c.dmg) * DamageMult);
                a.hitPop = 1f;
                Sfx.Slam();
                CameraRig.Shake(0.45f);
                Crowd.Excite();
            }
            yield return null;
            f += Time.deltaTime * bm.fps;
        }
        a.SetBakedFrame(this, stop);
        scripted = false;
        if (link != null)      // vào họ đòn: đổi vai, chạy tiếp như counter đòn vật
        {
            Quaternion R = a.transform.rotation;
            Vector3 np = a.transform.position + R * new Vector3(link.dx, 0f, link.dz) * baked.Scale;
            np.y = FloorY;
            transform.SetPositionAndRotation(np, R * Quaternion.Euler(0f, link.yaw, 0f));
            a.scripted = false;
            a.State = WState.Grappled;
            State = WState.Grappling; attackKind = 0;
            grappleRear = false;
            Say(displayName + " phản đòn: " + next.name);
            keepFacing = true;
            yield return RunBakedMove(next, BakedMove.Load(next.baked), false, true, 1f, link.frame);
            yield break;
        }
        if (pinNow) { yield return InstantPinHold(c.Def, a); yield break; }
        FinishBaked(c.Def, a);
        if (c.onTop)           // Đ vẫn đứng trên cột: ra đòn Diving được ngay
        {
            topCorner = cp;
            Vector3 top = cp * (4.02f / CornerD); top.y = FloorY + 1.23f;
            transform.SetPositionAndRotation(top, Quaternion.LookRotation(Flat(-cp)));
            scripted = true; onTop = true; onApron = false;
            State = WState.OnTop;
        }
    }
}
