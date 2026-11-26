using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// Camada de UI extra montada por código na cena de jogo:
///  • vinheta de perigo (vida / oxigênio baixos, flash de dano)
///  • objetivo "Áreas limpas X/Y"
///  • banners grandes ("ÁREA LIMPA!") e avisos curtos (toasts)
///  • botão + menu de pausa (Esc/P no PC, pausa automática no mobile)
///  • seletor de arma
///
/// Criada automaticamente pelo GameplayBootstrap — não precisa estar na cena.
/// </summary>
public class GameplayUI : MonoBehaviour
{
    public static GameplayUI Instance { get; private set; }
    public static bool IsPaused { get; private set; }

    private GameManager _gm;
    private PlayerLife _life;
    private PlayerCombat _combat;
    private PlayerMove _move;

    // Vinheta
    private Image _vignette;
    private float _damageFlash;

    // Objetivo
    private RectTransform _objective;
    private TextMeshProUGUI _objectiveText;

    // Banner
    private RectTransform _banner;
    private CanvasGroup _bannerGroup;
    private TextMeshProUGUI _bannerTitle;
    private TextMeshProUGUI _bannerSub;
    private Sequence _bannerSeq;

    // Toast
    private RectTransform _toast;
    private CanvasGroup _toastGroup;
    private TextMeshProUGUI _toastText;
    private Image _toastBg;
    private Sequence _toastSeq;
    private string _lastToast;
    private float _lastToastTime = -10f;

    // Pausa
    private Button _pauseButton;
    private GameObject _pausePanel;
    private CanvasGroup _pauseGroup;
    private RectTransform _pauseCard;

    // Arma
    private Button _weaponButton;
    private TextMeshProUGUI _weaponText;

    // Avisos de oxigênio / vida
    private bool _warnedOxyLow, _warnedLifeLow;
    private float _nextBeep;

    // ─────────────────────────────────────────────
    // LIFECYCLE
    // ─────────────────────────────────────────────

    void Awake()
    {
        Instance = this;
        IsPaused = false;

        _gm = GameManager.instance != null ? GameManager.instance : FindFirstObjectByType<GameManager>();
        _life = FindFirstObjectByType<PlayerLife>();
        _combat = FindFirstObjectByType<PlayerCombat>();
        _move = FindFirstObjectByType<PlayerMove>();

        Build();

        if (_gm != null)
        {
            _gm.AreasChanged += OnAreasChanged;
            _gm.GameEnded += OnGameEnded;
            OnAreasChanged(_gm.ClearedAreas, _gm.TotalAreas);
        }
        if (_life != null) _life.Damaged += OnPlayerDamaged;
        if (_combat != null) _combat.WeaponChanged += RefreshWeapon;
    }

    IEnumerator Start()
    {
        RefreshWeapon(_combat != null ? _combat.currentWeapon : PlayerCombat.WeaponType.Harpoon);

        // Espera a cutscene inicial liberar o jogador antes da mensagem de abertura
        yield return null;
        yield return null;
        while (_move != null && !_move.enabled) yield return null;
        yield return new WaitForSeconds(0.6f);

        if (_gm != null && !_gm.IsGameEnded)
            ShowBanner("LIMPE O OCEANO!", "Derrote a poluição de cada área e recicle o lixo nas estações", UITheme.Accent);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (IsPaused)
        {
            IsPaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
        if (_gm != null)
        {
            _gm.AreasChanged -= OnAreasChanged;
            _gm.GameEnded -= OnGameEnded;
        }
        if (_life != null) _life.Damaged -= OnPlayerDamaged;
        if (_combat != null) _combat.WeaponChanged -= RefreshWeapon;
        DOTween.Kill(this);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
        {
            bool shopOpen = ShopCanvasController.instance != null && ShopCanvasController.instance.IsOpen;
            if (!shopOpen) TogglePause();
        }

        UpdateVignette();
        UpdateWarnings();
    }

    void OnApplicationPause(bool paused)
    {
        // No celular: ao sair do app, pausa o jogo
        if (paused && !IsPaused && CanPause()) SetPaused(true);
    }

    // ─────────────────────────────────────────────
    // CONSTRUÇÃO
    // ─────────────────────────────────────────────

    private void Build()
    {
        // Vinheta: fica atrás do HUD da cena (sortingOrder negativo)
        Canvas fxCanvas = UITheme.CreateOverlayCanvas("PolishVignetteCanvas", -50, transform);
        fxCanvas.GetComponent<GraphicRaycaster>().enabled = false;
        RectTransform vrt = UITheme.Rect("Vignette", fxCanvas.transform);
        UITheme.Stretch(vrt);
        _vignette = vrt.gameObject.AddComponent<Image>();
        _vignette.sprite = UITheme.Vignette;
        _vignette.raycastTarget = false;
        _vignette.color = new Color(1, 0, 0, 0);

        // UI principal (acima do HUD, abaixo das transições)
        Canvas ui = UITheme.CreateOverlayCanvas("PolishUICanvas", 60, transform);

        BuildObjective(ui.transform);
        BuildBanner(ui.transform);
        BuildToast(ui.transform);
        BuildPauseButton(ui.transform);
        BuildWeaponButton(ui.transform);
        BuildPausePanel(ui.transform);
    }

    private void BuildObjective(Transform root)
    {
        Image bg = UITheme.Panel("Objective", root, UITheme.Deep);
        _objective = bg.rectTransform;
        UITheme.Place(_objective, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(420, 64));
        bg.raycastTarget = false;

        Image stripe = UITheme.Panel("Accent", _objective, UITheme.Accent);
        UITheme.Place(stripe.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10, 0), new Vector2(10, 40));
        stripe.raycastTarget = false;

        _objectiveText = UITheme.Text("Text", _objective, "", 32, UITheme.TextMain);
        UITheme.Stretch(_objectiveText.rectTransform);
        _objectiveText.rectTransform.offsetMin = new Vector2(24, 0);
    }

