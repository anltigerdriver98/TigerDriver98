using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public int index;

    Image img;
    Color baseColor;

    void Start()
    {
        img = GetComponent<Image>();
        if (img != null) baseColor = img.color;
    }

    public void OnPointerDown(PointerEventData e)
    {
        TouchControls.Press(index);
        transform.localScale = Vector3.one * 0.9f;
        if (img != null) img.color = new Color(baseColor.r, baseColor.g, baseColor.b, 0.95f);
    }

    public void OnPointerUp(PointerEventData e)
    {
        transform.localScale = Vector3.one;
        if (img != null) img.color = baseColor;
    }
}
