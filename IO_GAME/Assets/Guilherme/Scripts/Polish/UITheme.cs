using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;

/// <summary>
/// Paleta, fonte e "fábrica" de elementos de UI gerados por código
/// (painéis arredondados, botões, textos) — mantém tudo com a mesma cara.
/// </summary>
public static class UITheme
{
    // ─────────────────────────────────────────────
    // PALETA (oceano profundo + acentos vivos)
    // ─────────────────────────────────────────────

    public static readonly Color Deep      = new Color32(8, 24, 44, 235);
    public static readonly Color DeepSoft  = new Color32(14, 40, 66, 230);
    public static readonly Color Accent    = new Color32(56, 220, 190, 255);   // verde-água
    public static readonly Color AccentDark= new Color32(22, 140, 125, 255);
    public static readonly Color Warn      = new Color32(255, 196, 64, 255);
    public static readonly Color Danger    = new Color32(255, 84, 96, 255);
    public static readonly Color Oxygen    = new Color32(90, 190, 255, 255);
    public static readonly Color TextMain  = new Color32(236, 248, 255, 255);
    public static readonly Color TextDim   = new Color32(160, 196, 214, 255);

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

    // ─────────────────────────────────────────────
    // FONTE — reaproveita a fonte usada no HUD da cena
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
                var hud = Object.FindFirstObjectByType<HUDManager>(FindObjectsInactive.Include);
                TMP_Text sample = hud != null ? hud.GetComponentInChildren<TextMeshProUGUI>(true) : null;
                if (sample == null) sample = Object.FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
                _font = sample != null ? sample.font : TMP_Settings.defaultFontAsset;
            }
            return _font;
        }
    }

    // ─────────────────────────────────────────────
    // SPRITES PROCEDURAIS
    // ─────────────────────────────────────────────

    private static Sprite _rounded;
    private static Sprite _vignette;

    /// <summary>Retângulo arredondado 9-sliced (borda de 24px).</summary>
    public static Sprite Rounded
    {
        get
        {
            if (_rounded != null) return _rounded;

            const int size = 64;
            const float radius = 24f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "UI_Rounded"
            };

            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                float a = Mathf.Clamp01(radius - d + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);

            _rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                     SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
            return _rounded;
        }
    }

    /// <summary>Gradiente radial: transparente no centro, opaco nas bordas.</summary>
    public static Sprite Vignette
    {
        get
        {
            if (_vignette != null) return _vignette;

            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "UI_Vignette"
            };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - r) / r;
                float dy = (y + 0.5f - r) / r;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d));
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

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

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

    public static Image Panel(string name, Transform parent, Color color)
    {
        RectTransform rt = Rect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = Rounded;
        img.type = Image.Type.Sliced;
        img.color = color;
        return img;
    }

    public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
                                       TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        RectTransform rt = Rect(name, parent);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (Font != null) tmp.font = Font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.fontStyle = FontStyles.Bold;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }

    public static Button Button(string name, Transform parent, string label, Color color, System.Action onClick,
                                float fontSize = 44f)
    {
        Image bg = Panel(name, parent, color);
        var btn = bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;

        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
        colors.fadeDuration = 0.08f;
        btn.colors = colors;

        if (!string.IsNullOrEmpty(label))
        {
            TextMeshProUGUI t = Text("Label", bg.transform, label, fontSize, TextMain);
            Stretch(t.rectTransform);
        }

        btn.onClick.AddListener(() =>
        {
            Sfx.Play(SfxType.UIClick, ignorePause: true);
            onClick?.Invoke();
        });

        bg.gameObject.AddComponent<UIPunchOnPress>();
        return btn;
    }
}

/// <summary>Pequeno "squash" ao apertar/soltar — funciona com o jogo pausado.</summary>
public class UIPunchOnPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private Vector3 _base = Vector3.one;
    private bool _captured;

    void Awake()
    {
        _base = transform.localScale;
        _captured = true;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (!_captured) _base = transform.localScale;
        transform.DOKill();
        transform.DOScale(_base * 0.92f, 0.08f).SetUpdate(true);
    }

    public void OnPointerUp(PointerEventData e)
    {
        transform.DOKill();
        transform.DOScale(_base, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);
    }

    public void OnPointerExit(PointerEventData e)
    {
        transform.DOKill();
        transform.DOScale(_base, 0.15f).SetUpdate(true);
    }

    void OnDisable()
    {
        transform.DOKill();
        transform.localScale = _base;
    }
}
