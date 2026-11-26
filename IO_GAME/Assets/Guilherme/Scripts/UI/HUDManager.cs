using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

public class HUDManager : MonoBehaviour
{
    [Header("Referências do Player")]
    [SerializeField] private PlayerLife playerLife;
    [SerializeField] private PlayerCollect playerCollect;

    [Header("Barra de Vida")]
    [SerializeField] private Image lifeBarFill;
    [SerializeField] private float lifeAnimDuration = 0.3f;

    [Header("Barra de Oxigênio")]
    [SerializeField] private Image oxyBarFill;

    [Header("Mochila")]
    [SerializeField] private TextMeshProUGUI bagText;

    [Header("Estação")]
    [SerializeField] Button butStation;
    [SerializeField] GameObject panelStation;

    [Header("Textos Recursos")]
    [SerializeField] TextMeshProUGUI glassText;
    [SerializeField] TextMeshProUGUI metalText;
    [SerializeField] TextMeshProUGUI plasticText;

    private readonly Color oxyColorFull     = new Color(0.25f, 0.65f, 1f);
    private readonly Color colorFull        = new Color(0.2f, 0.85f, 0.4f);
    private readonly Color oxyColorMid      = new Color(0.45f, 0.45f, 0.95f);
    private readonly Color colorMid         = new Color(1f,   0.72f, 0.1f);
    private readonly Color oxyColorCritical = new Color(0.95f, 0.2f, 0.35f);
    private readonly Color colorCritical    = new Color(0.95f, 0.22f, 0.22f);

    private int lastBagTotal = -1;
    private int lastBagMax   = -1;

    private float _lifeShown = 1f;
    private float _oxyShown = 1f;
    private bool _lifeCritical, _oxyCritical;
    private Vector3 _lifeBaseScale = Vector3.one, _oxyBaseScale = Vector3.one;
    private Tween _lifePulse, _oxyPulse;

    private int _lastGlass = -1, _lastPlastic = -1, _lastMetal = -1;
    private float _stationBaseAlpha = 1f;

    // Estação atual onde o player está
    private ShopStation _currentStation;

    void Start()
    {
        RefreshBag();

        if (lifeBarFill != null) _lifeBaseScale = lifeBarFill.rectTransform.localScale;
        if (oxyBarFill != null)  _oxyBaseScale  = oxyBarFill.rectTransform.localScale;

        if (butStation != null)
        {
            Image img = butStation.GetComponent<Image>();
            if (img != null) _stationBaseAlpha = img.color.a;
            ActiveButtonStation(false);
        }
        if (panelStation != null) panelStation.SetActive(false);
    }

    void OnDestroy()
    {
        _lifePulse?.Kill();
        _oxyPulse?.Kill();
    }

    void Update()
    {
        RefreshLife();
        RefreshBag();
        RefreshOxygen();
    }

    // ─────────────────────────────────────────────
    // BARRAS (suavizadas sem criar tween por frame)
    // ─────────────────────────────────────────────

    void RefreshLife()
    {
        if (playerLife == null || lifeBarFill == null) return;

        float target = playerLife.LifePercent;
        _lifeShown = Mathf.Lerp(_lifeShown, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Max(0.01f, lifeAnimDuration * 0.35f)));
        if (Mathf.Abs(_lifeShown - target) < 0.001f) _lifeShown = target;
        lifeBarFill.fillAmount = _lifeShown;

        Color targetColor = target > 0.6f ? colorFull : target > 0.3f ? colorMid : colorCritical;
        lifeBarFill.color = Color.Lerp(lifeBarFill.color, targetColor, Time.unscaledDeltaTime * 8f);

