using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;

/// <summary>
/// Identidade visual do EcoDeep aplicada na UI gerada por código:
/// pixel art com contorno escuro, botões com "profundidade" (afundam ao apertar),
/// paleta do logo (laranja + verde-água sobre azul-marinho) e fonte pixelada do jogo.
/// </summary>
public static class UITheme
{
    // ─────────────────────────────────────────────
    // PALETA (tirada do logo EcoDeep e do cenário)
    // ─────────────────────────────────────────────

    public static readonly Color Ink       = new Color32(13, 22, 31, 255);    // contorno / sombra
    public static readonly Color Navy      = new Color32(24, 54, 72, 255);    // painéis
    public static readonly Color NavyLight = new Color32(40, 84, 108, 255);
    public static readonly Color NavyDark  = new Color32(14, 34, 48, 255);
    public static readonly Color Orange    = new Color32(255, 166, 43, 255);  // "Eco"
    public static readonly Color OrangeLt  = new Color32(255, 214, 128, 255);
    public static readonly Color OrangeDk  = new Color32(196, 104, 18, 255);
    public static readonly Color Mint      = new Color32(72, 228, 176, 255);  // "Deep"
    public static readonly Color MintLt    = new Color32(176, 255, 226, 255);
    public static readonly Color MintDk    = new Color32(28, 150, 118, 255);
    public static readonly Color Red       = new Color32(242, 84, 91, 255);
    public static readonly Color RedLt     = new Color32(255, 160, 160, 255);
    public static readonly Color RedDk     = new Color32(160, 38, 52, 255);
    public static readonly Color Cream     = new Color32(255, 246, 222, 255);  // texto claro
    public static readonly Color Sky       = new Color32(130, 196, 255, 255);  // texto secundário

    // Aliases usados pelo resto do código
    public static Color Accent   => Mint;
    public static Color Warn     => Orange;
    public static Color Danger   => Red;
    public static Color Oxygen   => Sky;
    public static Color TextMain => Cream;
    public static Color TextDim  => Sky;

    public static readonly Color Glass   = new Color32(120, 230, 255, 255);
    public static readonly Color Plastic = new Color32(255, 186, 72, 255);
    public static readonly Color Metal   = new Color32(196, 206, 220, 255);

    public static Color ForTrash(TrashItemGeneric.TypeItem t) => t switch
    {
        TrashItemGeneric.TypeItem.glass   => Glass,
        TrashItemGeneric.TypeItem.plastic => Plastic,
        TrashItemGeneric.TypeItem.metal   => Metal,
        _ => Color.white
    };

    public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    // ─────────────────────────────────────────────
    // FONTE — a fonte pixelada usada pelo jogo
    // ─────────────────────────────────────────────

    private static TMP_FontAsset _font;
    private static int _fontSceneHandle = -1;

    public static TMP_FontAsset Font
    {
        get
        {
            int handle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (_font == null || _fontSceneHandle != handle)
            {
                _fontSceneHandle = handle;
                _font = FindPixelFont();
            }
            return _font;
        }
    }

