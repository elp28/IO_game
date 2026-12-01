using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;

/// <summary>
/// Veste o HUD da cena com a linguagem de "equipamento de mergulho" do EcoDeep,
/// sem mudar a composição original:
///  • botões de ação viram escotilhas de latão com rebites (pressionado / desativado / recarregando)
///  • joystick vira um mostrador de sonar com manopla de válvula
///  • barras de vida/oxigênio viram tubos de manômetro com marcações e "barra fantasma"
///  • botão pequeno de troca de arma ao lado do botão de ataque
///  • área segura (notch) respeitada no celular
/// </summary>
public class HudSkin : MonoBehaviour
{
    public static HudSkin Instance { get; private set; }

    /// <summary>True quando o botão de troca de arma foi criado junto ao botão de ataque.</summary>
    public bool HasWeaponSwitch { get; private set; }

    private PlayerCombat _combat;
    private PlayerLife _life;
    private Button _attack;
    private Image _attackIcon;
    private Sprite _harpoonIcon;
    private Image _cooldown;
    private Image _readyRing;
    private float _lastCooldown;
    private Image _switchIcon;

    public static HudSkin Apply(GameObject host)
    {
        if (Instance != null) return Instance;
        var skin = host.AddComponent<HudSkin>();
        skin.Init();
        return skin;
    }

