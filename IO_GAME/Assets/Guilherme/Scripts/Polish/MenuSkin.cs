using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using DG.Tweening;

/// <summary>
/// Veste o menu principal com a identidade do EcoDeep (pixel art, laranja + verde-água
/// sobre azul-marinho) sem mexer na cena: os botões continuam chamando exatamente
/// as mesmas ações configuradas no Inspector.
///
///  • botões pixel com profundidade, empilhados e centralizados sob o logo
///  • fonte pixelada com acentos em todos os textos
///  • painel de Opções e sliders no mesmo estilo
///  • bolhas subindo, logo "boiando", slogan e entrada animada
///  • tela de Créditos (o botão antes não fazia nada)
///
/// Criado automaticamente pelo GameplayBootstrap em cenas com MainMenuManager.
/// </summary>
public class MenuSkin : MonoBehaviour
{
    // ── Edite aqui os créditos ──────────────────────────────
    private static readonly string[] CreditLines =
    {
        "<color=#FFA62B>EQUIPE</color>",
        "Erick  •  Francisco  •  Guilherme  •  Neckel",
        "",
        "<color=#48E4B0>ARTE</color>",
        "Underwater Diving — pixelgameart.org",
        "",
        "<color=#48E4B0>SONS</color>",
        "Dragon Studio  •  SoundReality",
    };
    // ────────────────────────────────────────────────────────

    private RectTransform _canvasRT;
    private GameObject _credits;
    private CanvasGroup _creditsGroup;
    private RectTransform _creditsCard;

