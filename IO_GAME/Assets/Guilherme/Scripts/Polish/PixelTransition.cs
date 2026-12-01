using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Transição de cena do EcoDeep: a tela "inunda" de baixo pra cima com água
/// funda em pixel art (onda, espuma e bolhas), carrega a cena e depois a água
/// "escoa" revelando o jogo. Usa tempo real — funciona com o jogo pausado.
///
///   PixelTransition.LoadScene(1);
///   PixelTransition.Cover(() => painel.SetActive(true));   // sem trocar de cena
/// </summary>
public class PixelTransition : MonoBehaviour
{
    private static PixelTransition _instance;

    // resolução "de arte" (cada texel vira um pixelzão na tela)
    private const int W = 96;
    private const int H = 54;
    private const float CoverTime = 0.55f;
    private const float RevealTime = 0.6f;

    private static readonly string[] Tips =
    {
        "Dica: recicle o lixo nas estações para comprar melhorias",
        "Dica: fique perto da estação para recarregar oxigênio",
        "Dica: o ímã do traje puxa o lixo que estiver perto",
        "Dica: o Pulso acerta todos os inimigos em volta",
        "Dica: o Laser atravessa vários inimigos em linha",
        "Dica: áreas limpas ativam novas estações",
    };

    private Canvas _canvas;
    private RawImage _image;
    private Texture2D _tex;
    private Color32[] _px;
    private TextMeshProUGUI _tip;
    private CanvasGroup _tipGroup;
    private bool _busy;
    private float _level;       // 0 = vazio, 1 = tela coberta
    private bool _rising;       // direção da animação (pra onda/espuma)

    private struct Bubble { public float x, y, speed; }
    private readonly Bubble[] _bubbles = new Bubble[18];

    public static bool IsBusy => _instance != null && _instance._busy;

