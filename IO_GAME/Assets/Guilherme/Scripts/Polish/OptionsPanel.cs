using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// Painel de Opções do EcoDeep (menu principal e pausa):
/// volume geral, música, efeitos e tremor de tela. Tudo salvo em PlayerPrefs.
/// Funciona com o jogo pausado (timeScale = 0) e em telas de toque.
///
///   OptionsPanel.Open(onClosed);
/// </summary>
public class OptionsPanel : MonoBehaviour
{
    private static OptionsPanel _instance;

    private CanvasGroup _group;
    private RectTransform _card;
    private Action _onClosed;
    private TextMeshProUGUI _shakeLabel;
    private Button _shakeButton;

    private int _closedFrame = -1;

    /// <summary>Aberto (ou fechado neste mesmo frame — evita que o Esc feche duas coisas de uma vez).</summary>
    public static bool IsOpen => _instance != null && (_instance._closedFrame == Time.frameCount ||
                                 (_instance.gameObject.activeInHierarchy && _instance._group.blocksRaycasts));

    public static void Open(Action onClosed = null)
    {
        if (_instance == null) Build();
        _instance.Show(onClosed);
    }

    public static void Close()
    {
        if (_instance != null) _instance.Hide();
    }

    // ─────────────────────────────────────────────
    // CONSTRUÇÃO
    // ─────────────────────────────────────────────

    private static void Build()
    {
        Canvas canvas = UITheme.CreateOverlayCanvas("EcoDeep_Options", 400);
        RectTransform safe = SafeAreaFitter.Create(canvas.transform);

        _instance = canvas.gameObject.AddComponent<OptionsPanel>();
        OptionsPanel p = _instance;

        p._group = canvas.gameObject.AddComponent<CanvasGroup>();

        // fundo escurecido — toque fora fecha
        RectTransform dimRT = UITheme.Rect("Dim", canvas.transform);
        dimRT.SetAsFirstSibling();
        UITheme.Stretch(dimRT);
        var dim = dimRT.gameObject.AddComponent<Image>();
        Color ink = UITheme.Ink;
        dim.color = new Color(ink.r, ink.g, ink.b, 0.8f);
        var dimBtn = dimRT.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(p.Hide);

        Image card = UITheme.Panel("Card", safe, UITheme.Skin.Navy);
        p._card = card.rectTransform;
        FitInParent.Add(p._card);
        UITheme.Place(p._card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 920));