    private void Init()
    {
        Instance = this;
        _combat = FindFirstObjectByType<PlayerCombat>();
        _life = FindFirstObjectByType<PlayerLife>();
        var hud = FindFirstObjectByType<HUDManager>(FindObjectsInactive.Include);

        Canvas hudCanvas = null;
        if (hud != null && hud.LifeFill != null) hudCanvas = hud.LifeFill.canvas != null ? hud.LifeFill.canvas.rootCanvas : null;

        // Ordem importa: área segura primeiro (move os filhos), depois o resto
        if (hudCanvas != null) FrameHud(hudCanvas);
        if (hud != null) SkinBars(hud);
        SkinActionButtons();
        SkinJoystick();

        if (_combat != null) _combat.WeaponChanged += OnWeaponChanged;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_combat != null) _combat.WeaponChanged -= OnWeaponChanged;
    }

    // ─────────────────────────────────────────────
    // ÁREA SEGURA
    // ─────────────────────────────────────────────

    /// <summary>
    /// Enquadra o HUD da cena para qualquer celular:
    ///  1. tudo vai para dentro da área segura (notch / câmera furada)
    ///  2. barras, mochila, botões e joystick são presos ao canto mais próximo
    ///  3. painéis de fundo passam a cobrir a tela inteira
    ///  4. o canvas passa a escalar em modo "Expand" (1920×1080 sempre cabe)
    /// Em 16:9 o resultado é idêntico ao layout original.
    /// </summary>
    private static void FrameHud(Canvas canvas)
    {
        RectTransform root = (RectTransform)canvas.transform;

        // 1) área segura
        RectTransform safe = SafeAreaFitter.Create(canvas.transform);
        var kids = new List<Transform>();
        foreach (Transform c in canvas.transform) if (c != safe) kids.Add(c);
        safe.SetAsFirstSibling();
        foreach (var k in kids) k.SetParent(safe, false);

        // 2a) joystick primeiro — na cena ele é filho do grupo de botões da direita,
        //     mas precisa ficar preso no canto esquerdo
        var joy = Object.FindFirstObjectByType<Joystick>(FindObjectsInactive.Include);
        if (joy != null && joy.GetComponentInParent<Canvas>() != null &&
            joy.GetComponentInParent<Canvas>().rootCanvas == canvas)
        {
            ScreenFit.PinToNearestCorner((RectTransform)joy.transform, safe);
        }

        // 2b) grupos do HUD (filhos diretos, ancorados no meio e longe do centro)
        var groups = new List<RectTransform>();
        foreach (Transform c in safe) if (c is RectTransform rt) groups.Add(rt);
        foreach (var rt in groups)
        {
            if (joy != null && rt == joy.transform) continue;
            if (!ScreenFit.IsCenterAnchored(rt) || ScreenFit.IsFullScreenSized(rt)) continue;

            Vector3 cl = safe.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
            bool farX = Mathf.Abs(cl.x) > ScreenFit.Reference.x * 0.12f;
            bool farY = Mathf.Abs(cl.y) > ScreenFit.Reference.y * 0.12f;
            if (farX || farY) ScreenFit.PinToNearestCorner(rt, safe);
        }

        // 3) painéis de fundo (ex.: loja) cobrem a tela toda em qualquer proporção
        foreach (var rt in root.GetComponentsInChildren<RectTransform>(true))
            if (rt != root && rt.GetComponent<Canvas>() == null && ScreenFit.IsFullScreenSized(rt) && rt.GetComponent<FillRootCanvas>() == null)
                rt.gameObject.AddComponent<FillRootCanvas>();

        // 4) escala que nunca corta a área de referência
        ScreenFit.UseExpand(canvas);
    }

    // ─────────────────────────────────────────────
    // BARRAS (tubos de manômetro)
    // ─────────────────────────────────────────────

    private void SkinBars(HUDManager hud)
    {
        Image lifeTrail = SkinBar(hud.LifeFill, false);
        Image oxyTrail = SkinBar(hud.OxygenFill, true);
        hud.AttachTrails(lifeTrail, oxyTrail);
    }

    private Image SkinBar(Image fill, bool oxygen)
    {
        if (fill == null) return null;
        RectTransform frt = fill.rectTransform;
        Transform parent = frt.parent;

        // moldura escura (o fundo branco liso original)
        Image frame = parent != null ? parent.GetComponent<Image>() : null;
        if (frame != null) UITheme.ApplyPanelScaled(frame, UITheme.Skin.Dark);

        // tubo vazio (atrás de tudo)
        Image track = CloneRect("Tube", frt, parent, frt.GetSiblingIndex());
        track.sprite = DiveGearSprites.TubeFill;
        track.color = new Color32(10, 26, 38, 255);

        // barra fantasma (mostra o dano/oxigênio perdido)
        Image trail = CloneRect("Trail", frt, parent, frt.GetSiblingIndex());
        trail.sprite = DiveGearSprites.TubeFill;
        trail.type = Image.Type.Filled;
        trail.fillMethod = fill.fillMethod;
        trail.fillOrigin = fill.fillOrigin;
        trail.fillAmount = fill.fillAmount;
        trail.color = oxygen ? new Color(0.85f, 0.95f, 1f, 0.55f) : new Color(1f, 0.93f, 0.82f, 0.8f);

        // preenchimento com sombreado em faixas
        fill.sprite = DiveGearSprites.TubeFill;
        fill.type = Image.Type.Filled;

        // vidro: marcações e reflexo por cima
        Image glassRoot = CloneRect("Glass", frt, parent, frt.GetSiblingIndex() + 1);
        glassRoot.color = Color.clear;
        RectTransform g = glassRoot.rectTransform;
        float texel = UITheme.PixelSize / Mathf.Max(0.05f, UITheme.RelativeScale(frt));

        for (int i = 1; i < 10; i++)
        {
            bool major = i == 5;
            RectTransform tick = UITheme.Rect("Tick", g);
            tick.anchorMin = new Vector2(i / 10f, major ? 0f : 0.45f);
            tick.anchorMax = new Vector2(i / 10f, 1f);
            tick.sizeDelta = new Vector2(texel, 0f);
            var img = tick.gameObject.AddComponent<Image>();
            img.sprite = UITheme.PixelSprite;
            img.color = new Color(0.05f, 0.09f, 0.12f, major ? 0.5f : 0.35f);
            img.raycastTarget = false;
        }

        RectTransform shine = UITheme.Rect("Shine", g);
        shine.anchorMin = new Vector2(0f, 1f);
        shine.anchorMax = new Vector2(1f, 1f);
        shine.pivot = new Vector2(0.5f, 1f);
        shine.offsetMin = new Vector2(texel * 2f, -texel * 3f);
        shine.offsetMax = new Vector2(-texel * 2f, -texel * 2f);
        var shineImg = shine.gameObject.AddComponent<Image>();
        shineImg.sprite = UITheme.PixelSprite;
        shineImg.color = new Color(1f, 1f, 1f, 0.28f);
        shineImg.raycastTarget = false;

        // brilho que corre pelo vidro de vez em quando
        var sweep = shine.gameObject.AddComponent<GlassSweep>();
        sweep.texel = texel;

        // bolhinhas saindo do ícone do oxigênio
        if (oxygen && parent != null)
        {
            foreach (Transform sib in parent)
            {
                if (sib.name.ToLowerInvariant().Contains("icon"))
                {
                    var b = sib.gameObject.AddComponent<IconBubbler>();
                    b.life = _life;
                    break;
                }
            }
        }

        return trail;
    }

    private static Image CloneRect(string name, RectTransform src, Transform parent, int siblingIndex)
    {
        RectTransform rt = UITheme.Rect(name, parent);
        rt.anchorMin = src.anchorMin;
        rt.anchorMax = src.anchorMax;
        rt.pivot = src.pivot;
        rt.anchoredPosition = src.anchoredPosition;
        rt.sizeDelta = src.sizeDelta;
        rt.localScale = src.localScale;
        rt.localRotation = src.localRotation;
        rt.SetSiblingIndex(siblingIndex);
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    // ─────────────────────────────────────────────
    // BOTÕES DE AÇÃO (escotilhas)
    // ─────────────────────────────────────────────

    private void SkinActionButtons()
    {
        Button attack = null, station = null;
        foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
            {
                string m = b.onClick.GetPersistentMethodName(i);
                if (m == "Shoot" && attack == null) attack = b;
                if (m == "OpenShop" && station == null) station = b;
            }
        }

        if (station != null) Porthole(station, DiveGearSprites.Rim.Mint, out _);

        if (attack != null)
        {
            _attack = attack;
            Porthole(attack, DiveGearSprites.Rim.Brass, out _attackIcon);
            if (_attackIcon != null) _harpoonIcon = _attackIcon.sprite;

            // recarga: sombra radial que "desenrola" sobre o vidro
            _cooldown = Overlay(attack.transform, "Cooldown", DiveGearSprites.Disc, new Color(0.03f, 0.07f, 0.1f, 0.65f));
            _cooldown.type = Image.Type.Filled;
            _cooldown.fillMethod = Image.FillMethod.Radial360;
            _cooldown.fillOrigin = (int)Image.Origin360.Top;
            _cooldown.fillClockwise = false;
            _cooldown.fillAmount = 0f;

            _readyRing = Overlay(attack.transform, "Ready", DiveGearSprites.ReadyRing, new Color(1f, 0.84f, 0.5f, 0f));

            CreateWeaponSwitch(attack, station);
            OnWeaponChanged(_combat != null ? _combat.currentWeapon : PlayerCombat.WeaponType.Harpoon);
        }
    }

    private static void Porthole(Button b, DiveGearSprites.Rim rim, out Image icon)
    {
        icon = null;
        Image img = b.targetGraphic as Image;
        if (img == null) img = b.GetComponent<Image>();
        if (img == null) return;

        Color keep = img.color;
        img.sprite = DiveGearSprites.Porthole(rim, false);
        img.type = Image.Type.Simple;
        img.preserveAspect = true;
        img.color = new Color(1f, 1f, 1f, keep.a);

        b.transition = Selectable.Transition.SpriteSwap;
        var st = b.spriteState;
        st.pressedSprite = DiveGearSprites.Porthole(rim, true);
        st.disabledSprite = DiveGearSprites.Porthole(DiveGearSprites.Rim.Disabled, false);
        st.highlightedSprite = null;
        st.selectedSprite = null;
        b.spriteState = st;

        // ícone = primeira imagem filha
        foreach (Transform c in b.transform)
        {
            var ci = c.GetComponent<Image>();
            if (ci != null) { icon = ci; break; }
        }

        var feel = b.gameObject.GetComponent<PortholeFeel>();
        if (feel == null) feel = b.gameObject.AddComponent<PortholeFeel>();
        feel.icon = icon != null ? icon.rectTransform : null;
    }

    private static Image Overlay(Transform parent, string name, Sprite sprite, Color color)
    {
        RectTransform rt = UITheme.Rect(name, parent);
        UITheme.Stretch(rt);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private void CreateWeaponSwitch(Button attack, Button station)
    {
        if (_combat == null) return;

        var art = (RectTransform)attack.transform;
        RectTransform rt = UITheme.Rect("WeaponSwitch", art.parent);
        rt.anchorMin = art.anchorMin;
        rt.anchorMax = art.anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localScale = Vector3.one;

        float size = Mathf.Max(80f, Mathf.Min(art.rect.width, art.rect.height) * 0.62f);
        rt.sizeDelta = new Vector2(size, size);

        // acima do botão de ataque; se bater na estação, vai pro lado esquerdo
        Vector2 above = art.anchoredPosition + new Vector2(0f, art.rect.height * 0.5f + size * 0.5f + 16f);
        rt.anchoredPosition = above;
        if (station != null && Overlaps(rt, (RectTransform)station.transform))
            rt.anchoredPosition = art.anchoredPosition + new Vector2(-(art.rect.width * 0.5f + size * 0.5f + 16f), 0f);

        var img = rt.gameObject.AddComponent<Image>();
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => _combat.SwitchToNextWeapon());
        Porthole(btn, DiveGearSprites.Rim.Navy, out _);

        RectTransform iconRT = UITheme.Rect("Icon", rt);
        iconRT.anchorMin = iconRT.anchorMax = new Vector2(0.5f, 0.5f);
        iconRT.sizeDelta = new Vector2(size * 0.52f, size * 0.52f);
        _switchIcon = iconRT.gameObject.AddComponent<Image>();
        _switchIcon.preserveAspect = true;
        _switchIcon.raycastTarget = false;
        rt.GetComponent<PortholeFeel>().icon = iconRT;

        TextMeshProUGUI label = UITheme.Text("Label", rt, "TROCAR", 26, UITheme.Cream);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        label.rectTransform.pivot = new Vector2(0.5f, 1f);
        label.rectTransform.anchoredPosition = new Vector2(0f, 4f);
        label.rectTransform.sizeDelta = new Vector2(size * 1.6f, 30f);

        HasWeaponSwitch = true;
    }

    private static bool Overlaps(RectTransform a, RectTransform b)
    {
        Vector3[] ca = new Vector3[4], cb = new Vector3[4];
        a.GetWorldCorners(ca);
        b.GetWorldCorners(cb);
        Rect ra = new Rect(ca[0].x, ca[0].y, ca[2].x - ca[0].x, ca[2].y - ca[0].y);
        Rect rb = new Rect(cb[0].x, cb[0].y, cb[2].x - cb[0].x, cb[2].y - cb[0].y);
        return ra.Overlaps(rb);
    }

    private Sprite IconFor(PlayerCombat.WeaponType w) => w switch
    {
        PlayerCombat.WeaponType.Laser => DiveGearSprites.LaserIcon,
        PlayerCombat.WeaponType.Bomba => DiveGearSprites.PulseIcon,
        _ => _harpoonIcon != null ? _harpoonIcon : DiveGearSprites.LaserIcon
    };

    private void OnWeaponChanged(PlayerCombat.WeaponType w)
    {
        if (_attackIcon != null)
        {
            _attackIcon.sprite = IconFor(w);
            _attackIcon.preserveAspect = true;
            _attackIcon.rectTransform.DOKill(true);
            _attackIcon.rectTransform.DOPunchRotation(new Vector3(0, 0, 25f), 0.35f, 8).SetLink(_attackIcon.gameObject);
        }

        if (_switchIcon != null)
        {
            int count = System.Enum.GetValues(typeof(PlayerCombat.WeaponType)).Length;
            var next = (PlayerCombat.WeaponType)(((int)w + 1) % count);
            _switchIcon.sprite = IconFor(next);
            _switchIcon.color = new Color(1f, 1f, 1f, 0.85f);
        }
    }

    // ─────────────────────────────────────────────
    // JOYSTICK (sonar)
    // ─────────────────────────────────────────────

    private void SkinJoystick()
    {
        var joy = FindFirstObjectByType<Joystick>(FindObjectsInactive.Include);
        if (joy == null) return;

        Image handle = null, background = null;
        foreach (var img in joy.GetComponentsInChildren<Image>(true))
        {
            if (img.transform == joy.transform) continue;
            Image parentImg = img.transform.parent != null ? img.transform.parent.GetComponent<Image>() : null;
            if (parentImg != null && parentImg.transform != joy.transform)
            {
                handle = img;
                background = parentImg;
                break;
            }
        }
        if (background == null || handle == null) return;

        background.sprite = DiveGearSprites.SonarDial;
        background.type = Image.Type.Simple;
        background.preserveAspect = true;
        background.color = Color.white;

        handle.sprite = DiveGearSprites.ValveKnob;
        handle.type = Image.Type.Simple;
        handle.preserveAspect = true;
        handle.color = Color.white;

        var juice = joy.gameObject.AddComponent<SonarJoystickJuice>();
        juice.Setup(joy, background, handle);
    }

    // ─────────────────────────────────────────────
    // RECARGA DA ARMA
    // ─────────────────────────────────────────────

    void Update()
    {
        if (_cooldown == null || _combat == null) return;

        float cd = _combat.CooldownPercent;
        _cooldown.fillAmount = cd;

        // acabou de recarregar → anel de "pronto"
        if (_lastCooldown > 0.05f && cd <= 0.001f && _readyRing != null)
        {
            RectTransform r = _readyRing.rectTransform;
            r.DOKill();
            _readyRing.DOKill();
            r.localScale = Vector3.one;
            _readyRing.color = new Color(1f, 0.84f, 0.5f, 0.9f);
            r.DOScale(1.28f, 0.3f).SetEase(Ease.OutQuad).SetLink(r.gameObject);
            _readyRing.DOFade(0f, 0.3f).SetLink(r.gameObject);
        }
        _lastCooldown = cd;
    }
}

