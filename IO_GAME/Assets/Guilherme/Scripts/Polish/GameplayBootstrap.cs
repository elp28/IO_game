using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Liga as camadas de polimento automaticamente — nada precisa ser arrastado no Inspector:
///  • cena com GameManager → UI extra de jogo (GameplayUI + HudSkin + ambiente)
///  • cena com MainMenuManager → visual do menu (MenuSkin)
/// Também aplica as configurações de celular (60 FPS, paisagem, tela sempre ligada).
/// </summary>
public static class GameplayBootstrap
{
    private static bool _firstScene = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        _firstScene = true;
        ConfigureMobile();

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void ConfigureMobile()
    {
        // Android/iOS rodam a 30 FPS por padrão — 60 deixa tudo muito mais fluido
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;

        // Tela não apaga no meio da partida
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        // O jogo é em paisagem: gira entre as duas paisagens, nunca retrato
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        if (Application.isMobilePlatform) Screen.orientation = ScreenOrientation.AutoRotation;

        // Joystick + botão de ataque ao mesmo tempo
        Input.multiTouchEnabled = true;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Segurança: nenhuma cena deve começar pausada/congelada
        Time.timeScale = 1f;
        AudioListener.pause = false;

        Sfx.Warmup();

        bool isGame = Object.FindFirstObjectByType<GameManager>() != null;
        bool isMenu = !isGame && Object.FindFirstObjectByType<MainMenuManager>(FindObjectsInactive.Include) != null;

        // Abertura do app: a água "escoa" revelando a primeira tela
        if (_firstScene)
        {
            _firstScene = false;
            if (isMenu || isGame) PixelTransition.RevealFromCovered();
        }

        if (isMenu)
        {
            if (Object.FindFirstObjectByType<MenuSkin>() == null)
                new GameObject("[MenuSkin]").AddComponent<MenuSkin>();
            return;
        }

        if (!isGame) return;
        if (Object.FindFirstObjectByType<GameplayUI>() != null) return;

        new GameObject("[GameplayPolish]").AddComponent<GameplayUI>();
    }
}