        TextMeshProUGUI title = UITheme.Text("Title", p._card,
            $"OPÇ<color={UITheme.Hex(UITheme.Mint)}>ÕES</color>", 96, UITheme.Orange);
        UITheme.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -28), new Vector2(760, 120));

        // barrinhas do logo
        for (int i = 0; i < 2; i++)
        {
            RectTransform bar = UITheme.Panel(i == 0 ? "BarL" : "BarR", p._card, UITheme.Skin.Mint).rectTransform;
            UITheme.Place(bar, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(i == 0 ? -150 : 150, -160), new Vector2(150, 35));
        }

        float y = -230f;
        AddSlider(p._card, "VOLUME GERAL", GameAudioSettings.Master, GameAudioSettings.SetMaster, ref y);
        AddSlider(p._card, "MÚSICA", GameAudioSettings.Music, GameAudioSettings.SetMusic, ref y);
        AddSlider(p._card, "EFEITOS", GameAudioSettings.Effects, v =>
        {
            GameAudioSettings.SetEffects(v);
        }, ref y, previewSfx: true);

        // tremor de tela (acessibilidade)
        p._shakeButton = UITheme.Button("Shake", p._card, "", UITheme.Skin.Dark, p.ToggleShake, 40);
        UITheme.Place((RectTransform)p._shakeButton.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, y - 10), new Vector2(620, 95));
        p._shakeLabel = UITheme.Text("Label", p._shakeButton.transform, "", 40, UITheme.Cream);
        UITheme.Stretch(p._shakeLabel.rectTransform);
        p._shakeLabel.rectTransform.offsetMin = new Vector2(16, UITheme.PixelSize * 3);
        p._shakeLabel.rectTransform.offsetMax = new Vector2(-16, -UITheme.PixelSize);
        p.RefreshShake();

        Button back = UITheme.Button("Back", p._card, "VOLTAR", UITheme.Skin.Orange, p.Hide, 52);
        UITheme.Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(460, 115));

        canvas.gameObject.SetActive(false);
    }

    private static void AddSlider(RectTransform parent, string label, float value, Action<float> onChange,
                                  ref float y, bool previewSfx = false)
    {
        TextMeshProUGUI l = UITheme.Text("Label_" + label, parent, label, 42, UITheme.Cream, TextAlignmentOptions.Left);
        UITheme.Place(l.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(620, 50));

        TextMeshProUGUI pct = UITheme.Text("Value", parent, "", 42, UITheme.Mint, TextAlignmentOptions.Right);
        UITheme.Place(pct.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(620, 50));

        Slider s = UITheme.PixelSlider("Slider_" + label, parent, value);
        UITheme.Place((RectTransform)s.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, y - 58), new Vector2(620, 56));

        void UpdateText(float v) => pct.text = Mathf.RoundToInt(v * 100f) + "%";
        UpdateText(value);

        float lastPreview = 0f;
        s.onValueChanged.AddListener(v =>
        {
            onChange(v);
            UpdateText(v);
            if (previewSfx && Time.unscaledTime - lastPreview > 0.12f)
            {
                lastPreview = Time.unscaledTime;
                Sfx.Play(SfxType.Pickup, 0.8f, 0.8f + v * 0.6f, ignorePause: true);
            }
        });

        y -= 140f;
    }

    // ─────────────────────────────────────────────
    // ABRIR / FECHAR
    // ─────────────────────────────────────────────

    private void Show(Action onClosed)
    {
        _onClosed = onClosed;
        gameObject.SetActive(true);
        RefreshShake();

        _group.DOKill();
        _card.DOKill();
        _group.alpha = 0f;
        _group.blocksRaycasts = true;
        _group.interactable = true;
        _group.DOFade(1f, 0.15f).SetUpdate(true);
        _card.anchoredPosition = new Vector2(0, 140);
        _card.DOAnchorPosY(0f, 0.4f).SetEase(Ease.OutBack).SetUpdate(true);

        Sfx.Play(SfxType.UIOpen, ignorePause: true);
    }

    private void Hide()
    {
        if (!gameObject.activeSelf || !_group.blocksRaycasts) return;

        PlayerPrefs.Save();
        _closedFrame = Time.frameCount;
        _group.blocksRaycasts = false;
        _group.interactable = false;
        _group.DOKill();
        _card.DOKill();
        _card.DOAnchorPosY(-60f, 0.15f).SetEase(Ease.InQuad).SetUpdate(true);
        _group.DOFade(0f, 0.15f).SetUpdate(true).OnComplete(() =>
        {
            gameObject.SetActive(false);
            var cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        });
    }

    void Update()
    {
        // Botão "voltar" do Android / Esc
        if (_group.blocksRaycasts && Input.GetKeyDown(KeyCode.Escape)) Hide();
    }

    private void ToggleShake()
    {
        GameFeel.ShakeEnabled = !GameFeel.ShakeEnabled;
        RefreshShake();
        if (GameFeel.ShakeEnabled) GameFeel.Shake(0.3f);
    }

    private void RefreshShake()
    {
        if (_shakeLabel == null) return;
        bool on = GameFeel.ShakeEnabled;
        _shakeLabel.text = on
            ? $"TREMOR DA TELA: <color={UITheme.Hex(UITheme.Mint)}>LIGADO</color>"
            : $"TREMOR DA TELA: <color={UITheme.Hex(UITheme.Red)}>DESLIGADO</color>";
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }
}
