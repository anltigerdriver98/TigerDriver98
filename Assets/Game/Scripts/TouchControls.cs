using UnityEngine;

// Cần điều khiển ảo + 4 nút G / S / P / T cho điện thoại.
public static class TouchControls
{
    public static Vector2 Move;
    static readonly bool[] pressed = new bool[4];
    static bool flicked;
    static Vector2 flickDir;

    public static void Press(int i) { pressed[i] = true; }

    public static bool Consume(int i)
    {
        bool b = pressed[i];
        pressed[i] = false;
        return b;
    }

    // Kéo cần điều khiển nhanh 2 lần cùng hướng = bấm đúp mũi tên
    public static void Flick(Vector2 dir) { flicked = true; flickDir = dir; }

    public static bool ConsumeDoubleFlick(out Vector2 dir)
    {
        dir = flickDir;
        bool b = flicked;
        flicked = false;
        return b;
    }

    public static GameObject Build(RectTransform canvas)
    {
        var root = UIFactory.MakeRect("TouchControls", canvas, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        UIFactory.Stretch(root);
        var circle = Gfx.Circle();

        var joyBase = UIFactory.MakeImage("Joystick", root, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(260f, 260f), new Vector2(320f, 320f), new Color(1f, 1f, 1f, 0.15f), circle);
        var knob = UIFactory.MakeImage("Knob", joyBase.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 140f), new Color(1f, 1f, 1f, 0.45f), circle);
        knob.raycastTarget = false;
        var joy = joyBase.gameObject.AddComponent<VirtualJoystick>();
        joy.knob = knob.rectTransform;
        joy.radius = 120f;

        MakeButton(root, "S", 0, new Vector2(-170f, 150f), new Color(0.2f, 0.45f, 0.95f));
        MakeButton(root, "A", 1, new Vector2(-370f, 150f), new Color(0.9f, 0.2f, 0.2f));
        MakeButton(root, "Z", 2, new Vector2(-270f, 330f), new Color(0.2f, 0.65f, 0.3f));
        MakeButton(root, "X", 3, new Vector2(-470f, 330f), new Color(0.95f, 0.6f, 0.1f));
        return root.gameObject;
    }

    static void MakeButton(RectTransform root, string label, int index, Vector2 pos, Color color)
    {
        color.a = 0.6f;
        var img = UIFactory.MakeImage("Btn_" + index, root, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), pos, new Vector2(170f, 170f), color, Gfx.Circle());
        UIFactory.MakeText(img.transform, label, 56, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170f, 170f), Color.white);
        var b = img.gameObject.AddComponent<TouchButton>();
        b.index = index;
    }
}
