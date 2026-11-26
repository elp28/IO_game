using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Liga as camadas de polimento automaticamente em qualquer cena que tenha
/// um GameManager (cena de jogo). Nada precisa ser arrastado no Inspector.
/// </summary>
public static class GameplayBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Segurança: nenhuma cena deve começar pausada/congelada
        Time.timeScale = 1f;
        AudioListener.pause = false;

        Sfx.Warmup();

        if (Object.FindFirstObjectByType<GameManager>() == null) return;
        if (Object.FindFirstObjectByType<GameplayUI>() != null) return;

        var go = new GameObject("[GameplayPolish]");
        go.AddComponent<GameplayUI>();
    }
}
