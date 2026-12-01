using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// Loja da Estação de Reciclagem no estilo do EcoDeep:
///  • recursos atuais (vidro / plástico / metal) sempre visíveis no topo
///  • cartões de melhoria com ícone, nível (marcadores), ganho "antes → depois",
///    descrição e custo com ícones (em vermelho o que falta)
///  • comprar: comemoração + novas ofertas na hora; sem recurso: aviso do que falta
///  • pausa o jogo enquanto aberta; Esc / voltar do Android fecha
///  • encaixa em qualquer tela (área segura + encolhe se precisar)
///
/// Usa a lógica existente (ShopManager, ShopStation, ResourceManager, PlayerUpgradeManager).
/// </summary>
public class ShopScreen : MonoBehaviour
{
    private static ShopScreen _instance;

    private ShopStation _station;
    private CanvasGroup _group;
    private RectTransform _card;
    private RectTransform _offersRow;
    private TextMeshProUGUI _emptyText;
    private readonly Dictionary<ResourceType, TextMeshProUGUI> _resText = new Dictionary<ResourceType, TextMeshProUGUI>();
    private readonly Dictionary<ResourceType, int> _resShown = new Dictionary<ResourceType, int>();
    private readonly List<OfferCard> _cards = new List<OfferCard>();
    private bool _open;
    private int _closedFrame = -1;
    private bool _pausedTime;

    public static bool IsOpen => _instance != null && (_instance._open || _instance._closedFrame == Time.frameCount);

    // ─────────────────────────────────────────────
    // API
    // ─────────────────────────────────────────────

    public static void Open(ShopStation station)
    {
        if (station == null) return;
        if (_instance == null) Build();
        _instance.Show(station);
    }

    public static void CloseIfOpen()
    {
        if (_instance != null && _instance._open) _instance.Hide();
    }

    // ─────────────────────────────────────────────
    // CONSTRUÇÃO
    // ─────────────────────────────────────────────

    private static void Build()
    {
        Canvas canvas = UITheme.CreateOverlayCanvas("EcoDeep_Shop", 200);
        _instance = canvas.gameObject.AddComponent<ShopScreen>();
        ShopScreen s = _instance;
        s._group = canvas.gameObject.AddComponent<CanvasGroup>();

        // fundo escurecido — tocar fora fecha
        RectTransform dimRT = UITheme.Rect("Dim", canvas.transform);
        UITheme.Stretch(dimRT);
        var dim = dimRT.gameObject.AddComponent<Image>();
        Color ink = UITheme.Ink;
        dim.color = new Color(ink.r, ink.g, ink.b, 0.82f);
        var dimBtn = dimRT.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(s.Hide);

        RectTransform safe = SafeAreaFitter.Create(canvas.transform);

        Image card = UITheme.Panel("Card", safe, UITheme.Skin.Navy);
        s._card = card.rectTransform;
        UITheme.Place(s._card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600, 940));
        FitInParent.Add(s._card);

