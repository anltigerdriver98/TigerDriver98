using UnityEngine;
using UnityEngine.EventSystems;

public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public RectTransform knob;
    public float radius = 120f;

    RectTransform rt;
    bool outside;
    float lastOut = -1f;
    Vector2 lastDir;

    void Awake() { rt = (RectTransform)transform; }

    public void OnPointerDown(PointerEventData e) { OnDrag(e); }

    public void OnDrag(PointerEventData e)
    {
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out Vector2 local))
        {
            Vector2 v = Vector2.ClampMagnitude(local, radius);
            knob.anchoredPosition = v;
            TouchControls.Move = v / radius;
            // Kéo ra mép 2 lần nhanh cùng hướng = bấm đúp mũi tên
            bool now = v.magnitude > radius * 0.8f;
            if (now && !outside)
            {
                Vector2 d = v.normalized;
                if (Time.unscaledTime - lastOut < 0.35f && Vector2.Dot(d, lastDir) > 0.7f) TouchControls.Flick(d);
                lastOut = Time.unscaledTime;
                lastDir = d;
            }
            outside = now;
        }
    }

    public void OnPointerUp(PointerEventData e)
    {
        knob.anchoredPosition = Vector2.zero;
        TouchControls.Move = Vector2.zero;
        outside = false;
    }

    void OnDisable()
    {
        TouchControls.Move = Vector2.zero;
        if (knob != null) knob.anchoredPosition = Vector2.zero;
    }
}
