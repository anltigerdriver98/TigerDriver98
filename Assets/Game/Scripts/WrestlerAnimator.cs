using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Phát hoạt ảnh cho nhân vật 3D (không cần Animator Controller), chuyển mượt giữa các động tác.
public class WrestlerAnimator : MonoBehaviour
{
    public const string Idle = "Idle_Loop", Jog = "Jog_Fwd_Loop", Jab = "Punch_Jab", Cross = "Punch_Cross",
        HitHead = "Hit_Head", HitChest = "Hit_Chest", Fall = "Death01", Push = "Push_Loop", Lift = "PickUp_Table",
        Air = "Jump_Loop", Kneel = "Fixing_Kneeling", Dance = "Dance_Loop", Crouch = "Crouch_Idle_Loop",
        Hook = "Melee_Hook", GetUp = "LayToIdle", Whip = "OverhandThrow", FoldArms = "Idle_FoldArms_Loop", Yes = "Yes", Knockback = "Hit_Knockback",
        Walk = "Walk_Loop", Climb = "ClimbUp_1m";

    static readonly string[] Needed = { Idle, Jog, Jab, Cross, HitHead, HitChest, Fall, Push, Lift, Air, Kneel, Dance, Crouch, Hook, GetUp, Whip, FoldArms, Yes, Knockback, Walk, Climb };

    static Dictionary<string, AnimationClip> clips;
    static int graphCounter;

    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    readonly Dictionary<string, int> index = new Dictionary<string, int>();
    readonly List<AnimationClipPlayable> playables = new List<AnimationClipPlayable>();
    readonly List<float> lengths = new List<float>();
    int current = -1;
    public float fadeSpeed = 10f;

    public string Current { get; private set; } = "";

    public static bool Available
    {
        get
        {
            LoadClips();
            return clips.ContainsKey(Idle);
        }
    }

    static void LoadClips()
    {
        if (clips != null) return;
        clips = new Dictionary<string, AnimationClip>();
        foreach (var c in Resources.LoadAll<AnimationClip>("Animations"))
        {
            if (c == null || c.name.StartsWith("__preview__")) continue;
            string n = c.name;
            int bar = n.LastIndexOf('|');
            if (bar >= 0) n = n.Substring(bar + 1);
            if (!clips.ContainsKey(n)) clips[n] = c;
        }
    }

    public static bool Has(string name)
    {
        LoadClips();
        return clips.ContainsKey(name);
    }

    public static float Length(string name)
    {
        LoadClips();
        return clips.TryGetValue(name, out var c) ? c.length : 1f;
    }

    public void Setup(Animator animator)
    {
        LoadClips();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        graph = PlayableGraph.Create("Wrestler_" + (++graphCounter));
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        var output = AnimationPlayableOutput.Create(graph, "Anim", animator);

        var list = new List<AnimationClip>();
        foreach (var n in Needed)
            if (clips.TryGetValue(n, out var c)) { index[n] = list.Count; list.Add(c); }

        mixer = AnimationMixerPlayable.Create(graph, list.Count);
        for (int i = 0; i < list.Count; i++)
        {
            var cp = AnimationClipPlayable.Create(graph, list[i]);
            cp.SetApplyFootIK(true);
            graph.Connect(cp, 0, mixer, i);
            mixer.SetInputWeight(i, 0f);
            playables.Add(cp);
            lengths.Add(list[i].length);
        }
        output.SetSourcePlayable(mixer);
        Play(Idle);
        if (current >= 0) mixer.SetInputWeight(current, 1f);
        graph.Play();
    }

    // Phát một động tác. restart: chơi lại từ đầu. startAt: vị trí bắt đầu (0-1). speed âm = phát ngược.
    public void Play(string name, bool restart = false, float speed = 1f, float startAt = 0f)
    {
        if (!graph.IsValid()) return;
        if (!index.TryGetValue(name, out int i))
        {
            if (!index.TryGetValue(Idle, out i)) return;
            name = Idle;
        }
        var p = playables[i];
        if (i != current || restart)
        {
            p.SetTime(startAt * lengths[i]);
            current = i;
            Current = name;
        }
        p.SetSpeed(speed);
    }

    // Chuyển ngay sang động tác hiện tại, không pha trộn (dùng khi vừa rơi xuống sàn)
    public void SnapToCurrent()
    {
        if (!graph.IsValid() || current < 0) return;
        int n = mixer.GetInputCount();
        for (int i = 0; i < n; i++) mixer.SetInputWeight(i, i == current ? 1f : 0f);
    }

    void Update()
    {
        if (!graph.IsValid() || current < 0) return;
        float dt = Time.deltaTime;
        // phát ngược (đi lùi): quấn thời gian về cuối clip khi < 0
        var cp = playables[current];
        if (cp.GetSpeed() < 0 && cp.GetTime() < 0) cp.SetTime(cp.GetTime() + lengths[current]);
        float sum = 0f;
        int n = mixer.GetInputCount();
        for (int i = 0; i < n; i++)
        {
            float w = mixer.GetInputWeight(i);
            w = Mathf.MoveTowards(w, i == current ? 1f : 0f, dt * fadeSpeed);
            mixer.SetInputWeight(i, w);
            sum += w;
        }
        if (sum > 0.0001f && Mathf.Abs(sum - 1f) > 0.001f)
            for (int i = 0; i < n; i++) mixer.SetInputWeight(i, mixer.GetInputWeight(i) / sum);
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }
}