        // Cabeçalho
        TextMeshProUGUI title = UITheme.Text("Title", s._card,
            $"ESTAÇÃO DE <color={UITheme.Hex(UITheme.Mint)}>RECICLAGEM</color>", 80, UITheme.Orange);
        UITheme.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(1300, 100));

        Button close = UITheme.Button("Close", s._card, "X", UITheme.Skin.Red, s.Hide, 56);
        UITheme.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24, -24), new Vector2(100, 100));

        // Recursos atuais
        Image strip = UITheme.Panel("Resources", s._card, UITheme.Skin.Dark);
        strip.raycastTarget = false;
        UITheme.Place(strip.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -136), new Vector2(980, 90));
        var types = new[] { ResourceType.Glass, ResourceType.Plastic, ResourceType.Metal };
        for (int i = 0; i < types.Length; i++)
        {
            float x = (i - 1) * 320f;
            Image icon = MakeResourceIcon(strip.rectTransform, types[i], 52f);
            UITheme.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x - 90, 4), new Vector2(52, 52));
            TextMeshProUGUI t = UITheme.Text("Amount", strip.rectTransform, "0", 46, UITheme.Cream, TextAlignmentOptions.Left);
            UITheme.Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x - 50, 6), new Vector2(200, 60));
            s._resText[types[i]] = t;
            s._resShown[types[i]] = -1;
        }

        // Linha de ofertas
        s._offersRow = UITheme.Rect("Offers", s._card);
        UITheme.Place(s._offersRow, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(1540, 620));

        s._emptyText = UITheme.Text("Empty", s._offersRow, "Todas as melhorias estão no máximo!", 48, UITheme.Mint);
        UITheme.Stretch(s._emptyText.rectTransform);
        s._emptyText.gameObject.SetActive(false);

        TextMeshProUGUI hint = UITheme.Text("Hint", s._card, "Entregue lixo na estação para ganhar recursos", 30, UITheme.Sky);
        UITheme.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 16), new Vector2(1300, 44));

        canvas.gameObject.SetActive(false);
    }

    /// <summary>Ícone do recurso (banco de ícones do jogo; se faltar, um quadradinho na cor do material).</summary>
    private static Image MakeResourceIcon(Transform parent, ResourceType type, float size)
    {
        RectTransform rt = UITheme.Rect("Icon_" + type, parent);
        rt.sizeDelta = new Vector2(size, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        img.preserveAspect = true;

        Sprite s = null;
        if (ResourceIconDatabase.instance != null) s = ResourceIconDatabase.instance.GetIcon(type);
        if (s != null)
        {
            img.sprite = s;
            img.color = Color.white;
        }
        else
        {
            img.sprite = UITheme.PanelSprite(UITheme.Skin.Dark);
            img.color = type == ResourceType.Glass ? UITheme.Glass : type == ResourceType.Plastic ? UITheme.Plastic : UITheme.Metal;
        }
        return img;
    }

    private static string ResourceName(ResourceType t) => t switch
    {
        ResourceType.Glass => "vidro",
        ResourceType.Plastic => "plástico",
        _ => "metal"
    };

    // ─────────────────────────────────────────────
    // ABRIR / FECHAR
    // ─────────────────────────────────────────────

    private void Show(ShopStation station)
    {
        _station = station;
        _open = true;
        gameObject.SetActive(true);

        // O jogo NÃO pausa (o lixo entregue continua chegando e virando recurso),
        // mas o mergulhador fica protegido enquanto escolhe
        SetPlayerProtected(true);
        _pausedTime = true;

        if (ResourceManager.instance != null)
        {
            ResourceManager.instance.ResourcesChanged -= OnResourcesChanged;
            ResourceManager.instance.ResourcesChanged += OnResourcesChanged;
        }
        foreach (var k in new List<ResourceType>(_resShown.Keys)) _resShown[k] = -1;
        RefreshResources(animate: false);
        BuildOffers(station.GetOffers());

        _group.DOKill();
        _card.DOKill();
        _group.alpha = 0f;
        _group.blocksRaycasts = true;
        _group.interactable = true;
        _group.DOFade(1f, 0.15f).SetUpdate(true);
        _card.anchoredPosition = new Vector2(0, -160);
        _card.DOAnchorPosY(0f, 0.4f).SetEase(Ease.OutBack).SetUpdate(true);

        Sfx.Play(SfxType.UIOpen, ignorePause: true);
    }

    private void Hide()
    {
        if (!_open) return;
        _open = false;
        _closedFrame = Time.frameCount;

        if (_pausedTime)
        {
            _pausedTime = false;
            SetPlayerProtected(false);
        }
        if (ResourceManager.instance != null) ResourceManager.instance.ResourcesChanged -= OnResourcesChanged;

        _group.blocksRaycasts = false;
        _group.interactable = false;
        _group.DOKill();
        _card.DOKill();
        _card.DOAnchorPosY(-80f, 0.15f).SetEase(Ease.InQuad).SetUpdate(true);
        _group.DOFade(0f, 0.15f).SetUpdate(true).OnComplete(() =>
        {
            if (!_open) gameObject.SetActive(false);
        });
        Sfx.Play(SfxType.UIClick, ignorePause: true);
    }

    void Update()
    {
        if (_open && Input.GetKeyDown(KeyCode.Escape)) Hide();
    }

    /// <summary>Protege o jogador de dano enquanto a loja está aberta (sem mexer no fim de jogo).</summary>
    private static void SetPlayerProtected(bool on)
    {
        var life = FindFirstObjectByType<PlayerLife>();
        if (life == null) return;
        if (!on && GameManager.instance != null && GameManager.instance.IsGameEnded) return;
        life.SetInvulnerable(on);
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
        if (_pausedTime) SetPlayerProtected(false);
        if (ResourceManager.instance != null) ResourceManager.instance.ResourcesChanged -= OnResourcesChanged;
    }

    // ─────────────────────────────────────────────
    // RECURSOS
    // ─────────────────────────────────────────────

    private void OnResourcesChanged()
    {
        RefreshResources(animate: true);
        foreach (var c in _cards) c.Refresh();
    }

    private void RefreshResources(bool animate)
    {
        var rm = ResourceManager.instance;
        foreach (var kv in _resText)
        {
            int v = rm != null ? rm.GetAmount(kv.Key) : 0;
            if (_resShown[kv.Key] == v) continue;
            bool changed = _resShown[kv.Key] >= 0;
            _resShown[kv.Key] = v;
            kv.Value.text = v.ToString();
            if (animate && changed)
            {
                RectTransform rt = kv.Value.rectTransform;
                rt.DOKill(true);
                rt.DOPunchScale(Vector3.one * 0.3f, 0.3f, 8).SetUpdate(true).SetLink(rt.gameObject);
            }
        }
    }

    // ─────────────────────────────────────────────
    // OFERTAS
    // ─────────────────────────────────────────────

    private void BuildOffers(List<ShopOffer> offers)
    {
        foreach (var c in _cards) if (c != null && c.Root != null) Destroy(c.Root.gameObject);
        _cards.Clear();

        bool empty = offers == null || offers.Count == 0;
        _emptyText.gameObject.SetActive(empty);
        if (empty) return;

        int n = offers.Count;
        float spacing = 510f;
        for (int i = 0; i < n; i++)
        {
            float x = (i - (n - 1) * 0.5f) * spacing;
            var card = new OfferCard(this, offers[i], _offersRow, x);
            _cards.Add(card);
            card.PlayIntro(0.08f + i * 0.08f);
        }
    }

    private void TryBuy(OfferCard card)
    {
        if (ShopManager.instance == null || card.Offer == null) return;

        if (ShopManager.instance.TryPurchase(card.Offer))
        {
            GameStats.UpgradesBought++;
            Sfx.Play(SfxType.Purchase, ignorePause: true);
            GameplayUI.Toast($"{card.Offer.DisplayName} melhorado!  Nível {card.Offer.NextLevel}", UITheme.Mint, 0f);

            var pum = PlayerUpgradeManager.instance;
            if (pum != null)
            {
                FX.Sparkle(pum.transform.position, UITheme.Mint, 14, 0.8f);
                FX.Ring(pum.transform.position, UITheme.Mint, 1.8f, 0.4f);
            }

            card.Celebrate(() =>
            {
                if (_station == null) return;
                _station.OnPurchaseCompleted();
                BuildOffers(_station.GetOffers());
            });
        }
        else
        {
            Sfx.Play(SfxType.Deny, ignorePause: true);
            card.Shake();
            GameplayUI.Toast(MissingText(card.Offer), UITheme.Red, 0.5f);
        }
    }

    private static string MissingText(ShopOffer offer)
    {
        var rm = ResourceManager.instance;
        if (offer == null || rm == null) return "Recursos insuficientes";
        var parts = new List<string>();
        foreach (var cost in offer.Cost)
        {
            int missing = cost.amount - rm.GetAmount(cost.resourceType);
            if (missing > 0) parts.Add($"{missing} de {ResourceName(cost.resourceType)}");
        }
        return parts.Count == 0 ? "Recursos insuficientes" : "Faltam " + string.Join(" e ", parts);
    }

    // ─────────────────────────────────────────────
    // CARTÃO DE OFERTA
    // ─────────────────────────────────────────────

    private class OfferCard
    {
        public readonly ShopOffer Offer;
        public readonly RectTransform Root;
        private readonly ShopScreen _owner;
        private readonly Button _buy;
        private readonly Image _buyImg;
        private readonly TextMeshProUGUI _buyLabel;
        private readonly List<(ResourceCost cost, TextMeshProUGUI text)> _costTexts = new List<(ResourceCost, TextMeshProUGUI)>();
        private readonly CanvasGroup _group;
        private bool _busy;

        public OfferCard(ShopScreen owner, ShopOffer offer, RectTransform parent, float x)
        {
            _owner = owner;
            Offer = offer;

            Image bg = UITheme.Panel("Offer_" + offer.DisplayName, parent, UITheme.Skin.Dark);
            Root = bg.rectTransform;
            UITheme.Place(Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0), new Vector2(480, 610));
            _group = Root.gameObject.AddComponent<CanvasGroup>();

            // Ícone numa "escotilha"
            RectTransform port = UITheme.Rect("Port", Root);
            UITheme.Place(port, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -20), new Vector2(150, 150));
            var portImg = port.gameObject.AddComponent<Image>();
            portImg.sprite = DiveGearSprites.Porthole(DiveGearSprites.Rim.Mint, false);
            portImg.preserveAspect = true;
            portImg.raycastTarget = false;

            if (offer.Icon != null)
            {
                RectTransform ic = UITheme.Rect("Icon", port);
                UITheme.Place(ic, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(86, 86));
                var icImg = ic.gameObject.AddComponent<Image>();
                icImg.sprite = offer.Icon;
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;
                // flutua de leve, como dentro d'água
                ic.DOAnchorPosY(5f, 1.4f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(ic.gameObject);
            }

            // Nome
            TextMeshProUGUI name = UITheme.Text("Name", Root, offer.DisplayName.ToUpperInvariant(), 50, UITheme.Orange);
            UITheme.Place(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -176), new Vector2(440, 60));

            // Nível em marcadores
            int max = Mathf.Max(1, offer.Upgrade.maxLevel);
            RectTransform pips = UITheme.Rect("Level", Root);
            UITheme.Place(pips, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -244), new Vector2(440, 26));
            float pw = 26f, gap = 10f;
            float total = max * pw + (max - 1) * gap;
            for (int i = 0; i < max; i++)
            {
                RectTransform p = UITheme.Rect("Pip", pips);
                UITheme.Place(p, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-total * 0.5f + pw * 0.5f + i * (pw + gap), 0), new Vector2(pw, pw));
                var pi = p.gameObject.AddComponent<Image>();
                pi.raycastTarget = false;
                bool owned = i < offer.CurrentLevel;
                bool next = i == offer.CurrentLevel;
                pi.sprite = UITheme.PanelSprite(owned ? UITheme.Skin.Mint : next ? UITheme.Skin.Orange : UITheme.Skin.Navy);
                if (next)
                    pi.DOFade(0.35f, 0.5f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(p.gameObject);
            }

            // Ganho
            TextMeshProUGUI value = UITheme.Text("Value", Root, FormatValue(offer), 40, UITheme.Mint);
            value.richText = true;
            UITheme.Place(value.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -282), new Vector2(440, 56));

            // Descrição
            TextMeshProUGUI desc = UITheme.Text("Desc", Root, offer.Description, 28, UITheme.Sky);
            desc.textWrappingMode = TextWrappingModes.Normal;
            UITheme.Place(desc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -342), new Vector2(420, 68));

            // Custo
            RectTransform costRow = UITheme.Rect("Cost", Root);
            UITheme.Place(costRow, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 140), new Vector2(440, 56));
            int nc = offer.Cost.Count;
            for (int i = 0; i < nc; i++)
            {
                float cx = (i - (nc - 1) * 0.5f) * 190f;
                ResourceCost cost = offer.Cost[i];
                Image ci = MakeResourceIcon(costRow, cost.resourceType, 44f);
                UITheme.Place(ci.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(cx - 40, 0), new Vector2(44, 44));
                TextMeshProUGUI ct = UITheme.Text("Amount", costRow, cost.amount.ToString(), 42, UITheme.Cream, TextAlignmentOptions.Left);
                UITheme.Place(ct.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(cx - 10, 2), new Vector2(120, 52));
                _costTexts.Add((cost, ct));
            }

            // Comprar
            _buy = UITheme.Button("Buy", Root, "COMPRAR", UITheme.Skin.Orange, () =>
            {
                if (!_busy) _owner.TryBuy(this);
            }, 46);
            UITheme.Place((RectTransform)_buy.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 22), new Vector2(400, 105));
            _buyImg = _buy.GetComponent<Image>();
            _buyLabel = _buy.GetComponentInChildren<TextMeshProUGUI>();

            Refresh();
        }

        public void Refresh()
        {
            var rm = ResourceManager.instance;
            bool afford = rm != null && rm.CanAfford(Offer.Cost);

            foreach (var (cost, text) in _costTexts)
            {
                bool has = rm != null && rm.GetAmount(cost.resourceType) >= cost.amount;
                text.color = has ? UITheme.Cream : UITheme.Red;
            }

            // Sem recurso o botão continua tocável (para avisar o que falta), mas muda de cara
            var skin = afford ? UITheme.Skin.Orange : UITheme.Skin.Dark;
            UITheme.ApplyButton(_buy, _buyImg, skin);
            if (_buyLabel != null)
            {
                _buyLabel.text = afford ? "COMPRAR" : "FALTA RECURSO";
                _buyLabel.color = afford ? UITheme.Ink : UITheme.Sky;
                UITheme.StylePixelText(_buyLabel, shadow: !afford);
            }
        }

        public void PlayIntro(float delay)
        {
            _group.alpha = 0f;
            Root.localScale = Vector3.one * 0.85f;
            _group.DOFade(1f, 0.2f).SetDelay(delay).SetUpdate(true).SetLink(Root.gameObject);
            Root.DOScale(1f, 0.35f).SetDelay(delay).SetEase(Ease.OutBack).SetUpdate(true).SetLink(Root.gameObject);
        }

        public void Celebrate(System.Action then)
        {
            _busy = true;
            Root.DOKill(true);
            Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(Root.gameObject);
            s.Append(Root.DOPunchScale(Vector3.one * 0.12f, 0.3f, 6));
            s.Append(_group.DOFade(0f, 0.15f));
            s.OnComplete(() => then?.Invoke());
        }

        public void Shake()
        {
            Root.DOKill(true);
            Root.DOShakeAnchorPos(0.3f, new Vector2(14f, 0f), 20, 0f).SetUpdate(true).SetLink(Root.gameObject);
        }

        private static string FormatValue(ShopOffer offer)
        {
            UpgradeStat stat = PlayerUpgradeManager.ResolveStat(offer.Upgrade);
            float before = offer.Upgrade.GetValueAtLevel(offer.CurrentLevel);
            float after = offer.ValueAfterPurchase;
            string unit = stat switch
            {
                UpgradeStat.Life => " HP",
                UpgradeStat.Oxygen => "s de O2",
                UpgradeStat.Damage => " de dano",
                UpgradeStat.Bag => " espaços",
                _ => ""
            };
            string main = $"+{Fmt(after - before)}{unit}";

            var pum = PlayerUpgradeManager.instance;
            if (pum == null || stat == UpgradeStat.Unknown) return main;
            float from = pum.GetStatWithBonus(stat, before);
            float to = pum.GetStatWithBonus(stat, after);
            return $"{main} <size=70%><color={UITheme.Hex(UITheme.Sky)}>({Fmt(from)} → {Fmt(to)})</color></size>";
        }

        private static string Fmt(float v) =>
            Mathf.Approximately(v, Mathf.Round(v)) ? Mathf.RoundToInt(v).ToString() : v.ToString("0.#");
    }
}
