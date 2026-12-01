using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// Camada de UI extra montada por código na cena de jogo, no estilo do EcoDeep:
///  • vinheta de perigo (vida / oxigênio baixos, flash de dano) atrás do HUD
///  • objetivo "Áreas limpas" com marcadores por área
///  • banners grandes ("ÁREA LIMPA!") e avisos curtos (toasts)
///  • botão + menu de pausa com Opções (Esc / botão voltar do Android)
///  • tela de fim de jogo com estatísticas da partida
/// Tudo dentro da área segura da tela e posicionado para não cobrir o HUD da cena.
/// Criada automaticamente pelo GameplayBootstrap.
/// </summary>
public class GameplayUI : MonoBehaviour
{
    public static GameplayUI Instance { get; private set; }
    public static bool IsPaused { get; private set; }

    private GameManager _gm;
    private PlayerLife _life;
    private PlayerCombat _combat;
    private PlayerMove _move;
    private Canvas _hudCanvas;

    private RectTransform _safe;

    // Vinheta
    private Image _vignette;
    private float _damageFlash;

    // Objetivo
    private RectTransform _objective;
    private TextMeshProUGUI _objectiveText;
    private RectTransform _pipRow;
    private readonly List<Image> _pips = new List<Image>();

    // Banner
    private RectTransform _banner;
    private CanvasGroup _bannerGroup;
    private TextMeshProUGUI _bannerTitle;
    private TextMeshProUGUI _bannerSub;
    private RectTransform _bannerSubPanel;
    private RectTransform _barLeft, _barRight;
    private Sequence _bannerSeq;

    // Toast
    private RectTransform _toast;
    private CanvasGroup _toastGroup;
    private TextMeshProUGUI _toastText;
    private Image _toastIcon;
    private Sequence _toastSeq;
    private string _lastToast;
    private float _lastToastTime = -10f;

    // Pausa
    private Button _pauseButton;
    private GameObject _pausePanel;
    private CanvasGroup _pauseGroup;
    private RectTransform _pauseCard;

    // Arma (só usado se o HUD não tiver o botão de troca ao lado do ataque)
    private Button _weaponButton;
    private TextMeshProUGUI _weaponText;
    private Image _cooldownFill;

    // Fim de jogo
    private GameObject _endPanel;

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

        var hud = FindFirstObjectByType<HUDManager>(FindObjectsInactive.Include);
        if (hud != null && hud.LifeFill != null && hud.LifeFill.canvas != null) _hudCanvas = hud.LifeFill.canvas.rootCanvas;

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
        // Veste o HUD da cena (escotilhas, sonar, manômetros) e liga o ambiente
        HudSkin skin = HudSkin.Apply(gameObject);
        if (skin != null && skin.HasWeaponSwitch && _weaponButton != null) _weaponButton.gameObject.SetActive(false);
        gameObject.AddComponent<AmbientFX>();

        RefreshWeapon(_combat != null ? _combat.currentWeapon : PlayerCombat.WeaponType.Harpoon);

        // espera o layout do HUD existir para posicionar nossos elementos sem cobrir nada
        yield return null;
        yield return null;
        LayoutAroundHud();

        // Espera a cutscene inicial liberar o jogador antes da mensagem de abertura
        while (_move != null && !_move.enabled) yield return null;
        yield return new WaitForSeconds(0.6f);