        SetCritical(ref _lifeCritical, ref _lifePulse, lifeBarFill.rectTransform, _lifeBaseScale, target <= 0.3f && target > 0f);
    }

    void RefreshOxygen()
    {
        if (playerLife == null || oxyBarFill == null) return;

        float target = playerLife.oxygenPercent;
        _oxyShown = Mathf.Lerp(_oxyShown, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.06f));
        oxyBarFill.fillAmount = _oxyShown;

        Color targetColor = target > 0.6f ? oxyColorFull : target > 0.3f ? oxyColorMid : oxyColorCritical;
        oxyBarFill.color = Color.Lerp(oxyBarFill.color, targetColor, Time.unscaledDeltaTime * 8f);

        SetCritical(ref _oxyCritical, ref _oxyPulse, oxyBarFill.rectTransform, _oxyBaseScale, target <= 0.3f && target > 0f);
    }

    /// <summary>Liga/desliga um único "pulso" em loop — nunca empilha tweens.</summary>
    private void SetCritical(ref bool state, ref Tween pulse, RectTransform rt, Vector3 baseScale, bool critical)
    {
        if (critical == state) return;
        state = critical;

        pulse?.Kill();
        rt.localScale = baseScale;

        if (critical)
        {
            pulse = rt.DOScale(new Vector3(baseScale.x * 1.04f, baseScale.y * 1.18f, baseScale.z), 0.35f)
                      .SetEase(Ease.InOutSine)
                      .SetLoops(-1, LoopType.Yoyo)
                      .SetLink(rt.gameObject);
        }
        else
        {
            pulse = null;
        }
    }

    // ─────────────────────────────────────────────
    // MOCHILA
    // ─────────────────────────────────────────────

    void RefreshBag()
    {
        if (playerCollect == null || bagText == null) return;

        int current = playerCollect.CurrentTotal;
        int max     = playerCollect.MaxCapacity;

        if (current == lastBagTotal && max == lastBagMax) return;
        bool grew = current > lastBagTotal && lastBagTotal >= 0;
        lastBagTotal = current;
        lastBagMax   = max;

        bagText.text = $"{current}/{max}";
        bagText.color = (current >= max) ? new Color(1f, 0.55f, 0.1f) : Color.white;
        if (grew || current >= max) DoAnimText(bagText);
    }

    /// <summary>Chacoalha o contador da mochila (ex.: tentou pegar com ela cheia).</summary>
    public void PunchBag()
    {
        if (bagText == null) return;
        DoAnimText(bagText);
        bagText.rectTransform.DOShakeAnchorPos(0.3f, new Vector2(8f, 0f), 20, 0f).SetLink(bagText.gameObject);
    }

    // ─────────────────────────────────────────────
    // ESTAÇÃO
    // ─────────────────────────────────────────────

    public void ActiveButtonStation(bool isInStation)
    {
        if (butStation == null) return;

        butStation.interactable = isInStation;

        Image img = butStation.GetComponent<Image>();
        if (img != null)
        {
            Color color = img.color;
            color.a = isInStation ? _stationBaseAlpha : _stationBaseAlpha * 0.35f;
            img.DOKill();
            img.DOColor(color, 0.2f).SetLink(img.gameObject);
        }

        RectTransform rt = (RectTransform)butStation.transform;
        rt.DOKill(true);
        if (isInStation)
        {
            Sfx.Play(SfxType.UIOpen, 0.6f);
            rt.DOPunchScale(Vector3.one * 0.25f, 0.35f, 8).SetLink(rt.gameObject);
        }
        else if (panelStation != null && panelStation.activeSelf)
        {
            ActivePanelStation(false);
        }
    }

    public void ActivePanelStation(bool onStation)
    {
        if (panelStation == null) return;

        if (onStation)
        {
            panelStation.SetActive(true);

            panelStation.transform.DOKill();
            panelStation.transform.localScale = Vector3.zero;

            panelStation.transform.DOScale(Vector3.one, 0.3f)
                .SetEase(Ease.OutBack)
                .SetLink(panelStation);
            Sfx.Play(SfxType.UIOpen);
        }
        else
        {
            panelStation.transform.DOKill();

            panelStation.transform.DOScale(Vector3.zero, 0.2f)
                .SetEase(Ease.InBack)
                .SetLink(panelStation)
                .OnComplete(() => panelStation.SetActive(false));
        }
    }

    // ─────────────────────────────────────────────
    // RECURSOS
    // ─────────────────────────────────────────────

    public void UpdateResources(int Glass, int Plastic, int Metal)
    {
        SetResource(glassText,   "Vidro",    Glass,   ref _lastGlass);
        SetResource(metalText,   "Metal",    Metal,   ref _lastMetal);
        SetResource(plasticText, "Plástico", Plastic, ref _lastPlastic);
    }

    private void SetResource(TextMeshProUGUI text, string label, int value, ref int last)
    {
        if (text == null) return;
        text.text = $"{label}: {value}";

        if (last >= 0 && value != last)
        {
            DoAnimText(text);
            Color flash = value > last ? new Color(0.5f, 1f, 0.7f) : new Color(1f, 0.6f, 0.5f);
            text.DOKill();
            text.color = flash;
            text.DOColor(Color.white, 0.4f).SetLink(text.gameObject);
        }
        last = value;
    }

    /// <summary>
    /// Chamado pelo PlayerCollect quando entra no trigger de uma estação.
    /// </summary>
    public void SetCurrentStation(ShopStation station)
    {
        _currentStation = station;
    }

    /// <summary>
    /// Chamado pelo PlayerCollect quando sai do trigger da estação.
    /// </summary>
    public void ClearCurrentStation()
    {
        _currentStation = null;
    }

    public void OpenShop()
    {
        if (_currentStation == null)
        {
            GameplayUI.Toast("Vá até uma estação de reciclagem", UITheme.Warn);
            Sfx.Play(SfxType.Deny);
            return;
        }

        if (ShopCanvasController.instance != null)
            ShopCanvasController.instance.OpenShop(_currentStation);
    }

    void DoAnimText(TextMeshProUGUI typeText)
    {
        RectTransform rt = typeText.rectTransform;
        rt.DOKill(true);
        rt.localScale = Vector3.one;
        rt.DOPunchScale(Vector3.one * 0.3f, 0.25f, 6).SetLink(typeText.gameObject);
    }
}
