using System.Collections;
using UnityEngine;
using Unity.Cinemachine;

/// <summary>
/// Efeitos de "sensação" globais: tremor de câmera (trauma) e hit-stop.
/// Se cria sozinho na primeira chamada — não precisa estar na cena.
///
/// Uso:
///   GameFeel.Shake(0.3f);      // 0..1 — soma trauma
///   GameFeel.HitStop(0.05f);   // congela o tempo por alguns ms
/// </summary>
public class GameFeel : MonoBehaviour
{
    private static GameFeel _instance;

    [SerializeField] private float maxOffset = 0.35f;
    [SerializeField] private float maxAngle = 1.5f;
    [SerializeField] private float traumaDecay = 1.8f;
    [SerializeField] private float frequency = 22f;

    private float _trauma;
    private bool _inHitStop;
    private const float HitStopScale = 0.03f;

    private static GameFeel Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("[GameFeel]");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<GameFeel>();
            }
            return _instance;
        }
    }

    /// <summary>True enquanto um hit-stop está ativo (o timeScale foi mexido por nós).</summary>
    public static bool InHitStop => _instance != null && _instance._inHitStop;

    // ─────────────────────────────────────────────
    // API
    // ─────────────────────────────────────────────

    private const string ShakePref = "opt_shake";

    /// <summary>Opção do jogador (acessibilidade): liga/desliga o tremor de tela.</summary>
    public static bool ShakeEnabled
    {
        get => PlayerPrefs.GetInt(ShakePref, 1) == 1;
        set => PlayerPrefs.SetInt(ShakePref, value ? 1 : 0);
    }

    public static void Shake(float amount)
    {
        if (!ShakeEnabled) return;
        Instance._trauma = Mathf.Clamp01(Instance._trauma + amount);
    }

    public static void HitStop(float duration)
    {
        if (duration <= 0f || Time.timeScale <= 0f) return;
        var gf = Instance;
        if (gf._inHitStop) return;
        gf.StartCoroutine(gf.HitStopRoutine(duration));
    }

    /// <summary>Cancela tremor e hit-stop (usado ao trocar de cena / pausar).</summary>
    public static void ResetAll()
    {
        if (_instance == null) return;
        _instance._trauma = 0f;
        if (_instance._inHitStop)
        {
            _instance.StopAllCoroutines();
            _instance._inHitStop = false;
            if (Mathf.Approximately(Time.timeScale, HitStopScale)) Time.timeScale = 1f;
        }
    }

    // ─────────────────────────────────────────────
    // LIFECYCLE
    // ─────────────────────────────────────────────

    void OnEnable()
    {
        CinemachineCore.CameraUpdatedEvent.AddListener(OnBrainUpdated);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(OnBrainUpdated);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
    {
        ResetAll();
    }

    void Update()
    {
        if (_trauma > 0f)
            _trauma = Mathf.MoveTowards(_trauma, 0f, traumaDecay * Time.unscaledDeltaTime);
    }

    void LateUpdate()
    {
        // Fallback para câmeras sem Cinemachine
        Camera cam = Camera.main;
        if (cam == null || cam.GetComponent<CinemachineBrain>() != null) return;
        ApplyShake(cam.transform);
    }

    private void OnBrainUpdated(CinemachineBrain brain)
    {
        if (brain == null) return;
        ApplyShake(brain.transform);
    }

    private void ApplyShake(Transform t)
    {
        if (_trauma <= 0.001f || Time.timeScale <= 0f) return;

        float shake = _trauma * _trauma;
        float time = Time.unscaledTime * frequency;

        float ox = (Mathf.PerlinNoise(time, 0.37f) - 0.5f) * 2f;
        float oy = (Mathf.PerlinNoise(0.71f, time) - 0.5f) * 2f;
        float oa = (Mathf.PerlinNoise(time, time * 0.5f) - 0.5f) * 2f;

        t.position += new Vector3(ox, oy, 0f) * maxOffset * shake;
        t.rotation *= Quaternion.Euler(0f, 0f, oa * maxAngle * shake);
    }

    private IEnumerator HitStopRoutine(float duration)
    {
        _inHitStop = true;
        float previous = Time.timeScale;
        Time.timeScale = HitStopScale;

        yield return new WaitForSecondsRealtime(duration);

        // Só restaura se ninguém mexeu no timeScale enquanto isso (ex.: pause)
        if (Mathf.Approximately(Time.timeScale, HitStopScale))
            Time.timeScale = previous;

        _inHitStop = false;
    }
}