    private void BuildBanner(Transform root)
    {
        _banner = UITheme.Rect("Banner", root);
        UITheme.Place(_banner, new Vector2(0.5f, 0.7f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 200));
        _bannerGroup = _banner.gameObject.AddComponent<CanvasGroup>();
        _bannerGroup.alpha = 0f;
        _bannerGroup.blocksRaycasts = false;
        _bannerGroup.interactable = false;

        _bannerTitle = UITheme.Text("Title", _banner, "", 96, UITheme.TextMain);
        UITheme.Place(_bannerTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(1300, 120));
        _bannerTitle.outlineWidth = 0.25f;
        _bannerTitle.outlineColor = new Color32(6, 18, 32, 255);

        _bannerSub = UITheme.Text("Sub", _banner, "", 36, UITheme.TextMain);
        UITheme.Place(_bannerSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -50), new Vector2(1300, 60));
        _bannerSub.outlineWidth = 0.25f;
        _bannerSub.outlineColor = new Color32(6, 18, 32, 255);
    }

    private void BuildToast(Transform root)
    {
        _toastBg = UITheme.Panel("Toast", root, UITheme.Deep);
        _toast = _toastBg.rectTransform;
        UITheme.Place(_toast, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 230), new Vector2(760, 76));
        _toastBg.raycastTarget = false;
        _toastGroup = _toast.gameObject.AddComponent<CanvasGroup>();
        _toastGroup.alpha = 0f;
        _toastGroup.blocksRaycasts = false;

        _toastText = UITheme.Text("Text", _toast, "", 34, UITheme.TextMain);
        UITheme.Stretch(_toastText.rectTransform, 12);
    }

    private void BuildPauseButton(Transform root)
    {
        _pauseButton = UITheme.Button("PauseButton", root, "", UITheme.Deep, () => SetPaused(true));
        RectTransform rt = (RectTransform)_pauseButton.transform;
        UITheme.Place(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24, -22), new Vector2(96, 96));

        // ícone "II"
        for (int i = 0; i < 2; i++)
        {
            Image bar = UITheme.Panel("Bar", rt, UITheme.TextMain);
            bar.raycastTarget = false;
            UITheme.Place(bar.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                          new Vector2(i == 0 ? -13 : 13, 0), new Vector2(16, 44));
        }
    }

    private void BuildWeaponButton(Transform root)
    {
        _weaponButton = UITheme.Button("WeaponButton", root, "", UITheme.Deep, () =>
        {
            if (_combat != null) _combat.SwitchToNextWeapon();
        });
        RectTransform rt = (RectTransform)_weaponButton.transform;
        UITheme.Place(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-136, -22), new Vector2(250, 96));

        _weaponText = UITheme.Text("Label", rt, "", 30, UITheme.TextMain);
        UITheme.Stretch(_weaponText.rectTransform, 8);
        _weaponText.richText = true;

        if (_combat == null) _weaponButton.gameObject.SetActive(false);
    }

    private void BuildPausePanel(Transform root)
    {
        RectTransform panel = UITheme.Rect("PausePanel", root);
        UITheme.Stretch(panel);
        _pausePanel = panel.gameObject;
        _pauseGroup = _pausePanel.AddComponent<CanvasGroup>();

        var dim = _pausePanel.AddComponent<Image>();
        dim.color = new Color(0.01f, 0.04f, 0.08f, 0.72f);

        Image card = UITheme.Panel("Card", panel, UITheme.DeepSoft);
        _pauseCard = card.rectTransform;
        UITheme.Place(_pauseCard, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620, 640));

        TextMeshProUGUI title = UITheme.Text("Title", _pauseCard, "PAUSADO", 84, UITheme.Accent);
        UITheme.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(560, 110));

        TextMeshProUGUI hint = UITheme.Text("Hint", _pauseCard, "Respire fundo, mergulhador.", 30, UITheme.TextDim);
        UITheme.Place(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(560, 50));

        Button resume = UITheme.Button("Resume", _pauseCard, "Continuar", UITheme.AccentDark, () => SetPaused(false));
        UITheme.Place((RectTransform)resume.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 300), new Vector2(460, 100));

        Button restart = UITheme.Button("Restart", _pauseCard, "Reiniciar", UITheme.Deep, () =>
        {
            SetPaused(false);
            if (_gm != null) _gm.OnRestartClicked();
        });
        UITheme.Place((RectTransform)restart.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 175), new Vector2(460, 100));

        Button menu = UITheme.Button("Menu", _pauseCard, "Menu principal", UITheme.Deep, () =>
        {
            SetPaused(false);
            if (_gm != null) _gm.OnMenuClicked();
        });
        UITheme.Place((RectTransform)menu.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(460, 100));

        _pausePanel.SetActive(false);
    }

    // ─────────────────────────────────────────────
    // PAUSA
    // ─────────────────────────────────────────────

    private bool CanPause() => _gm == null || !_gm.IsGameEnded;

    public void TogglePause()
    {
        if (!IsPaused && !CanPause()) return;
        SetPaused(!IsPaused);
    }

    public void SetPaused(bool pause)
    {
        if (pause == IsPaused) return;
        if (pause && !CanPause()) return;

        IsPaused = pause;
        GameFeel.ResetAll();

        if (pause)
        {
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Sfx.Play(SfxType.UIOpen, ignorePause: true);

            _pausePanel.SetActive(true);
            _pauseGroup.DOKill();
            _pauseCard.DOKill();
            _pauseGroup.alpha = 0f;
            _pauseGroup.DOFade(1f, 0.2f).SetUpdate(true);
            _pauseCard.localScale = Vector3.one * 0.85f;
            _pauseCard.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetUpdate(true);
            _pauseButton.gameObject.SetActive(false);
        }
        else
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;

            _pauseGroup.DOKill();
            _pauseGroup.DOFade(0f, 0.15f).SetUpdate(true).OnComplete(() => _pausePanel.SetActive(false));
            if (CanPause()) _pauseButton.gameObject.SetActive(true);
        }
    }

    // ─────────────────────────────────────────────
    // OBJETIVO
    // ─────────────────────────────────────────────

    private void OnAreasChanged(int cleared, int total)
    {
        if (_objectiveText == null) return;

        _objective.gameObject.SetActive(total > 0);
        string color = ColorUtility.ToHtmlStringRGB(UITheme.Accent);
        _objectiveText.text = $"ÁREAS LIMPAS  <color=#{color}>{cleared}/{total}</color>";

        _objective.DOKill();
        _objective.localScale = Vector3.one;
        if (cleared > 0) _objective.DOPunchScale(Vector3.one * 0.18f, 0.4f, 8).SetLink(gameObject);
    }

    public void OnAreaCleared(int cleared, int total)
    {
        int left = total - cleared;
        string sub = left > 0
            ? $"Estação de reciclagem ativada  •  faltam {left}"
            : "O oceano está limpo!";
        ShowBanner("ÁREA LIMPA!", sub, UITheme.Accent);
    }

    // ─────────────────────────────────────────────
    // BANNER / TOAST
    // ─────────────────────────────────────────────

    public void ShowBanner(string title, string subtitle, Color color, float hold = 2.2f)
    {
        if (_banner == null) return;

        _bannerTitle.text = title;
        _bannerTitle.color = color;
        _bannerSub.text = subtitle;
        _bannerSub.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));

        _bannerSeq?.Kill();
        _banner.localScale = Vector3.one * 0.6f;
        _bannerGroup.alpha = 0f;

        _bannerSeq = DOTween.Sequence().SetLink(gameObject).SetUpdate(true);
        _bannerSeq.Append(_bannerGroup.DOFade(1f, 0.2f));
        _bannerSeq.Join(_banner.DOScale(1f, 0.45f).SetEase(Ease.OutBack));
        _bannerSeq.AppendInterval(hold);
        _bannerSeq.Append(_bannerGroup.DOFade(0f, 0.35f));
        _bannerSeq.Join(_banner.DOScale(1.08f, 0.35f));
    }

    public static void Toast(string message, Color? accent = null, float minInterval = 1.5f)
    {
        if (Instance == null) return;
        Instance.ShowToast(message, accent ?? UITheme.TextMain, minInterval);
    }

    private void ShowToast(string message, Color color, float minInterval)
    {
        if (_toast == null) return;

        // Não repete a mesma mensagem em sequência
        if (message == _lastToast && Time.unscaledTime - _lastToastTime < minInterval) return;
        _lastToast = message;
        _lastToastTime = Time.unscaledTime;

        _toastText.text = message;
        _toastText.color = color;
        _toastText.ForceMeshUpdate();
        float w = Mathf.Clamp(_toastText.preferredWidth + 70f, 300f, 1300f);
        _toast.sizeDelta = new Vector2(w, _toast.sizeDelta.y);

        _toastSeq?.Kill();
        _toast.anchoredPosition = new Vector2(0, 200);
        _toastGroup.alpha = 0f;

        _toastSeq = DOTween.Sequence().SetLink(gameObject);
        _toastSeq.Append(_toastGroup.DOFade(1f, 0.15f));
        _toastSeq.Join(_toast.DOAnchorPosY(230, 0.3f).SetEase(Ease.OutBack));
        _toastSeq.AppendInterval(1.6f);
        _toastSeq.Append(_toastGroup.DOFade(0f, 0.3f));
    }

    // ─────────────────────────────────────────────
    // ARMA
    // ─────────────────────────────────────────────

    private void RefreshWeapon(PlayerCombat.WeaponType weapon)
    {
        if (_weaponText == null) return;

        string name = weapon switch
        {
            PlayerCombat.WeaponType.Harpoon => "Arpão",
            PlayerCombat.WeaponType.Laser   => "Laser",
            PlayerCombat.WeaponType.Bomba   => "Pulso",
            _ => weapon.ToString()
        };
        string dim = ColorUtility.ToHtmlStringRGB(UITheme.TextDim);
        _weaponText.text = $"<size=70%><color=#{dim}>ARMA</color></size>\n{name}";

        RectTransform rt = (RectTransform)_weaponButton.transform;
        rt.DOKill();
        rt.localScale = Vector3.one;
        rt.DOPunchScale(Vector3.one * 0.12f, 0.3f, 8).SetLink(gameObject);
    }

    // ─────────────────────────────────────────────
    // VINHETA E AVISOS
    // ─────────────────────────────────────────────

    private void OnPlayerDamaged(float amount)
    {
        _damageFlash = 1f;
    }

    private void UpdateVignette()
    {
        if (_vignette == null) return;

        _damageFlash = Mathf.MoveTowards(_damageFlash, 0f, Time.unscaledDeltaTime * 3f);

        float lifeSev = 0f, oxySev = 0f;
        if (_life != null && !_life.IsDead)
        {
            lifeSev = Mathf.Clamp01(1f - _life.LifePercent / 0.35f);
            oxySev = Mathf.Clamp01(1f - _life.oxygenPercent / 0.3f);
        }

        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * (lifeSev > 0.6f ? 9f : 5f));
        Color danger = UITheme.Danger;
        Color oxy = new Color(0.15f, 0.45f, 1f);

        float lifeA = lifeSev * 0.55f * pulse;
        float oxyA = oxySev * 0.5f * pulse;
        float flashA = _damageFlash * 0.4f;

        float redA = Mathf.Max(lifeA, flashA);
        Color c = redA >= oxyA ? danger : oxy;
        c.a = Mathf.Clamp01(Mathf.Max(redA, oxyA));
        _vignette.color = c;
    }

    private void UpdateWarnings()
    {
        if (_life == null || _life.IsDead || IsPaused) return;
        if (_gm != null && _gm.IsGameEnded) return;

        float oxy = _life.oxygenPercent;
        float hp = _life.LifePercent;

        if (!_life.IsAtStation)
        {
            if (oxy < 0.3f && !_warnedOxyLow)
            {
                _warnedOxyLow = true;
                Toast("Oxigênio acabando! Volte a uma estação", UITheme.Oxygen, 0f);
                Sfx.Play(SfxType.Warning);
            }

            if (oxy < 0.15f && Time.time >= _nextBeep)
            {
                _nextBeep = Time.time + 1.1f;
                Sfx.Play(SfxType.Warning, 0.6f, 1.15f);
            }
        }
        if (oxy > 0.45f) _warnedOxyLow = false;

        if (hp < 0.3f && !_warnedLifeLow)
        {
            _warnedLifeLow = true;
            Toast("Vida baixa! Fuja e recupere-se", UITheme.Danger, 0f);
        }
        if (hp > 0.5f) _warnedLifeLow = false;
    }

    // ─────────────────────────────────────────────
    // FIM DE JOGO
    // ─────────────────────────────────────────────

    private void OnGameEnded(bool won)
    {
        if (_pauseButton != null) _pauseButton.gameObject.SetActive(false);
        if (_weaponButton != null) _weaponButton.gameObject.SetActive(false);
    }
}
