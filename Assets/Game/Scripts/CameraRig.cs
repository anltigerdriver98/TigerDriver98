using UnityEngine;

// Camera bám theo 2 đô vật, tự thu phóng và rung khi có đòn mạnh.
public class CameraRig : MonoBehaviour
{
    public Transform a, b;
    public System.Collections.Generic.IList<Wrestler> group;   // trận nhiều người: camera bao cả nhóm

    static float shake;
    Vector3 vel;
    Vector3 lookPos;

    bool preview;
    static readonly Vector3 PreviewPos = new Vector3(-1.35f, 1.45f, -3.6f);
    static readonly Vector3 PreviewLook = new Vector3(-1.35f, 1.2f, 0f);

    public static void Shake(float s) { shake = Mathf.Max(shake, s); }

    // Chế độ xem trước cho màn tạo đô vật: nhân vật ở bên phải màn hình.
    public void SetPreview(bool on)
    {
        preview = on;
        if (on)
        {
            transform.position = PreviewPos;
            lookPos = PreviewLook;
            transform.LookAt(lookPos);
            vel = Vector3.zero;
        }
        else Snap();
    }

    // Trung điểm + độ giãn của cả nhóm (nhiều người) hoặc của hai đô vật (1 đấu 1, như cũ)
    Vector3 Mid(out float spread)
    {
        if (group != null && group.Count > 2)
        {
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var w in group) if (w != null && w.Alive) { sum += w.transform.position; n++; }
            if (n >= 2)
            {
                float mx = 0f;
                foreach (var w1 in group)
                    foreach (var w2 in group)
                        if (w1 != null && w2 != null && w1.Alive && w2.Alive)
                        {
                            Vector3 dd = w1.transform.position - w2.transform.position; dd.y = 0f;
                            mx = Mathf.Max(mx, dd.magnitude);
                        }
                spread = mx;
                return sum / n;
            }
        }
        Vector3 diff0 = a.position - b.position;
        diff0.y = 0f;
        spread = diff0.magnitude;
        return (a.position + b.position) * 0.5f;
    }

    Vector3 Target(out Vector3 mid)
    {
        mid = Mid(out float spread);
        float dist = (group != null && group.Count > 2)
            ? Mathf.Lerp(8f, 14f, Mathf.InverseLerp(1.5f, 8f, spread))
            : Mathf.Lerp(7f, 11f, Mathf.InverseLerp(1.5f, 7f, spread));
        Vector3 m = mid;
        m.x *= 0.85f;
        m.z = Mathf.Clamp(m.z, -3f, 4.5f);   // u55: sàn phía sau rộng hơn
        if (mid.z < -5f) m.z = mid.z + 2f;   // u54: ra sàn phía trước thì camera lùi theo
        return m + new Vector3(0f, dist * 0.72f, -dist);
    }

    public void Snap()
    {
        if (a == null || b == null) return;
        transform.position = Target(out var mid);
        lookPos = mid + Vector3.up * 0.9f;
        transform.LookAt(lookPos);
    }

    void LateUpdate()
    {
        if (preview)
        {
            transform.position = Vector3.SmoothDamp(transform.position, PreviewPos, ref vel, 0.3f);
            transform.LookAt(PreviewLook);
            return;
        }
        if (a == null || b == null) return;
        Vector3 target = Target(out var mid);
        transform.position = Vector3.SmoothDamp(transform.position, target, ref vel, 0.3f);
        lookPos = Vector3.Lerp(lookPos, mid + Vector3.up * 0.9f, Time.deltaTime * 6f);
        transform.LookAt(lookPos);
        if (shake > 0f)
        {
            transform.position += Random.insideUnitSphere * shake * 0.35f;
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 1.6f);
        }
    }
}