    void Start()
    {
        MainMenuManager manager = FindFirstObjectByType<MainMenuManager>(FindObjectsInactive.Include);
        Canvas canvas = manager != null ? manager.GetComponentInParent<Canvas>() : null;
        if (canvas == null)
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.isRootCanvas && c.GetComponentInChildren<Button>(true) != null) { canvas = c; break; }
        }
        if (canvas == null) return;
        _canvasRT = (RectTransform)canvas.transform;
        ScreenFit.UseExpand(canvas);   // 1920x1080 sempre cabe inteiro, em qualquer celular

        StyleAllTexts(canvas.transform);
        DecorateLogo(canvas.transform);
        StyleMainButtons(canvas.transform);
        BuildBubbles(canvas);
        // Canvas próprio por cima de tudo (o logo é um SpriteRenderer com ordem alta)
        BuildCredits(UITheme.CreateOverlayCanvas("EcoDeep_Credits", 500).transform);
    }

    // ─────────────────────────────────────────────
    // TEXTOS
    // ─────────────────────────────────────────────

    private static void StyleAllTexts(Transform root)
    {
        foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            UITheme.StylePixelText(t);
    }

    // ─────────────────────────────────────────────
    // BOTÕES PRINCIPAIS
    // ─────────────────────────────────────────────

    private enum Role { Play, Options, Credits, Quit, Close, Other }

    private static Role RoleOf(Button b)
    {
        var t = b.GetComponentInChildren<TMP_Text>(true);
        string s = Normalize(t != null ? t.text : b.name);
        if (s.Contains("jogar") || s.Contains("play") || s.Contains("iniciar")) return Role.Play;
        if (s.Contains("opc") || s.Contains("option") || s.Contains("config")) return Role.Options;
        if (s.Contains("credit")) return Role.Credits;
        if (s.Contains("sair") || s.Contains("quit") || s.Contains("exit")) return Role.Quit;
        if (s.Trim() == "x" || s.Contains("fechar") || s.Contains("voltar")) return Role.Close;
        return Role.Other;
    }

    private void StyleMainButtons(Transform root)
    {
        var main = new Dictionary<Role, Button>();
        foreach (var b in root.GetComponentsInChildren<Button>(true))
        {
            Role r = RoleOf(b);
            if (r == Role.Play || r == Role.Options || r == Role.Credits || r == Role.Quit)
                if (!main.ContainsKey(r)) main[r] = b;
        }

        // Pilha centralizada sob o logo (posições na referência 1920x1080)
        var order = new (Role role, string label, UITheme.Skin skin, Vector2 size, float y, float font)[]
        {
            (Role.Play,    "JOGAR",    UITheme.Skin.Orange, new Vector2(520, 150),  20f, 84f),
            (Role.Options, "OPÇÕES",   UITheme.Skin.Mint,   new Vector2(440, 115), -140f, 60f),
            (Role.Credits, "CRÉDITOS", UITheme.Skin.Navy,   new Vector2(440, 115), -270f, 60f),
            (Role.Quit,    "SAIR",     UITheme.Skin.Red,    new Vector2(440, 115), -400f, 60f),
        };

        int i = 0;
        foreach (var entry in order)
        {
            if (!main.TryGetValue(entry.role, out Button b)) continue;

            SkinButton(b, entry.skin, entry.label, entry.font);

            RectTransform rt = (RectTransform)b.transform;
            rt.sizeDelta = entry.size;
            rt.anchoredPosition = CanvasToLocal(rt, new Vector2(0f, entry.y));

            // Entrada em cascata
            rt.localScale = Vector3.zero;
            rt.DOScale(Vector3.one, 0.45f).SetDelay(0.25f + i * 0.09f).SetEase(Ease.OutBack).SetLink(b.gameObject);
            i++;
        }

        // JOGAR → transição "inundação" para a próxima cena do build
        if (main.TryGetValue(Role.Play, out Button play))
        {
            int next = SceneManager.GetActiveScene().buildIndex + 1;
            if (next <= 0 || next >= SceneManager.sceneCountInBuildSettings) next = 1;
            Redirect(play, () => PixelTransition.LoadScene(next));
        }

        // OPÇÕES → painel novo (volume geral, música, efeitos, tremor)
        if (main.TryGetValue(Role.Options, out Button options))
            Redirect(options, () => OptionsPanel.Open());

        if (main.TryGetValue(Role.Credits, out Button credits))
            Redirect(credits, OpenCredits);

        // Som de clique em todos os botões do menu
        foreach (var b in main.Values)
            b.onClick.AddListener(() => Sfx.Play(SfxType.UIClick, ignorePause: true));
    }

    /// <summary>
    /// Desliga as ações configuradas no Inspector deste botão e usa a nossa no lugar
    /// (a cena continua intacta; nada é apagado).
    /// </summary>
    private static void Redirect(Button b, UnityEngine.Events.UnityAction action)
    {
        for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
            b.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
        b.onClick.AddListener(action);
    }

    void Update()
    {
        // Esc / botão voltar do Android fecha os créditos
        if (_credits != null && _credits.activeSelf && Input.GetKeyDown(KeyCode.Escape)) CloseCredits();
    }

    /// <summary>Aplica a pele pixel num botão da cena mantendo as ações dele.</summary>
    private static void SkinButton(Button b, UITheme.Skin skin, string label, float fontSize)
    {
        // O animador antigo brigaria com o nosso pela escala
        var oldAnim = b.GetComponent<UIButtonAnimator>();
        if (oldAnim != null) oldAnim.enabled = false;

        Image img = b.targetGraphic as Image;
        if (img == null) img = b.GetComponent<Image>();
        if (img == null) img = b.gameObject.AddComponent<Image>();
        UITheme.ApplyButton(b, img, skin);

        TMP_Text t = b.GetComponentInChildren<TMP_Text>(true);
        if (t == null) return;

        bool darkText = skin == UITheme.Skin.Orange || skin == UITheme.Skin.Mint;
        UITheme.StylePixelText(t, shadow: !darkText);
        if (!string.IsNullOrEmpty(label)) t.text = label;
        t.color = darkText ? UITheme.Ink : UITheme.Cream;
        t.alignment = TextAlignmentOptions.Center;
        t.enableAutoSizing = true;
        t.fontSizeMax = fontSize;
        t.fontSizeMin = 18f;
        t.textWrappingMode = TextWrappingModes.NoWrap;

        RectTransform lrt = t.rectTransform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(16, UITheme.PixelSize * 3);
        lrt.offsetMax = new Vector2(-16, -UITheme.PixelSize);
    }

    /// <summary>Converte uma posição no espaço do canvas pro espaço do pai do elemento.</summary>
    private Vector2 CanvasToLocal(RectTransform rt, Vector2 canvasPos)
    {
        Vector2 offset = Vector2.zero;
        Transform p = rt.parent;
        while (p != null && p != _canvasRT)
        {
            if (p is RectTransform prt) offset += prt.anchoredPosition;
            p = p.parent;
        }
        return canvasPos - offset;
    }

    // ─────────────────────────────────────────────
    // LOGO, BOLHAS
    // ─────────────────────────────────────────────

    private SpriteRenderer _logo;

    private void DecorateLogo(Transform root)
    {
        // O logo é um SpriteRenderer filho do canvas ("title-screen")
        var renderers = root.GetComponentsInChildren<SpriteRenderer>(true);
        System.Array.Sort(renderers, (a, b) => (b.name.Contains("title") ? 1 : 0).CompareTo(a.name.Contains("title") ? 1 : 0));
        foreach (var sr in renderers)
        {
            Transform t = sr.transform;
            float baseY = t.localPosition.y;
            Vector3 baseScale = t.localScale;

            // entrada com quique + "boiando" na água
            _logo = sr;
            t.localScale = baseScale * 0.6f;
            t.DOScale(baseScale, 0.6f).SetEase(Ease.OutBack).SetLink(sr.gameObject);
            t.DOLocalMoveY(baseY + 14f, 1.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo)
             .SetDelay(0.6f).SetLink(sr.gameObject);
            break;
        }
    }
    private static void BuildBubbles(Canvas menuCanvas)
    {
        // Canvas logo abaixo do menu: bolhas por cima do cenário, atrás dos botões.
        // Precisa usar o mesmo modo do canvas do menu — um canvas Overlay sempre
        // desenharia por cima de um canvas de câmera.
        Canvas c = UITheme.CreateOverlayCanvas("EcoDeep_MenuBubbles", menuCanvas.sortingOrder - 1);
        if (menuCanvas.renderMode != RenderMode.ScreenSpaceOverlay && menuCanvas.worldCamera != null)
        {
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = menuCanvas.worldCamera;
            c.planeDistance = menuCanvas.planeDistance + 0.5f;
            c.sortingLayerID = menuCanvas.sortingLayerID;
            c.sortingOrder = menuCanvas.sortingOrder - 1;
        }
        c.GetComponent<GraphicRaycaster>().enabled = false;
        var field = UITheme.Rect("Bubbles", c.transform);
        UITheme.Stretch(field);
        field.gameObject.AddComponent<PixelBubbleField>();
    }

    // ─────────────────────────────────────────────
    // CRÉDITOS
    // ─────────────────────────────────────────────

    private void BuildCredits(Transform root)
    {
        RectTransform panel = UITheme.Rect("Credits", root);
        UITheme.Stretch(panel);
        _credits = panel.gameObject;
        _creditsGroup = _credits.AddComponent<CanvasGroup>();

        var dim = _credits.AddComponent<Image>();
        Color ink = UITheme.Ink;
        dim.color = new Color(ink.r, ink.g, ink.b, 0.8f);
        var dimBtn = _credits.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(CloseCredits);

        Image card = UITheme.Panel("Card", panel, UITheme.Skin.Navy);
        _creditsCard = card.rectTransform;
        FitInParent.Add(_creditsCard);
        UITheme.Place(_creditsCard, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100, 720));

        TextMeshProUGUI title = UITheme.Text("Title", _creditsCard,
            $"CRÉ<color={UITheme.Hex(UITheme.Mint)}>DITOS</color>", 96, UITheme.Orange);
        UITheme.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(900, 120));

        TextMeshProUGUI body = UITheme.Text("Body", _creditsCard, string.Join("\n", CreditLines), 42, UITheme.Cream);
        body.lineSpacing = 8f;
        UITheme.Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(1000, 480));

        Button close = UITheme.Button("Close", _creditsCard, "X", UITheme.Skin.Red, CloseCredits, 56);
        UITheme.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-30, -30), new Vector2(100, 100));

        _credits.SetActive(false);
    }

    private void OpenCredits()
    {
        if (_credits == null) return;
        _credits.transform.SetAsLastSibling();
        _credits.SetActive(true);
        _creditsGroup.DOKill();
        _creditsCard.DOKill();
        _creditsGroup.alpha = 0f;
        _creditsGroup.DOFade(1f, 0.15f).SetUpdate(true);
        _creditsCard.anchoredPosition = new Vector2(0, 140);
        _creditsCard.DOAnchorPosY(0f, 0.4f).SetEase(Ease.OutBack).SetUpdate(true);
        Sfx.Play(SfxType.UIOpen, ignorePause: true);
    }

    private void CloseCredits()
    {
        if (_credits == null || !_credits.activeSelf) return;
        _creditsGroup.DOKill();
        _creditsGroup.DOFade(0f, 0.15f).SetUpdate(true).OnComplete(() => _credits.SetActive(false));
    }

    // ─────────────────────────────────────────────

    private static string Normalize(string s)
    {
        return TextUtil.Simplify(s);
    }
}