        if (_gm != null && !_gm.IsGameEnded)
            ShowBanner("LIMPE O OCEANO!", "Derrote a poluição e recicle o lixo nas estações", UITheme.Mint);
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
    }

    private Vector2Int _lastScreen;

    void Update()
    {
        // Esc no PC / botão "voltar" no Android
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
        {
            bool shopOpen = ShopScreen.IsOpen || (ShopCanvasController.instance != null && ShopCanvasController.instance.IsOpen);
            if (!shopOpen && !OptionsPanel.IsOpen && !PixelTransition.IsBusy) TogglePause();
        }

        // girou o aparelho / mudou a resolução → reposiciona
        if (Screen.width != _lastScreen.x || Screen.height != _lastScreen.y)
        {
            _lastScreen = new Vector2Int(Screen.width, Screen.height);
            if (Time.frameCount > 3) StartCoroutine(RelayoutNextFrame());
        }

        UpdateVignette();
        UpdateWarnings();
        UpdateCooldown();
    }

    private IEnumerator RelayoutNextFrame()
    {
        yield return null;
        LayoutAroundHud();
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
        BuildVignette();

        // UI principal (acima do HUD, abaixo das Opções e das transições)
        Canvas ui = UITheme.CreateOverlayCanvas("EcoDeep_UI", 60, transform);
        _safe = SafeAreaFitter.Create(ui.transform);

        BuildObjective(_safe);
        BuildBanner(_safe);
        // Avisos num canvas próprio, acima da loja e da pausa (sem bloquear toques)
        Canvas toastCanvas = UITheme.CreateOverlayCanvas("EcoDeep_Toast", 450, transform);
        toastCanvas.GetComponent<GraphicRaycaster>().enabled = false;
        BuildToast(SafeAreaFitter.Create(toastCanvas.transform));
        BuildPauseButton(_safe);
        BuildWeaponButton(_safe);
        BuildPausePanel(ui.transform);
    }

    private void BuildVignette()
    {
        // Fica atrás do HUD da cena: mesmo modo de canvas, ordem logo abaixo
        Canvas fx = UITheme.CreateOverlayCanvas("EcoDeep_Vignette", -50, transform);
        if (_hudCanvas != null && _hudCanvas.renderMode == RenderMode.ScreenSpaceCamera && _hudCanvas.worldCamera != null)
        {
            fx.renderMode = RenderMode.ScreenSpaceCamera;
            fx.worldCamera = _hudCanvas.worldCamera;
            fx.planeDistance = Mathf.Max(0.1f, _hudCanvas.planeDistance * 0.99f);
            fx.sortingLayerID = _hudCanvas.sortingLayerID;
            fx.sortingOrder = Mathf.Max(short.MinValue, _hudCanvas.sortingOrder - 1);
        }
        fx.GetComponent<GraphicRaycaster>().enabled = false;

        RectTransform vrt = UITheme.Rect("Vignette", fx.transform);
        UITheme.Stretch(vrt);
        _vignette = vrt.gameObject.AddComponent<Image>();
        _vignette.sprite = UITheme.Vignette;
        _vignette.raycastTarget = false;
        _vignette.color = new Color(1, 0, 0, 0);
    }

    private void BuildObjective(Transform root)
    {
        Image bg = UITheme.Panel("Objective", root, UITheme.Skin.Navy);
        bg.raycastTarget = false;
        _objective = bg.rectTransform;
        UITheme.Place(_objective, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(380, 104));

        _objectiveText = UITheme.Text("Text", _objective, "", 36, UITheme.Cream);
        UITheme.Place(_objectiveText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(360, 46));

        _pipRow = UITheme.Rect("Pips", _objective);
        UITheme.Place(_pipRow, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 22), new Vector2(340, 25));
        var layout = _pipRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = UITheme.PixelSize * 2;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
    }

    private void BuildBanner(Transform root)
    {
        _banner = UITheme.Rect("Banner", root);
        UITheme.Place(_banner, new Vector2(0.5f, 0.6f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 260));
        _bannerGroup = _banner.gameObject.AddComponent<CanvasGroup>();
        _bannerGroup.alpha = 0f;
        _bannerGroup.blocksRaycasts = false;
        _bannerGroup.interactable = false;

        _bannerTitle = UITheme.Text("Title", _banner, "", 120, UITheme.Orange);
        UITheme.Place(_bannerTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 55), new Vector2(1400, 140));

        _barLeft = UITheme.Panel("BarL", _banner, UITheme.Skin.Mint).rectTransform;
        _barRight = UITheme.Panel("BarR", _banner, UITheme.Skin.Mint).rectTransform;
        UITheme.Place(_barLeft, new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-40, -20), new Vector2(160, 40));
        UITheme.Place(_barRight, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40, -20), new Vector2(160, 40));

        Image subBg = UITheme.Panel("SubPanel", _banner, UITheme.Skin.Navy);
        subBg.raycastTarget = false;
        _bannerSubPanel = subBg.rectTransform;
        UITheme.Place(_bannerSubPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(900, 84));

        _bannerSub = UITheme.Text("Sub", _bannerSubPanel, "", 36, UITheme.Cream);
        UITheme.Stretch(_bannerSub.rectTransform);
        _bannerSub.rectTransform.offsetMin = new Vector2(20, 14);
        _bannerSub.rectTransform.offsetMax = new Vector2(-20, -6);
    }

    private void BuildToast(Transform root)
    {
        Image bg = UITheme.Panel("Toast", root, UITheme.Skin.Navy);
        bg.raycastTarget = false;
        _toast = bg.rectTransform;
        UITheme.Place(_toast, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -140), new Vector2(760, 90));
        _toastGroup = _toast.gameObject.AddComponent<CanvasGroup>();
        _toastGroup.alpha = 0f;
        _toastGroup.blocksRaycasts = false;

        _toastIcon = UITheme.Panel("Icon", _toast, UITheme.Skin.Orange);
        _toastIcon.raycastTarget = false;
        UITheme.Place(_toastIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18, 4), new Vector2(40, 40));

        _toastText = UITheme.Text("Text", _toast, "", 36, UITheme.Cream);
        UITheme.Stretch(_toastText.rectTransform);
        _toastText.rectTransform.offsetMin = new Vector2(70, 14);
        _toastText.rectTransform.offsetMax = new Vector2(-24, -8);
    }

    private void BuildPauseButton(Transform root)
    {
        _pauseButton = UITheme.Button("PauseButton", root, "", UITheme.Skin.Navy, () => SetPaused(true));
        RectTransform rt = (RectTransform)_pauseButton.transform;
        UITheme.Place(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20, -16), new Vector2(100, 100));

        RectTransform icon = UITheme.Rect("Icon", rt);
        UITheme.Stretch(icon);
        icon.offsetMin = new Vector2(0, UITheme.PixelSize * 3);
        for (int i = 0; i < 2; i++)
        {
            RectTransform bar = UITheme.Rect("Bar", icon);
            var img = bar.gameObject.AddComponent<Image>();
            img.sprite = UITheme.PixelSprite;
            img.color = UITheme.Cream;
            img.raycastTarget = false;
            UITheme.Place(bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                          new Vector2(i == 0 ? -12.5f : 12.5f, 0), new Vector2(15, 40));
        }
        _pauseButton.GetComponent<PixelButtonFeel>()?.SetContent(icon);
    }

    private void BuildWeaponButton(Transform root)
    {
        _weaponButton = UITheme.Button("WeaponButton", root, "", UITheme.Skin.Navy, () =>
        {
            if (_combat != null) _combat.SwitchToNextWeapon();
        });
        RectTransform rt = (RectTransform)_weaponButton.transform;
        UITheme.Place(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-136, -16), new Vector2(250, 100));

        RectTransform content = UITheme.Rect("Content", rt);
        UITheme.Stretch(content);
        content.offsetMin = new Vector2(10, UITheme.PixelSize * 3);
        content.offsetMax = new Vector2(-10, -UITheme.PixelSize);

        _weaponText = UITheme.Text("Label", content, "", 34, UITheme.Cream);
        UITheme.Stretch(_weaponText.rectTransform);
        _weaponText.rectTransform.offsetMin = new Vector2(0, 14);
        _weaponText.richText = true;

        RectTransform track = UITheme.Rect("Cooldown", content);
        var trackImg = track.gameObject.AddComponent<Image>();
        trackImg.sprite = UITheme.PixelSprite;
        trackImg.color = UITheme.Ink;
        trackImg.raycastTarget = false;
        UITheme.Place(track, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 4), new Vector2(190, 10));

        RectTransform fill = UITheme.Rect("Fill", track);
        UITheme.Stretch(fill);
        _cooldownFill = fill.gameObject.AddComponent<Image>();
        _cooldownFill.sprite = UITheme.PixelSprite;
        _cooldownFill.type = Image.Type.Filled;
        _cooldownFill.fillMethod = Image.FillMethod.Horizontal;
        _cooldownFill.color = UITheme.Mint;
        _cooldownFill.raycastTarget = false;

        _weaponButton.GetComponent<PixelButtonFeel>()?.SetContent(content);
        if (_combat == null) _weaponButton.gameObject.SetActive(false);
    }

    private void BuildPausePanel(Transform root)
    {
        RectTransform panel = UITheme.Rect("PausePanel", root);
        UITheme.Stretch(panel);
        _pausePanel = panel.gameObject;
        _pauseGroup = _pausePanel.AddComponent<CanvasGroup>();

        var dim = _pausePanel.AddComponent<Image>();
        Color ink = UITheme.Ink;
        dim.color = new Color(ink.r, ink.g, ink.b, 0.78f);

        RectTransform safe = SafeAreaFitter.Create(panel);

        Image card = UITheme.Panel("Card", safe, UITheme.Skin.Navy);
        _pauseCard = card.rectTransform;
        FitInParent.Add(_pauseCard);
        UITheme.Place(_pauseCard, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 860));

        TextMeshProUGUI title = UITheme.Text("Title", _pauseCard,
            $"PAU<color={UITheme.Hex(UITheme.Mint)}>SADO</color>", 110, UITheme.Orange);
        UITheme.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -26), new Vector2(600, 130));

        for (int i = 0; i < 2; i++)
        {
            RectTransform bar = UITheme.Panel(i == 0 ? "BarL" : "BarR", _pauseCard, UITheme.Skin.Mint).rectTransform;
            UITheme.Place(bar, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                          new Vector2(i == 0 ? -150 : 150, -168), new Vector2(150, 35));
        }

        TextMeshProUGUI hint = UITheme.Text("Hint", _pauseCard, "Respire fundo, mergulhador.", 34, UITheme.Sky);
        UITheme.Place(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -200), new Vector2(600, 50));

        float y = 530f;
        AddPauseButton("CONTINUAR", UITheme.Skin.Orange, 52, 115, ref y, () => SetPaused(false));
        AddPauseButton("OPÇÕES", UITheme.Skin.Mint, 46, 100, ref y, () => OptionsPanel.Open());
        AddPauseButton("REINICIAR", UITheme.Skin.Navy, 46, 100, ref y, () =>
        {
            SetPaused(false);
            if (_gm != null) _gm.OnRestartClicked();
        });
        AddPauseButton("MENU", UITheme.Skin.Dark, 46, 100, ref y, () =>
        {
            SetPaused(false);
            if (_gm != null) _gm.OnMenuClicked();
        });

        _pausePanel.SetActive(false);
    }

    private void AddPauseButton(string label, UITheme.Skin skin, float font, float height, ref float y, System.Action action)
    {
        Button b = UITheme.Button(label, _pauseCard, label, skin, action, font);
        UITheme.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(480, height));
        y -= height + 18f;
    }

    // ─────────────────────────────────────────────
    // LAYOUT QUE RESPEITA O HUD DA CENA
    // ─────────────────────────────────────────────

    /// <summary>
    /// Mede onde estão os elementos do HUD original (barras, mochila, botões) e
    /// posiciona o botão de pausa e o objetivo em espaço livre.
    /// </summary>
    private void LayoutAroundHud()
    {
        List<Rect> obstacles = CollectHudRects();
        if (obstacles.Count == 0 || _safe == null) return;

        float safeW = _safe.rect.width;

        // Pausa: canto superior direito → anda pra esquerda até achar espaço
        RectTransform pause = (RectTransform)_pauseButton.transform;
        Vector2 found = new Vector2(-20, -16);
        bool ok = false;
        for (float x = -20; x > -safeW * 0.5f && !ok; x -= 40f)
        {
            for (float y = -16; y > -260f && !ok; y -= 60f)
            {
                pause.anchoredPosition = new Vector2(x, y);
                if (!Hits(pause, obstacles)) { found = new Vector2(x, y); ok = true; }
            }
        }
        pause.anchoredPosition = found;
        obstacles.Add(ScreenRect(pause));

        if (_weaponButton != null && _weaponButton.gameObject.activeSelf)
        {
            RectTransform w = (RectTransform)_weaponButton.transform;
            w.anchoredPosition = new Vector2(found.x - 116f, found.y);
            if (Hits(w, obstacles)) w.anchoredPosition = new Vector2(found.x, found.y - 116f);
            obstacles.Add(ScreenRect(w));
        }

        // Objetivo: centro do topo → desce até não cobrir nada
        bool placed = false;
        for (float y = -16; y > -320f && !placed; y -= 20f)
        {
            _objective.anchoredPosition = new Vector2(0, y);
            placed = !Hits(_objective, obstacles);
        }
        if (!placed) _objective.anchoredPosition = new Vector2(0, -16);
        obstacles.Add(ScreenRect(_objective));

        _hudObstacles = obstacles;
        _toastTopY = _objective.anchoredPosition.y - _objective.rect.height - 14f;
    }

    // Avisos ficam logo abaixo do objetivo (longe do joystick e dos botões de ação)
    private List<Rect> _hudObstacles;
    private float _toastTopY = -140f;

    /// <summary>Acha a primeira altura, a partir do topo, onde o aviso não cobre o HUD.</summary>
    private float FindToastY()
    {
        if (_hudObstacles == null) return _toastTopY;
        Vector2 keep = _toast.anchoredPosition;
        for (float y = _toastTopY; y > -560f; y -= 20f)
        {
            _toast.anchoredPosition = new Vector2(0, y);
            if (!Hits(_toast, _hudObstacles)) { _toast.anchoredPosition = keep; return y; }
        }
        _toast.anchoredPosition = keep;
        return _toastTopY;
    }

    private List<Rect> CollectHudRects()
    {
        var list = new List<Rect>();
        if (_hudCanvas == null) return list;

        Camera cam = _hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _hudCanvas.worldCamera;
        float screenArea = Screen.width * (float)Screen.height;

        foreach (var g in _hudCanvas.GetComponentsInChildren<Graphic>(false))
        {
            if (!g.enabled || g.color.a < 0.05f) continue;
            if (g is TMP_Text t && string.IsNullOrWhiteSpace(t.text)) continue;
            if (g.canvasRenderer != null && g.canvasRenderer.GetInheritedAlpha() < 0.05f) continue;

            var corners = new Vector3[4];
            g.rectTransform.GetWorldCorners(corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            Rect r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            if (r.width * r.height > screenArea * 0.25f) continue;   // painéis de tela cheia
            if (r.width < 2f || r.height < 2f) continue;
            list.Add(r);
        }

        // joystick (pode estar em outro canvas)
        var joy = FindFirstObjectByType<Joystick>();
        if (joy != null)
        {
            var c = joy.GetComponentInParent<Canvas>();
            Camera jc = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
            var corners = new Vector3[4];
            ((RectTransform)joy.transform).GetWorldCorners(corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(jc, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(jc, corners[2]);
            Rect r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            if (r.width * r.height < screenArea * 0.25f) list.Add(r);
        }
        return list;
    }

    private static Rect ScreenRect(RectTransform rt)
    {
        var c = new Vector3[4];
        rt.GetWorldCorners(c); // canvas Overlay: mundo = tela
        return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
    }

    private static bool Hits(RectTransform rt, List<Rect> obstacles)
    {
        Rect r = ScreenRect(rt);
        // margem de respiro
        r.xMin -= 8; r.yMin -= 8; r.xMax += 8; r.yMax += 8;
        foreach (var o in obstacles) if (r.Overlaps(o)) return true;
        return false;
    }

    // ─────────────────────────────────────────────
    // PAUSA
    // ─────────────────────────────────────────────

    private bool CanPause() => (_gm == null || !_gm.IsGameEnded) && !PixelTransition.IsBusy;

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
            _pauseGroup.DOFade(1f, 0.15f).SetUpdate(true);
            _pauseCard.anchoredPosition = new Vector2(0, 120);
            _pauseCard.DOAnchorPosY(0f, 0.35f).SetEase(Ease.OutBack).SetUpdate(true);
            _pauseButton.gameObject.SetActive(false);
        }
        else
        {
            OptionsPanel.Close();
            Time.timeScale = 1f;
            AudioListener.pause = false;

            _pauseGroup.DOKill();
            _pauseGroup.DOFade(0f, 0.12f).SetUpdate(true).OnComplete(() => _pausePanel.SetActive(false));
            if (_gm == null || !_gm.IsGameEnded) _pauseButton.gameObject.SetActive(true);
        }
    }

    // ─────────────────────────────────────────────
    // OBJETIVO
    // ─────────────────────────────────────────────

    private void OnAreasChanged(int cleared, int total)
    {
        if (_objectiveText == null) return;

        _objective.gameObject.SetActive(total > 0);
        _objectiveText.text = $"ÁREAS LIMPAS <color={UITheme.Hex(UITheme.Mint)}>{cleared}/{total}</color>";

        while (_pips.Count < total)
        {
            RectTransform pip = UITheme.Rect("Pip", _pipRow);
            pip.sizeDelta = new Vector2(25, 25);
            var img = pip.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            _pips.Add(img);
        }
        for (int i = 0; i < _pips.Count; i++)
        {
            _pips[i].gameObject.SetActive(i < total);
            bool done = i < cleared;
            _pips[i].sprite = UITheme.PanelSprite(done ? UITheme.Skin.Mint : UITheme.Skin.Dark);
            _pips[i].type = Image.Type.Simple;
        }
        _objective.sizeDelta = new Vector2(Mathf.Max(380, total * 35 + 60), _objective.sizeDelta.y);

        _objective.DOKill(true);
        if (cleared > 0)
        {
            _objective.DOPunchScale(Vector3.one * 0.15f, 0.4f, 8).SetLink(gameObject);
            if (cleared - 1 < _pips.Count)
                _pips[cleared - 1].rectTransform.DOPunchScale(Vector3.one * 0.8f, 0.5f, 6).SetLink(gameObject);
        }
    }

    public void OnAreaCleared(int cleared, int total)
    {
        int left = total - cleared;
        string sub = left > 0
            ? $"Estação ativada! Faltam {left} {(left == 1 ? "área" : "áreas")}"
            : "O oceano está limpo!";
        ShowBanner("ÁREA LIMPA!", sub, UITheme.Mint);
    }

    // ─────────────────────────────────────────────
    // BANNER / TOAST
    // ─────────────────────────────────────────────

    public void ShowBanner(string title, string subtitle, Color color, float hold = 2.2f)
    {
        if (_banner == null) return;

        _bannerTitle.text = TwoTone(title, color);
        _bannerTitle.color = UITheme.Orange;
        _bannerSub.text = subtitle;
        _bannerSubPanel.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));

        _bannerTitle.ForceMeshUpdate();
        float half = Mathf.Min(_bannerTitle.preferredWidth * 0.5f, 650f);
        _barLeft.anchoredPosition = new Vector2(-half * 0.15f, -20);
        _barRight.anchoredPosition = new Vector2(half * 0.15f, -20);
        _barLeft.sizeDelta = _barRight.sizeDelta = new Vector2(Mathf.Max(120f, half * 0.75f), 40);

        _bannerSeq?.Kill();
        _bannerGroup.alpha = 0f;
        _banner.localScale = Vector3.one;
        _bannerTitle.rectTransform.anchoredPosition = new Vector2(0, 160);
        _bannerSubPanel.localScale = new Vector3(0f, 1f, 1f);
        _barLeft.localScale = _barRight.localScale = new Vector3(0f, 1f, 1f);

        _bannerSeq = DOTween.Sequence().SetLink(gameObject).SetUpdate(true);
        _bannerSeq.Append(_bannerGroup.DOFade(1f, 0.1f));
        _bannerSeq.Join(_bannerTitle.rectTransform.DOAnchorPosY(55, 0.45f).SetEase(Ease.OutBounce));
        _bannerSeq.Append(_barLeft.DOScaleX(1f, 0.18f).SetEase(Ease.OutQuad));
        _bannerSeq.Join(_barRight.DOScaleX(1f, 0.18f).SetEase(Ease.OutQuad));
        _bannerSeq.Join(_bannerSubPanel.DOScaleX(1f, 0.22f).SetEase(Ease.OutBack));
        _bannerSeq.AppendInterval(hold);
        _bannerSeq.Append(_bannerGroup.DOFade(0f, 0.3f));
        _bannerSeq.Join(_bannerTitle.rectTransform.DOAnchorPosY(85, 0.3f).SetEase(Ease.InQuad));
    }

    private static string TwoTone(string title, Color second)
    {
        int space = title.IndexOf(' ');
        if (space <= 0) return title;
        return title.Substring(0, space) + $"<color={UITheme.Hex(second)}>" + title.Substring(space) + "</color>";
    }

    public static void Toast(string message, Color? accent = null, float minInterval = 1.5f)
    {
        if (Instance == null) return;
        Instance.ShowToast(message, accent ?? UITheme.Cream, minInterval);
    }

    private void ShowToast(string message, Color color, float minInterval)
    {
        if (_toast == null) return;

        if (message == _lastToast && Time.unscaledTime - _lastToastTime < minInterval) return;
        _lastToast = message;
        _lastToastTime = Time.unscaledTime;

        _toastText.text = message;
        _toastText.color = UITheme.Cream;
        _toastIcon.sprite = UITheme.PanelSprite(SkinFor(color));
        _toastText.ForceMeshUpdate();
        float w = Mathf.Clamp(_toastText.preferredWidth + 110f, 320f, 1100f);
        _toast.sizeDelta = new Vector2(w, _toast.sizeDelta.y);

        _toastSeq?.Kill();
        float y = FindToastY();
        _toast.anchoredPosition = new Vector2(0, y + 30f);
        _toastGroup.alpha = 0f;

        _toastSeq = DOTween.Sequence().SetLink(gameObject).SetUpdate(true);
        _toastSeq.Append(_toastGroup.DOFade(1f, 0.1f));
        _toastSeq.Join(_toast.DOAnchorPosY(y, 0.3f).SetEase(Ease.OutBack));
        _toastSeq.Join(_toastIcon.rectTransform.DOPunchScale(Vector3.one * 0.5f, 0.4f, 6));
        _toastSeq.AppendInterval(1.8f);
        _toastSeq.Append(_toastGroup.DOFade(0f, 0.25f));
    }

    private static UITheme.Skin SkinFor(Color c)
    {
        if (Close(c, UITheme.Red)) return UITheme.Skin.Red;
        if (Close(c, UITheme.Mint)) return UITheme.Skin.Mint;
        if (Close(c, UITheme.Orange)) return UITheme.Skin.Orange;
        if (Close(c, UITheme.Sky)) return UITheme.Skin.Navy;
        return UITheme.Skin.Orange;
    }

    private static bool Close(Color a, Color b) =>
        Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.1f;

    // ─────────────────────────────────────────────
    // ARMA (fallback)
    // ─────────────────────────────────────────────

    private void RefreshWeapon(PlayerCombat.WeaponType weapon)
    {
        if (_weaponText == null || !_weaponButton.gameObject.activeSelf) return;

        string name = weapon switch
        {
            PlayerCombat.WeaponType.Harpoon => "ARPÃO",
            PlayerCombat.WeaponType.Laser   => "LASER",
            PlayerCombat.WeaponType.Bomba   => "PULSO",
            _ => weapon.ToString().ToUpperInvariant()
        };
        Color c = weapon switch
        {
            PlayerCombat.WeaponType.Laser => UITheme.Mint,
            PlayerCombat.WeaponType.Bomba => UITheme.Sky,
            _ => UITheme.Orange
        };
        _weaponText.text = $"<size=65%><color={UITheme.Hex(UITheme.Sky)}>ARMA</color></size>\n<color={UITheme.Hex(c)}>{name}</color>";
        if (_cooldownFill != null) _cooldownFill.color = c;

        RectTransform rt = (RectTransform)_weaponButton.transform;
        rt.DOKill(true);
        rt.DOPunchScale(Vector3.one * 0.12f, 0.3f, 8).SetLink(gameObject);
    }

    private void UpdateCooldown()
    {
        if (_cooldownFill == null || _combat == null) return;
        _cooldownFill.fillAmount = 1f - _combat.CooldownPercent;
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

        float wave = Mathf.Sin(Time.unscaledTime * (lifeSev > 0.6f ? 9f : 5f));
        float pulse = 0.75f + 0.25f * Mathf.Round(wave * 2f) / 2f;

        float lifeA = lifeSev * 0.6f * pulse;
        float oxyA = oxySev * 0.55f * pulse;
        float flashA = _damageFlash * 0.45f;

        float redA = Mathf.Max(lifeA, flashA);
        Color c = redA >= oxyA ? UITheme.Red : new Color(0.15f, 0.45f, 1f);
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
                Toast("Oxigênio acabando! Volte a uma estação", UITheme.Sky, 0f);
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
            Toast("Vida baixa! Fuja e recupere-se", UITheme.Red, 0f);
        }
        if (hp > 0.5f) _warnedLifeLow = false;
    }

    // ─────────────────────────────────────────────
    // FIM DE JOGO
    // ─────────────────────────────────────────────

    private void OnGameEnded(bool won)
    {
        ShopScreen.CloseIfOpen();
        if (_pauseButton != null) _pauseButton.gameObject.SetActive(false);
        if (_weaponButton != null) _weaponButton.gameObject.SetActive(false);
    }

    /// <summary>Tela de fim de jogo com estatísticas (chamada pelo GameManager).</summary>
    public void ShowEndScreen(bool won)
    {
        if (_endPanel != null) return;

        Canvas c = UITheme.CreateOverlayCanvas("EcoDeep_End", 300, transform);
        _endPanel = c.gameObject;

        RectTransform dimRT = UITheme.Rect("Dim", c.transform);
        UITheme.Stretch(dimRT);
        var dim = dimRT.gameObject.AddComponent<Image>();
        Color ink = UITheme.Ink;
        dim.color = new Color(ink.r, ink.g, ink.b, 0f);
        dim.DOFade(0.8f, 0.4f);

        RectTransform safe = SafeAreaFitter.Create(c.transform);
        Image card = UITheme.Panel("Card", safe, UITheme.Skin.Navy);
        RectTransform crt = card.rectTransform;
        FitInParent.Add(crt);
        UITheme.Place(crt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 900));

        // Título no estilo do logo
        string title;
        string sub;
        if (won)
        {
            title = $"OCEANO <color={UITheme.Hex(UITheme.Mint)}>LIMPO!</color>";
            sub = "Você devolveu a vida ao fundo do mar.";
        }
        else
        {
            title = $"FIM DO <color={UITheme.Hex(UITheme.Red)}>MERGULHO</color>";
            sub = _life != null && _life.DiedFromOxygen
                ? "Seu oxigênio acabou. Fique de olho no tanque!"
                : "Seu traje não aguentou. Melhore a vida nas estações!";
        }

        TextMeshProUGUI t = UITheme.Text("Title", crt, title, 104, UITheme.Orange);
        UITheme.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -26), new Vector2(940, 130));

        for (int i = 0; i < 2; i++)
        {
            RectTransform bar = UITheme.Panel(i == 0 ? "BarL" : "BarR", crt, won ? UITheme.Skin.Mint : UITheme.Skin.Red).rectTransform;
            UITheme.Place(bar, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(i == 0 ? -170 : 170, -166), new Vector2(170, 35));
        }

        TextMeshProUGUI s = UITheme.Text("Sub", crt, sub, 36, UITheme.Sky);
        UITheme.Place(s.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -200), new Vector2(940, 50));

        // Painel de estatísticas (um "diário de bordo")
        Image log = UITheme.Panel("Log", crt, UITheme.Skin.Dark);
        RectTransform lrt = log.rectTransform;
        UITheme.Place(lrt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -270), new Vector2(800, 380));

        int cleared = _gm != null ? _gm.ClearedAreas : 0;
        int total = _gm != null ? _gm.TotalAreas : 0;
        var rows = new (string label, string value, int count)[]
        {
            ("Áreas limpas",        $"{cleared}/{total}",            -1),
            ("Lixo coletado",       "",                              GameStats.TrashCollected),
            ("Lixo reciclado",      "",                              GameStats.TrashRecycled),
            ("Poluição derrotada",  "",                              GameStats.EnemiesDefeated),
            ("Melhorias",           "",                              GameStats.UpgradesBought),
            ("Tempo de mergulho",   GameStats.ElapsedText,           -1),
        };

        float ry = -26f;
        float delay = 0.5f;
        foreach (var row in rows)
        {
            TextMeshProUGUI l = UITheme.Text("L", lrt, row.label.ToUpperInvariant(), 36, UITheme.Cream, TextAlignmentOptions.Left);
            UITheme.Place(l.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, ry), new Vector2(700, 50));
            TextMeshProUGUI v = UITheme.Text("V", lrt, row.count >= 0 ? "0" : row.value, 40, UITheme.Mint, TextAlignmentOptions.Right);
            UITheme.Place(v.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, ry), new Vector2(700, 50));

            // linhas aparecem uma a uma, números contando
            var lg = l.gameObject.AddComponent<CanvasGroup>();
            var vg = v.gameObject.AddComponent<CanvasGroup>();
            lg.alpha = vg.alpha = 0f;
            lg.DOFade(1f, 0.15f).SetDelay(delay).SetUpdate(true).SetLink(l.gameObject);
            vg.DOFade(1f, 0.15f).SetDelay(delay).SetUpdate(true).SetLink(v.gameObject)
              .OnStart(() => Sfx.Play(SfxType.UIClick, 0.6f, 1.2f, ignorePause: true));
            if (row.count > 0)
            {
                int target = row.count;
                int shown = 0;
                DOTween.To(() => shown, x => { shown = x; v.text = x.ToString(); }, target, 0.5f)
                       .SetDelay(delay).SetUpdate(true).SetLink(v.gameObject);
            }
            ry -= 58f;
            delay += 0.15f;
        }

        // Botões
        Button again = UITheme.Button("Again", crt, won ? "JOGAR DE NOVO" : "TENTAR DE NOVO", UITheme.Skin.Orange, () =>
        {
            if (_gm != null) _gm.OnRestartClicked();
        }, 48);
        UITheme.Place((RectTransform)again.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190, 44), new Vector2(460, 115));

        Button menu = UITheme.Button("Menu", crt, "MENU", UITheme.Skin.Mint, () =>
        {
            if (_gm != null) _gm.OnMenuClicked();
        }, 48);
        UITheme.Place((RectTransform)menu.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(270, 44), new Vector2(300, 115));

        // Entrada: o cartão "afunda" na tela e assenta
        crt.anchoredPosition = new Vector2(0, 700);
        crt.DOAnchorPosY(0f, 0.6f).SetEase(Ease.OutBack).SetUpdate(true);
        Sfx.Play(SfxType.UIOpen, ignorePause: true);
    }
}