/// <summary>Botão-escotilha: o ícone afunda 1 pixel ao apertar e dá um "tranco" ao soltar.</summary>
public class PortholeFeel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public RectTransform icon;
    private Vector2 _iconBase;
    private bool _down;
    private Selectable _sel;
    private bool _wasInteractable;
    private Tween _attention;
    private Vector3 _baseScale = Vector3.one;

    void Awake()
    {
        _baseScale = transform.localScale;
        _sel = GetComponent<Selectable>();
        _wasInteractable = _sel == null || _sel.interactable;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (_sel != null && !_sel.IsInteractable()) return;
        _down = true;
        if (icon != null)
        {
            _iconBase = icon.anchoredPosition;
            icon.anchoredPosition = _iconBase + Vector2.down * UITheme.PixelSize;
        }
        transform.DOKill(true);
        transform.DOScale(_baseScale * 0.94f, 0.06f).SetUpdate(true).SetLink(gameObject);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (!_down) return;
        _down = false;
        if (icon != null) icon.anchoredPosition = _iconBase;
        transform.DOKill(true);
        transform.localScale = _baseScale;
        transform.DOPunchScale(_baseScale * 0.12f, 0.25f, 6).SetUpdate(true).SetLink(gameObject);
    }

    void Update()
    {
        // Quando o botão "acorda" (ex.: chegou na estação), pulsa o ícone pra chamar atenção
        bool now = _sel == null || _sel.interactable;
        if (now == _wasInteractable) return;
        _wasInteractable = now;

        _attention?.Kill();
        if (icon == null) return;
        icon.localScale = Vector3.one;
        if (now)
            _attention = icon.DOScale(1.12f, 0.45f).SetEase(Ease.InOutSine).SetLoops(6, LoopType.Yoyo).SetLink(icon.gameObject);
    }

    void OnDisable()
    {
        _attention?.Kill();
        if (icon != null) icon.localScale = Vector3.one;
        if (_down && icon != null) icon.anchoredPosition = _iconBase;
        _down = false;
        transform.localScale = _baseScale;
    }
}