/// <summary>Bolhas pixeladas subindo pela tela (UI), com leve balanço.</summary>
public class PixelBubbleField : MonoBehaviour
{
    private class Bubble
    {
        public RectTransform rt;
        public float speed, wobble, phase, x;
    }

    private readonly List<Bubble> _bubbles = new List<Bubble>();
    private RectTransform _rt;
    private float _next;

    void Awake()
    {
        _rt = (RectTransform)transform;
    }

    void Start()
    {
        // já começa com algumas bolhas espalhadas
        for (int i = 0; i < 14; i++) Spawn(Random.Range(0f, 1f));
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float h = _rt.rect.height;

        if (Time.unscaledTime >= _next)
        {
            _next = Time.unscaledTime + Random.Range(0.18f, 0.45f);
            if (_bubbles.Count < 45) Spawn(0f);
        }

        for (int i = _bubbles.Count - 1; i >= 0; i--)
        {
            Bubble b = _bubbles[i];
            Vector2 p = b.rt.anchoredPosition;
            p.y += b.speed * dt;
            // balanço "em degraus" de 5 unidades (pixel art)
            float wob = Mathf.Sin(Time.unscaledTime * b.wobble + b.phase) * 12f;
            p.x = b.x + Mathf.Round(wob / UITheme.PixelSize) * UITheme.PixelSize;
            b.rt.anchoredPosition = p;

            if (p.y > h + 60f)
            {
                Destroy(b.rt.gameObject);
                _bubbles.RemoveAt(i);
            }
        }
    }

    private void Spawn(float heightFraction)
    {
        RectTransform r = UITheme.Rect("Bubble", transform);
        r.anchorMin = r.anchorMax = Vector2.zero;
        r.pivot = new Vector2(0.5f, 0.5f);

        // tamanhos múltiplos do sprite (9 px) pra manter os pixels quadrados
        int mult = Random.value < 0.75f ? 3 : 5;
        float size = 9 * mult;
        r.sizeDelta = new Vector2(size, size);

        var img = r.gameObject.AddComponent<Image>();
        img.sprite = FX.BubbleSprite;
        img.raycastTarget = false;
        img.color = new Color(0.75f, 0.95f, 1f, mult == 3 ? 0.35f : 0.55f);

        float w = _rt.rect.width;
        float x = Random.Range(20f, Mathf.Max(40f, w - 20f));
        r.anchoredPosition = new Vector2(x, -40f + heightFraction * _rt.rect.height);

        _bubbles.Add(new Bubble
        {
            rt = r,
            x = x,
            speed = Random.Range(50f, 120f) * (mult == 5 ? 1.3f : 1f),
            wobble = Random.Range(1.2f, 2.4f),
            phase = Random.Range(0f, 6.28f)
        });
    }
}
