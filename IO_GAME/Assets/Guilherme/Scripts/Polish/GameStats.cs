using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Números da partida atual, mostrados na tela de fim de jogo.</summary>
public static class GameStats
{
    public static int TrashCollected;
    public static int TrashRecycled;
    public static int EnemiesDefeated;
    public static int UpgradesBought;
    private static float _startTime;

    public static float ElapsedSeconds => Time.time - _startTime;

    public static string ElapsedText
    {
        get
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(ElapsedSeconds));
            return $"{s / 60:00}:{s % 60:00}";
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene s, LoadSceneMode m) => Reset();

    public static void Reset()
    {
        TrashCollected = TrashRecycled = EnemiesDefeated = UpgradesBought = 0;
        _startTime = Time.time;
    }
}
