using System.Collections.Generic;
using UnityEngine;

// Trận nhiều người: mỗi đô vật có một "mục tiêu hiện tại" (opponent). Mọi đòn đều áp lên mục tiêu này.
// Đang ra đòn / vật / bị vật... thì mục tiêu bị khoá, đổi mục tiêu được hoãn đến khi xong.
public partial class Wrestler
{
    [System.NonSerialized] public Wrestler lastAttacker;
    [System.NonSerialized] public float lastAttackedT = -99f;
    [System.NonSerialized] public bool eliminated;   // đã bị loại khỏi fall hiện tại
    Wrestler pendingTarget;
    // u49: người chơi bấm Shift tới ô TRỐNG: không nhắm ai. Đòn vẫn cần một đối thủ nên game tự lấy người gần nhất (ưu tiên phía trước mặt), không hiện dấu.
    [System.NonSerialized] public bool noTarget;
    float noTargetPickT;

    // Tornado / Tag: team = đội (0-3, đánh số lại theo cột có người), -1 = không chia đội
    [System.NonSerialized] public int team = -1;
    public bool IsAlly(Wrestler o) { return o != null && o != this && team >= 0 && team == o.team; }

    public bool Alive => gameObject.activeInHierarchy && !eliminated && !waiting;

    // ----- Tag team: người đang chờ ngoài apron không bị đánh, không bị nhắm, không đánh ai -----
    [System.NonSerialized] public bool waiting;
    [System.NonSerialized] public WrestlerProfile curProfile;   // hồ sơ đang mang (tag = đổi hồ sơ giữa hai vật thể)
    public void SetHP(float v) { HP = Mathf.Clamp(v, 0f, maxHP); }
    // Góc đài của mỗi đội (Tag / Tornado): đội 1 góc -,-  ·  đội 2 +,+  ·  đội 3 +,-  ·  đội 4 -,+
    public static Vector2 TeamCornerSign(int team)
    {
        switch (team)
        {
            case 1: return new Vector2(1f, 1f);
            case 2: return new Vector2(1f, -1f);
            case 3: return new Vector2(-1f, 1f);
            default: return new Vector2(-1f, -1f);
        }
    }

    // Đặt người chờ lên apron ở góc đài của đội mình. slot: người chờ thứ mấy (đứng lùi dần dọc apron)
    public void GoWaiting(int team, int slot = 0)
    {
        Vector2 sg = TeamCornerSign(team);
        waiting = true;
        onApron = true; onFloor = false; onTop = false;
        // 5 người đầu đứng dọc cạnh X của góc, người thứ 6 trở đi đứng dọc cạnh Z
        if (slot < 5) transform.position = new Vector3(sg.x * ApronD, GroundY, sg.y * (ApronD - 0.6f - slot * 0.7f));
        else transform.position = new Vector3(sg.x * (ApronD - 0.6f - (slot - 5) * 0.7f), GroundY, sg.y * ApronD);
        transform.rotation = Quaternion.LookRotation(new Vector3(-sg.x, 0f, -sg.y));
    }
    public Wrestler SelectedTarget => pendingTarget != null ? pendingTarget : opponent;

    public bool TargetLocked
    {
        get
        {
            switch (State)
            {
                case WState.Attacking: case WState.Setup: case WState.Held: case WState.Grappling: case WState.Grappled:
                case WState.Pinning: case WState.Pinned: case WState.GroundGrab: case WState.GroundHeld: case WState.BeingThrown:
                    return true;
            }
            return false;
        }
    }

    // Đang ở thế tấn công (dùng để biết ai vừa gây sát thương)
    bool IsAttackerState
    {
        get
        {
            switch (State)
            {
                case WState.Attacking: case WState.Setup: case WState.Grappling: case WState.Pinning: case WState.GroundGrab: case WState.OnTop:
                    return true;
            }
            return false;
        }
    }

    // Đổi mục tiêu. Đang bị khoá thì nhớ lại và áp dụng khi hết khoá.
    public void SetTarget(Wrestler t, string why = null)
    {
        if (t == null || t == this || !t.Alive || IsAlly(t)) return;
        if (t == opponent) { pendingTarget = null; return; }
        if (TargetLocked) { pendingTarget = t; return; }
        opponent = t;
        pendingTarget = null;
        Debug.Log("[Mục tiêu] " + displayName + " -> " + t.displayName + (why != null ? " (" + why + ")" : ""));
    }

    void TickTarget()
    {
        var mm = MatchManager.Instance;
        if (mm == null || mm.Fighters.Count < 2 || waiting) return;
        if (pendingTarget != null && !pendingTarget.Alive) pendingTarget = null;
        if (TargetLocked) return;
        if (pendingTarget != null) { var t = pendingTarget; pendingTarget = null; SetTarget(t, "đã chờ xong đòn"); }
        if (noTarget && Time.time >= noTargetPickT)
        {
            noTargetPickT = Time.time + 0.2f;
            Wrestler near = null; float nd = 1e9f;
            Vector3 fw = Flat(transform.forward);
            foreach (var f in mm.Fighters)
            {
                if (f == this || !f.Alive || IsAlly(f)) continue;
                Vector3 d = Flat(f.transform.position - transform.position);
                float sc = d.magnitude * (Vector3.Dot(d.normalized, fw) > 0.3f ? 1f : 1.8f);
                if (sc < nd) { nd = sc; near = f; }
            }
            if (near != null) opponent = near;
            return;
        }
        if (opponent == null || !opponent.Alive)
        {
            Wrestler best = null; float bd = 1e9f;
            foreach (var f in mm.Fighters)
            {
                if (f == this || !f.Alive || IsAlly(f)) continue;
                float d = Flat(f.transform.position - transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = f; }
            }
            if (best != null) SetTarget(best, "mục tiêu cũ không còn");
        }
    }

    // Ai đang đánh mình: người nào đang ở thế tấn công và nhắm vào mình. Không có thì coi là mục tiêu hiện tại (như 1 đấu 1).
    Wrestler FindAttacker()
    {
        var mm = MatchManager.Instance;
        if (mm != null && mm.Fighters.Count > 2)
            foreach (var w in mm.Fighters)
                if (w != this && w.Alive && w.opponent == this && w.IsAttackerState) return w;
        return opponent;
    }

    // Đẩy nhau ra với mọi đô vật khác (1 đấu 1 vẫn chỉ có một đối thủ nên y như cũ)
    void SeparateAll()
    {
        var mm = MatchManager.Instance;
        if (mm == null || mm.Fighters.Count <= 2) { SeparateFrom(opponent); return; }
        foreach (var f in mm.Fighters)
            if (f != this) SeparateFrom(f);
    }

    void SeparateFrom(Wrestler o)
    {
        if (o == null || !o.Alive || !Solid() || !o.Solid() || CellSeparates(o)) return;   // u56: người trên mái không đẩy người dưới sàn
        Vector3 d = transform.position - o.transform.position;
        d.y = 0f;
        float dist = d.magnitude;
        const float min = 0.8f;
        if (dist >= min) return;
        if (dist < 0.001f) { d = Vector3.right; dist = 0.001f; }
        transform.position += d / dist * (min - dist) * 0.5f;
    }

    // Lời bình luận: thêm "A → B:" phía trước khi trận có hơn 2 người
    void Say(string s)
    {
        MatchManager.Popup(MatchManager.Tag(this, opponent, s));
    }
}