/// <summary>Sonar ganha vida: "ping" ao tocar, manopla cresce com a força do toque.</summary>
public class SonarJoystickJuice : MonoBehaviour
{
    private Joystick _joy;
    private Image _bg, _handle;
    private bool _active;
    private float _nextPing;

    public void Setup(Joystick joy, Image bg, Image handle)
    {
        _joy = joy;
        _bg = bg;
        _handle = handle;
    }

    void Update()
    {
        if (_joy == null || _bg == null || _handle == null) return;

        float mag = _joy.Direction.magnitude;
        bool active = mag > 0.05f;

        float s = 1f + 0.12f * mag;
        _handle.rectTransform.localScale = Vector3.Lerp(_handle.rectTransform.localScale, new Vector3(s, s, 1f), Time.unscaledDeltaTime * 14f);

        Color c = _bg.color;
        c.a = Mathf.MoveTowards(c.a, active ? 1f : 0.8f, Time.unscaledDeltaTime * 4f);
        _bg.color = c;

        if (active && (!_active || Time.unscaledTime >= _nextPing))
        {
            _nextPing = Time.unscaledTime + 1.4f;
            Ping();
        }
        _active = active;
    }

    private void Ping()
    {
        RectTransform rt = UITheme.Rect("Ping", _bg.transform);
        UITheme.Stretch(rt);
        rt.SetAsFirstSibling();
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = DiveGearSprites.ReadyRing;
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.color = new Color(UITheme.Mint.r, UITheme.Mint.g, UITheme.Mint.b, 0.7f);
        rt.localScale = Vector3.one * 0.3f;
        rt.DOScale(1f, 0.9f).SetEase(Ease.OutQuad).SetLink(rt.gameObject);
        img.DOFade(0f, 0.9f).SetEase(Ease.InQuad).SetLink(rt.gameObject).OnComplete(() => Destroy(rt.gameObject));
    }
}