    /// <summary>Procura na cena uma fonte que não seja a padrão (LiberationSans).</summary>
    private static TMP_FontAsset FindPixelFont()
    {
        // 1) Fonte configurada em Resources/EcoDeepUISkin (Jersey 15 — tem acentos)
        var skin = UISkinAsset.Load();
        if (skin != null && skin.font != null) return skin.font;

        // 2) A fonte do HUD da cena / qualquer fonte que não seja a padrão
        TMP_FontAsset fallback = null;
        var hud = Object.FindFirstObjectByType<HUDManager>(FindObjectsInactive.Include);
        if (hud != null)
        {
            var t = hud.GetComponentInChildren<TextMeshProUGUI>(true);
            if (t != null && t.font != null && !IsDefaultFont(t.font)) return t.font;
        }

        foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.font == null) continue;
            if (!IsDefaultFont(t.font) && t.font.atlasPopulationMode == AtlasPopulationMode.Dynamic) return t.font;
            fallback = t.font;
        }
        return fallback != null ? fallback : TMP_Settings.defaultFontAsset;
    }

    public static bool IsDefaultFont(TMP_FontAsset f) =>
        f != null && f.name.StartsWith("LiberationSans");

    // Material com sombra dura (underlay sem suavização) — estilo pixel
    private static readonly Dictionary<int, Material> _shadowMats = new Dictionary<int, Material>();

    public static Material ShadowMaterial(TMP_FontAsset font)
    {
        if (font == null || font.material == null) return null;
        int id = font.GetInstanceID();
        if (_shadowMats.TryGetValue(id, out Material m) && m != null) return m;

        m = new Material(font.material) { name = font.name + " (EcoDeep Shadow)" };
        m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        m.SetColor(ShaderUtilities.ID_UnderlayColor, Ink);
        m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.9f);
        m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.9f);
        m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.6f);
        m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);
        _shadowMats[id] = m;
        return m;
    }

    /// <summary>Aplica fonte pixel + sombra dura num texto existente.</summary>
    public static void StylePixelText(TMP_Text t, bool shadow = true)
    {
        if (t == null) return;
        if (Font != null) t.font = Font;
        t.fontStyle &= ~FontStyles.Bold;
        if (shadow)
        {
            Material m = ShadowMaterial(t.font);
            if (m != null) t.fontSharedMaterial = m;
        }
        else if (t.font != null)
        {
            t.fontSharedMaterial = t.font.material;
        }
    }

    // ─────────────────────────────────────────────
    // SPRITES PIXEL ART (gerados por código)
    // ─────────────────────────────────────────────

    /// <summary>Tamanho de 1 "pixel de arte" em unidades de UI (referência 1080p).</summary>
    public const float PixelSize = 5f;
    private const float SpritePPU = 100f / PixelSize;

    public enum Skin { Navy, Orange, Mint, Red, Dark }

    private struct SkinColors
    {
        public Color fill, light, dark;
        public SkinColors(Color f, Color l, Color d) { fill = f; light = l; dark = d; }
    }

    private static SkinColors Colors(Skin s) => s switch
    {
        Skin.Orange => new SkinColors(Orange, OrangeLt, OrangeDk),
        Skin.Mint   => new SkinColors(Mint, MintLt, MintDk),
        Skin.Red    => new SkinColors(Red, RedLt, RedDk),
        Skin.Dark   => new SkinColors(NavyDark, Navy, Ink),
        _           => new SkinColors(Navy, NavyLight, NavyDark),
    };

    private static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();

    /// <summary>Painel: contorno escuro, cantos "mordidos", brilho em cima e sombra embaixo.</summary>
    public static Sprite PanelSprite(Skin skin)
    {
        string key = "panel_" + skin;
        if (_sprites.TryGetValue(key, out Sprite s) && s != null) return s;
        s = BuildBox(Colors(skin), w: 16, h: 16, depth: 2, topGap: 0);
        _sprites[key] = s;
        return s;
    }

    /// <summary>Botão com profundidade (3px de "lateral").</summary>
    public static Sprite ButtonSprite(Skin skin, bool pressed)
    {
        string key = $"btn_{skin}_{pressed}";
        if (_sprites.TryGetValue(key, out Sprite s) && s != null) return s;
        s = pressed
            ? BuildBox(Colors(skin), w: 16, h: 18, depth: 1, topGap: 2)
            : BuildBox(Colors(skin), w: 16, h: 18, depth: 3, topGap: 0);
        _sprites[key] = s;
        return s;
    }

    /// <summary>Quantas unidades de UI o rótulo desce quando o botão afunda.</summary>
    public const float PressOffset = 2f * PixelSize;

    private static Sprite BuildBox(SkinColors c, int w, int h, int depth, int topGap)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "EcoDeep_UIBox"
        };

        var px = new Color[w * h];
        int top = topGap;            // primeira linha desenhada (de cima pra baixo)
        int bottom = h - 1;          // última linha
        for (int row = 0; row < h; row++)
        {
            for (int x = 0; x < w; x++)
            {
                Color col = Color.clear;
                if (row >= top)
                {
                    bool edgeX = x == 0 || x == w - 1;
                    bool edgeY = row == top || row == bottom;
                    bool corner = edgeX && edgeY;
                    bool innerCorner = (x == 1 || x == w - 2) && (row == top + 1 || row == bottom - 1);

                    if (corner) col = Color.clear;
                    else if (edgeX || edgeY || innerCorner) col = Ink;
                    else if (row >= bottom - depth) col = c.dark;                  // lateral/sombra
                    else if (row == top + 1 || (row == top + 2 && (x == 2 || x == w - 3)))
                        col = c.light;                                              // brilho superior
                    else if (x == 1) col = Color.Lerp(c.fill, c.light, 0.45f);      // brilho lateral
                    else if (x == w - 2) col = Color.Lerp(c.fill, c.dark, 0.35f);   // sombra lateral
                    else col = c.fill;
                }
                // textura tem origem embaixo
                px[(h - 1 - row) * w + x] = col;
            }
        }

        tex.SetPixels(px);
        tex.Apply(false, true);

        // bordas do 9-slice (em texels): esquerda, baixo, direita, cima
        var border = new Vector4(4, depth + 3, 4, topGap + 4);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), SpritePPU, 0,
                             SpriteMeshType.FullRect, border);
    }

    private static Sprite _pixel;
    /// <summary>Um texel branco (para barras/trilhos).</summary>
    public static Sprite PixelSprite
    {
        get
        {
            if (_pixel != null) return _pixel;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = Color.white;
            tex.SetPixels(px);
            tex.Apply(false, true);
            _pixel = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), SpritePPU);
            return _pixel;
        }
    }

    private static Sprite _vignette;

    /// <summary>Vinheta em faixas (posterizada) com pixels grandes — combina com a arte.</summary>
    public static Sprite Vignette
    {
        get
        {
            if (_vignette != null) return _vignette;

            const int size = 96;
            const int bands = 6;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
                name = "EcoDeep_Vignette"
            };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - r) / r;
                float dy = (y + 0.5f - r) / r;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                float a = Mathf.InverseLerp(0.5f, 1f, d);
                a = Mathf.Floor(a * bands) / bands;           // faixas
                // pontilhado entre as faixas (dither 2x2)
                if (((x + y) & 1) == 0 && a > 0f) a = Mathf.Min(1f, a + 0.5f / bands);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _vignette = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _vignette;
        }
    }

    // ─────────────────────────────────────────────
    // FÁBRICA DE UI
    // ─────────────────────────────────────────────

    public static Canvas CreateOverlayCanvas(string name, int sortingOrder, Transform parent = null)
    {
        var go = new GameObject(name, typeof(RectTransform));
        if (parent != null) go.transform.SetParent(parent, false);

        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        canvas.pixelPerfect = false;

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // 1920x1080 sempre cabe inteiro

        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    public static Image Panel(string name, Transform parent, Skin skin = Skin.Navy)
    {
        RectTransform rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        ApplyPanel(img, skin);
        return img;
    }

    public static void ApplyPanel(Image img, Skin skin)
    {
        img.sprite = PanelSprite(skin);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f;
        img.color = Color.white;
    }

    public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
                                       TextAlignmentOptions align = TextAlignmentOptions.Center, bool shadow = true)
    {
        RectTransform rt = Rect(name, parent);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        StylePixelText(tmp, shadow);
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        // Nunca vaza da caixa: encolhe se precisar (telas menores, textos longos)
        tmp.enableAutoSizing = true;
        tmp.fontSizeMax = size;
        tmp.fontSizeMin = Mathf.Max(14f, size * 0.55f);
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }

    /// <summary>Botão pixel art com profundidade, som e "afundada" ao apertar.</summary>
    public static Button Button(string name, Transform parent, string label, Skin skin, System.Action onClick,
                                float fontSize = 46f)
    {
        RectTransform rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        var btn = rt.gameObject.AddComponent<Button>();
        ApplyButton(btn, img, skin);

        if (!string.IsNullOrEmpty(label))
        {
            bool darkText = skin == Skin.Orange || skin == Skin.Mint;
            TextMeshProUGUI t = Text("Label", rt, label, fontSize, darkText ? Ink : Cream, shadow: !darkText);
            Stretch(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(12, PixelSize * 3);
            t.rectTransform.offsetMax = new Vector2(-12, -PixelSize);
        }

        btn.onClick.AddListener(() =>
        {
            Sfx.Play(SfxType.UIClick, ignorePause: true);
            onClick?.Invoke();
        });
        return btn;
    }

    /// <summary>
    /// Slider pixel art: trilho escuro, preenchimento verde-água em faixas e
    /// alça de latão. Área de toque generosa pra celular.
    /// </summary>
    public static Slider PixelSlider(string name, Transform parent, float value)
    {
        RectTransform root = Rect(name, parent);
        var slider = root.gameObject.AddComponent<Slider>();

        RectTransform bg = Rect("Background", root);
        Stretch(bg);
        var bgImg = bg.gameObject.AddComponent<Image>();
        ApplyPanel(bgImg, Skin.Dark);

        RectTransform fillArea = Rect("Fill Area", root);
        Stretch(fillArea);
        fillArea.offsetMin = new Vector2(PixelSize * 3, PixelSize * 3);
        fillArea.offsetMax = new Vector2(-PixelSize * 3, -PixelSize * 3);

        RectTransform fill = Rect("Fill", fillArea);
        Stretch(fill);
        var fillImg = fill.gameObject.AddComponent<Image>();
        fillImg.sprite = DiveGearSprites.TubeFill;
        fillImg.color = Mint;
        fillImg.raycastTarget = false;

        RectTransform handleArea = Rect("Handle Slide Area", root);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(PixelSize * 4, 0);
        handleArea.offsetMax = new Vector2(-PixelSize * 4, 0);

        RectTransform handle = Rect("Handle", handleArea);
        handle.anchorMin = new Vector2(0f, 0f);
        handle.anchorMax = new Vector2(0f, 1f);
        handle.sizeDelta = new Vector2(PixelSize * 9, PixelSize * 4);
        var handleImg = handle.gameObject.AddComponent<Image>();
        handleImg.sprite = ButtonSprite(Skin.Orange, false);
        handleImg.type = Image.Type.Sliced;

        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImg;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.transition = Selectable.Transition.SpriteSwap;
        var st = slider.spriteState;
        st.pressedSprite = ButtonSprite(Skin.Orange, true);
        slider.spriteState = st;
        slider.SetValueWithoutNotify(value);

        // Navegação por toque não precisa de "selected" travado
        var nav = slider.navigation;
        nav.mode = Navigation.Mode.None;
        slider.navigation = nav;
        return slider;
    }

    /// <summary>Escala acumulada de um elemento em relação ao canvas (pra manter o pixel do mesmo tamanho).</summary>
    public static float RelativeScale(RectTransform rt)
    {
        Canvas c = rt.GetComponentInParent<Canvas>();
        if (c == null) return 1f;
        Canvas root = c.rootCanvas;
        float cs = root.transform.lossyScale.x;
        return cs <= 0f ? 1f : Mathf.Abs(rt.lossyScale.x / cs);
    }

    /// <summary>Painel pixel que mantém o tamanho do "pixel de arte" mesmo dentro de grupos escalados.</summary>
    public static void ApplyPanelScaled(Image img, Skin skin)
    {
        ApplyPanel(img, skin);
        img.pixelsPerUnitMultiplier = Mathf.Max(0.05f, RelativeScale(img.rectTransform));
    }

    /// <summary>Aplica a pele pixel (normal/apertado) num botão existente.</summary>
    public static void ApplyButton(Button btn, Image img, Skin skin)
    {
        img.sprite = ButtonSprite(skin, false);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f;
        img.color = Color.white;

        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.SpriteSwap;
        var state = btn.spriteState;
        state.pressedSprite = ButtonSprite(skin, true);
        state.selectedSprite = null;
        state.highlightedSprite = null;
        state.disabledSprite = null;
        btn.spriteState = state;

        if (btn.GetComponent<PixelButtonFeel>() == null) btn.gameObject.AddComponent<PixelButtonFeel>();
    }
}