    private static PixelTransition Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("[PixelTransition]");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<PixelTransition>();
                _instance.Build();
            }
            return _instance;
        }
    }

    // ─────────────────────────────────────────────
    // API
    // ─────────────────────────────────────────────

    public static void LoadScene(int buildIndex)
    {
        if (buildIndex < 0 || buildIndex >= SceneManager.sceneCountInBuildSettings) buildIndex = 0;
        if (IsBusy) return;
        Instance.StartCoroutine(Instance.LoadRoutine(() => SceneManager.LoadSceneAsync(buildIndex)));
    }

    public static void LoadScene(string sceneName)
    {
        if (IsBusy) return;
        Instance.StartCoroutine(Instance.LoadRoutine(() => SceneManager.LoadSceneAsync(sceneName)));
    }

    /// <summary>Cobre a tela, executa a ação no meio e revela de novo.</summary>
    public static void Cover(Action midpoint, float hold = 0.1f)
    {
        if (IsBusy) { midpoint?.Invoke(); return; }
        Instance.StartCoroutine(Instance.CoverRoutine(midpoint, hold));
    }

    /// <summary>Começa com a tela coberta e escoa (abertura do jogo).</summary>
    public static void RevealFromCovered()
    {
        if (IsBusy) return;
        Instance.StartCoroutine(Instance.RevealOnly());
    }

    // ─────────────────────────────────────────────
    // ROTINAS
    // ─────────────────────────────────────────────

    private IEnumerator LoadRoutine(Func<AsyncOperation> load)
    {
        _busy = true;
        _canvas.enabled = true;
        Sfx.Play(SfxType.Spawn, 0.5f, 0.8f, ignorePause: true);

        yield return Animate(0f, 1f, CoverTime, rising: true);

        ShowTip(true);
        Time.timeScale = 1f;
        AudioListener.pause = false;

        float shownAt = Time.unscaledTime;
        AsyncOperation op = load();
        if (op != null)
            while (!op.isDone) { DrawFrame(); yield return null; }

        // segura a dica um instante pra dar tempo de ler (mesmo se carregou rápido)
        while (Time.unscaledTime - shownAt < 0.7f) { DrawFrame(); yield return null; }
        yield return null; // um frame pra cena nova montar o layout

        ShowTip(false);
        yield return Animate(1f, 0f, RevealTime, rising: false);
        _canvas.enabled = false;
        _busy = false;
    }

    private IEnumerator CoverRoutine(Action midpoint, float hold)
    {
        _busy = true;
        _canvas.enabled = true;
        yield return Animate(0f, 1f, CoverTime * 0.8f, rising: true);
        try { midpoint?.Invoke(); }
        catch (Exception e) { Debug.LogException(e); }
        float t = 0f;
        while (t < hold) { t += Time.unscaledDeltaTime; DrawFrame(); yield return null; }
        yield return Animate(1f, 0f, RevealTime * 0.8f, rising: false);
        _canvas.enabled = false;
        _busy = false;
    }

    private IEnumerator RevealOnly()
    {
        _busy = true;
        _canvas.enabled = true;
        _level = 1f;
        DrawFrame();
        yield return null;
        yield return Animate(1f, 0f, RevealTime * 1.2f, rising: false);
        _canvas.enabled = false;
        _busy = false;
    }

    private IEnumerator Animate(float from, float to, float duration, bool rising)
    {
        _rising = rising;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            // ease in-out "em degraus" de 1/12 (movimento com cara de pixel art)
            float e = k * k * (3f - 2f * k);
            _level = Mathf.Lerp(from, to, e);
            DrawFrame();
            yield return null;
        }
        _level = to;
        DrawFrame();
    }

    // ─────────────────────────────────────────────
    // DESENHO
    // ─────────────────────────────────────────────

    private void Build()
    {
        _canvas = UITheme.CreateOverlayCanvas("PixelTransitionCanvas", 1000, transform);
        _canvas.GetComponent<GraphicRaycaster>().enabled = true; // bloqueia toques durante a transição

        _tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "EcoDeep_Transition"
        };
        _px = new Color32[W * H];

        RectTransform rt = UITheme.Rect("Water", _canvas.transform);
        UITheme.Stretch(rt);
        _image = rt.gameObject.AddComponent<RawImage>();
        _image.texture = _tex;
        _image.raycastTarget = true;

        _tip = UITheme.Text("Tip", _canvas.transform, "", 40, UITheme.Sky);
        UITheme.Place(_tip.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1600, 60));
        _tipGroup = _tip.gameObject.AddComponent<CanvasGroup>();
        _tipGroup.alpha = 0f;

        for (int i = 0; i < _bubbles.Length; i++) ResetBubble(ref _bubbles[i], true);

        _canvas.enabled = false;
    }

    private void ShowTip(bool show)
    {
        if (show)
        {
            _tip.text = $"<color={UITheme.Hex(UITheme.Orange)}>MERGULHANDO...</color>\n<size=80%>{Tips[UnityEngine.Random.Range(0, Tips.Length)]}</size>";
            _tip.textWrappingMode = TextWrappingModes.Normal;
            _tip.rectTransform.sizeDelta = new Vector2(1500, 180);
        }
        _tipGroup.alpha = show ? 1f : 0f;
    }

    private void ResetBubble(ref Bubble b, bool anywhere)
    {
        b.x = UnityEngine.Random.Range(0f, W);
        b.y = anywhere ? UnityEngine.Random.Range(0f, H) : -1f;
        b.speed = UnityEngine.Random.Range(14f, 30f);
    }

    private void DrawFrame()
    {
        Color32 deep = UITheme.NavyDark;
        Color32 mid = UITheme.Navy;
        Color32 foam = UITheme.Mint;
        Color32 foamLt = UITheme.MintLt;
        Color32 clear = new Color32(0, 0, 0, 0);
        Color32 bubble = new Color32(150, 214, 236, 255);

        float time = Time.unscaledTime;
        // altura da água em texels (com margem pra onda sair toda da tela)
        float surface = Mathf.Lerp(-6f, H + 6f, _level);

        for (int x = 0; x < W; x++)
        {
            // duas ondas sobrepostas, quantizadas em texels
            float wave = Mathf.Sin(x * 0.22f + time * 6f) * 1.6f + Mathf.Sin(x * 0.07f - time * 3f) * 1.4f;
            int top = Mathf.RoundToInt(surface + wave);

            for (int y = 0; y < H; y++)
            {
                Color32 c;
                if (y > top) c = clear;
                else if (y == top) c = foamLt;
                else if (y == top - 1) c = foam;
                else
                {
                    // faixas de profundidade com pontilhado (dither 2x2) entre elas
                    int depth = top - y;
                    bool checker = ((x + y) & 1) == 0;
                    if (depth < 4) c = checker ? mid : deep;
                    else if (depth < 6) c = checker ? deep : mid;
                    else c = deep;
                }
                _px[y * W + x] = c;
            }
        }

        // bolhas subindo dentro da água
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        for (int i = 0; i < _bubbles.Length; i++)
        {
            ref Bubble b = ref _bubbles[i];
            b.y += b.speed * dt;
            b.x += Mathf.Sin(time * 3f + i) * 0.05f;
            int bx = Mathf.Clamp(Mathf.RoundToInt(b.x), 0, W - 1);
            int by = Mathf.RoundToInt(b.y);
            if (by >= H) { ResetBubble(ref b, false); continue; }
            if (by < 0) continue;
            int idx = by * W + bx;
            if (_px[idx].a > 0 && !_px[idx].Equals(foam) && !_px[idx].Equals(foamLt))
                _px[idx] = bubble;
        }

        _tex.SetPixels32(_px);
        _tex.Apply(false);
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
        if (_tex != null) Destroy(_tex);
    }
}
