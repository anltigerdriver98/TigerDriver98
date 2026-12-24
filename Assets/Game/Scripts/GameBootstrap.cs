using UnityEngine;

// Tự khởi động trận đấu khi bấm Play ở bất kỳ scene nào.
public static class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (MatchManager.Instance != null) return;
        new GameObject("MatchManager").AddComponent<MatchManager>();
    }
}