/// <summary>
/// Feedback dos botões pixel: o rótulo afunda junto com o botão, cresce de leve
/// no hover e escurece quando desabilitado. Funciona com o jogo pausado.
/// </summary>
public class PixelButtonFeel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
{
    private RectTransform _label;
    private Vector2 _labelBase;
    private Vector3 _baseScale;
    private bool _pressed;
    private Selectable _sel;

    void Awake()
    {
        _sel = GetComponent<Selectable>();
        _baseScale = transform.localScale;
    }

    /// <summary>Define o que afunda junto com o botão (padrão: o primeiro texto filho).</summary>
    public void SetContent(RectTransform content) => _label = content;

    private bool Interactable => _sel == null || _sel.IsInteractable();

    public void OnPointerDown(PointerEventData e)
    {
        if (!Interactable) return;
        if (_label == null)
        {
            var t = GetComponentInChildren<TMP_Text>(true);
            if (t != null) _label = t.rectTransform;
        }
        _pressed = true;
        if (_label != null)
        {
            _labelBase = _label.anchoredPosition;
            _label.anchoredPosition = _labelBase + Vector2.down * UITheme.PressOffset;
        }
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (_pressed && _label != null) _label.anchoredPosition = _labelBase;
        _pressed = false;
    }

    public void OnPointerEnter(PointerEventData e)
    {
        if (!Interactable) return;
        transform.DOKill();
        transform.DOScale(_baseScale * 1.05f, 0.12f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
    }

    public void OnPointerExit(PointerEventData e)
    {
        if (_pressed && _label != null) _label.anchoredPosition = _labelBase;
        _pressed = false;
        transform.DOKill();
        transform.DOScale(_baseScale, 0.12f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
    }

    void OnDisable()
    {
        transform.DOKill();
        transform.localScale = _baseScale;
        if (_pressed && _label != null) _label.anchoredPosition = _labelBase;
        _pressed = false;
    }
}

/// <summary>Utilidades de texto seguras para IL2CPP/Android (sem depender de dados de globalização).</summary>
public static class TextUtil
{
    private const string From = "áàâãäéèêëíìîïóòôõöúùûüçñ";
    private const string To   = "aaaaaeeeeiiiiooooouuuucn";

    /// <summary>Minúsculas e sem acentos: "Oxigênio" → "oxigenio".</summary>
    public static string Simplify(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var chars = s.ToLowerInvariant().ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            int k = From.IndexOf(chars[i]);
            if (k >= 0) chars[i] = To[k];
        }
        return new string(chars);
    }
}
