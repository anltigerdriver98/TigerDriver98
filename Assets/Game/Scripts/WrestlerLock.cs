using System.Collections;
using UnityEngine;

// u56 (24/12/2026): KHOÁ ĐỨNG (MoveDef.standLock): chọn trong bộ đòn vật trước mặt / sau lưng như đòn thường.
//   Vào thế -> lặp vòng siết: Đ mất máu mỗi giây, bấm liên tục để thoát; P bấm S = buông; tối đa 9 giây. Luật Tap-out / Rope break như khoá nằm sàn.
//   Thoát hoặc buông: cả hai đứng. Đ hết máu thì ngã.
public partial class Wrestler
{
    IEnumerator StandLockRoutine(MoveDef m, BakedMove bm)
    {
        var v = opponent;
        State = WState.Attacking;
        attackKind = 4;
        animSerial++;
        submitting = true;
        subRelease = false;
        v.StopAllCoroutines();
        v.State = WState.Held; v.opponent = this;
        v.scripted = true;
        v.escapeMeter = 0f;
        v.throwTilt = 0f;
        leanTilt = 0f;
        holdTime = 0f;
        Vector3 d = Flat(v.transform.position - transform.position);
        if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
        baked.Play(bm, 0, transform, 0.2f);
        v.baked.Play(bm, 1, transform, 0.2f);
        PlaceBakedVictim(v);
        Say(m.name.ToUpper() + "!");
        Sfx.Whoosh();

        for (float f = 0f; f < m.bakedHold; f += Time.deltaTime * bm.fps)
        {
            if (v.State != WState.Held) { StandLockAbort(v); yield break; }
            SetBakedFrame(v, f);
            yield return null;
        }
        yield return LockCore(m, v);   // u57: vòng siết chung + nối khoá (WrestlerLockChain.cs)
    }

    // Hết khoá đứng: cả hai đứng
    void StandLockEnd(MoveDef m, Wrestler v, bool escaped)
    {
        bool rear = System.Array.IndexOf(MoveDef.AllRear, m) >= 0;
        Vector3 fwd = Flat(transform.forward).normalized;
        // cả hai đứng lại đúng chỗ
        int z = onFloor ? 2 : onApron ? 1 : 0;
        Vector3 vp = PlaceInZone(v.baked.BakedPelvisWorld(), z), ap = PlaceInZone(baked.BakedPelvisWorld(), z);
        if (Flat(vp - ap).magnitude < 0.75f) vp = PlaceInZone(ap + fwd * 0.8f, z);
        transform.position = ap;
        transform.rotation = Quaternion.LookRotation(fwd);
        v.transform.position = vp;
        v.transform.rotation = Quaternion.LookRotation(rear ? fwd : -fwd);
        v.scripted = false;
        v.throwTilt = 0f;
        v.prone = false;
        attackKind = 0;
        baked.Stop(m.outFade);
        v.baked.Stop(m.outFade);
        if (v.HP <= 0f) { v.GoDown(1.6f); State = WState.Idle; }
        else if (escaped)
        {
            v.State = WState.Idle;
            State = WState.Stunned;
            stateTimer = 0.7f;
            knockVel = -fwd * 2f;
            Sfx.Hit();
        }
        else
        {
            v.State = WState.Stunned;
            v.stateTimer = 0.8f;
            State = WState.Idle;
        }
    }

    // Đ đã thoát khỏi thế giữ vì lý do khác (người thứ 3 phá, hết fall...)
    void StandLockAbort(Wrestler v)
    {
        submitting = false;
        attackKind = 0;
        baked.Stop(0.2f);
        if (v.baked != null && v.baked.Current != null && v.opponent == this) v.baked.Stop(0.2f);
        if (State == WState.Attacking) State = WState.Idle;
    }
}