/// <summary>Reflexo que atravessa o vidro do tubo de tempos em tempos.</summary>
public class GlassSweep : MonoBehaviour
{
    public float texel = 5f;
    private RectTransform _glint;
    private float _next;

    void Start()
    {
        _glint = UITheme.Rect("Glint", transform.parent);
        _glint.anchorMin = new Vector2(0f, 0f);
        _glint.anchorMax = new Vector2(0f, 1f);
        _glint.pivot = new Vector2(0.5f, 0.5f);
        _glint.sizeDelta = new Vector2(texel * 2f, -texel * 2f);
        var img = _glint.gameObject.AddComponent<Image>();
        img.sprite = UITheme.PixelSprite;
        img.color = new Color(1f, 1f, 1f, 0f);
        img.raycastTarget = false;
        _next = Time.unscaledTime + Random.Range(2f, 5f);
    }

    void Update()
    {
        if (_glint == null || Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Random.Range(5f, 9f);

        var parent = (RectTransform)_glint.parent;
        float w = parent.rect.width;
        var img = _glint.GetComponent<Image>();
        _glint.anchoredPosition = new Vector2(0f, 0f);
        img.color = new Color(1f, 1f, 1f, 0.35f);
        _glint.DOAnchorPosX(w, 0.6f).SetEase(Ease.InOutQuad).SetLink(_glint.gameObject);
        img.DOFade(0f, 0.6f).SetEase(Ease.InQuad).SetLink(_glint.gameObject);
    }
}

/// <summary>Bolhinhas escapando do ícone de oxigênio (mais rápido quando está acabando).</summary>
public class IconBubbler : MonoBehaviour
{
    public PlayerLife life;
    private float _next;

    void Update()
    {
        if (life == null || life.IsDead || life.IsAtStation) return;
        if (Time.time < _next) return;

        float oxy = life.oxygenPercent;
        _next = Time.time + Mathf.Lerp(0.5f, 2.2f, oxy) * Random.Range(0.8f, 1.2f);

        var rt = UITheme.Rect("Bubble", transform);
        rt.anchorMin = rt.anchorMax = new Vector2(Random.Range(0.4f, 0.7f), 0.85f);
        float size = 9f * (Random.value < 0.7f ? 2f : 3f);
        rt.sizeDelta = new Vector2(size, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = FX.BubbleSprite;
        img.raycastTarget = false;
        img.color = new Color(0.8f, 0.95f, 1f, 0.9f);

        float rise = Random.Range(50f, 80f);
        rt.DOAnchorPosY(rise, 1.1f).SetEase(Ease.OutQuad).SetLink(rt.gameObject);
        rt.DOAnchorPosX(Random.Range(-10f, 10f), 1.1f).SetLink(rt.gameObject);
        img.DOFade(0f, 1.1f).SetEase(Ease.InQuad).SetLink(rt.gameObject).OnComplete(() => Destroy(rt.gameObject));
    }
}
