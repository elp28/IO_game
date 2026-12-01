using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

public class ShopOfferUI : MonoBehaviour
{
    [Header("Visual — Upgrade")]
    [SerializeField] private Image upgradeIcon;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private TextMeshProUGUI valueText;

    [Header("Custo — Slot 1 (sempre visível)")]
    [SerializeField] private Image iconCostLine1;
    [SerializeField] private TextMeshProUGUI valueCostLine1;

    [Header("Custo — Slot 2 (visível só se tiver 2 recursos)")]
    [SerializeField] private GameObject valueForBuy2;
    [SerializeField] private Image iconCostLine2;
    [SerializeField] private TextMeshProUGUI valueCostLine2;

    [Header("Botão de Compra")]
    [SerializeField] private Button buyButton;
    [SerializeField] private TextMeshProUGUI buyButtonText;

    [Header("Banco de Ícones")]
    [SerializeField] private ResourceIconDatabase iconDatabase;

    [Header("Tamanho máximo do ícone (mantém proporção da sprite)")]
    [SerializeField] private float maxUpgradeIconSize = 64f;
    [SerializeField] private float maxCostIconSize = 32f;

    private static readonly Color CostOk   = Color.white;
    private static readonly Color CostMiss = new Color(1f, 0.45f, 0.45f);

    private ShopOffer _offer;
    private bool _purchasing;

    public void Setup(ShopOffer offer)
    {
        _offer = offer;
        _purchasing = false;

        if (upgradeIcon != null) SetIconWithNativeAspect(upgradeIcon, offer.Icon, maxUpgradeIconSize);
        if (nameText != null) nameText.text = offer.DisplayName;
        if (descriptionText != null) descriptionText.text = offer.Description;
        if (levelText != null)
        {
            int max = offer.Upgrade.maxLevel;
            levelText.text = max > 0
                ? $"Nível {offer.CurrentLevel} → {offer.NextLevel} <size=75%>/ {max}</size>"
                : $"Nível {offer.CurrentLevel} → {offer.NextLevel}";
        }
        if (valueText != null) valueText.text = FormatValue(offer);

        BuildCosts(offer);
        RefreshButton();
    }

    /// <summary>Animação de entrada (chamada pelo ShopCanvasController).</summary>
    public void PlayIntro(float delay)
    {
        var group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        Vector3 baseScale = Vector3.one;
        transform.localScale = baseScale * 0.8f;
        group.alpha = 0f;

        transform.DOScale(baseScale, 0.35f).SetDelay(delay).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject);
        group.DOFade(1f, 0.2f).SetDelay(delay).SetUpdate(true).SetLink(gameObject);
    }

    public void RefreshButton()
    {
        if (buyButton == null || _offer == null || ResourceManager.instance == null) return;

        bool canAfford = ResourceManager.instance.CanAfford(_offer.Cost);
        bool isMax = _offer.IsMaxLevel;

        // O botão continua clicável sem recursos pra dar feedback ("faltam X")
        buyButton.interactable = !isMax && !_purchasing;

        if (buyButtonText != null)
        {
            if (isMax) buyButtonText.text = "MÁX";
            else if (canAfford) buyButtonText.text = "Comprar";
            else buyButtonText.text = "Sem recursos";
        }

        var img = buyButton.targetGraphic;
        if (img != null)
        {
            Color c = img.color;
            c.a = canAfford || isMax ? 1f : 0.55f;
            img.color = c;
        }

        ColorCost(0, valueCostLine1);
        ColorCost(1, valueCostLine2);
    }

    private void ColorCost(int index, TextMeshProUGUI text)
    {
        if (text == null || _offer == null || index >= _offer.Cost.Count || ResourceManager.instance == null) return;
        ResourceCost cost = _offer.Cost[index];
        text.color = ResourceManager.instance.GetAmount(cost.resourceType) >= cost.amount ? CostOk : CostMiss;
    }

    public void OnBuyButtonClicked()
    {
        if (_offer == null || _purchasing || ShopManager.instance == null) return;

        bool success = ShopManager.instance.TryPurchase(_offer);

        if (success)
        {
            _purchasing = true; GameStats.UpgradesBought++;
            if (buyButton != null) buyButton.interactable = false;

            Sfx.Play(SfxType.Purchase);
            GameplayUI.Toast($"{_offer.DisplayName} melhorado!  Nível {_offer.NextLevel}", UITheme.Accent, 0f);

            var player = PlayerUpgradeManager.instance != null ? PlayerUpgradeManager.instance.transform : null;
            if (player != null)
            {
                FX.Sparkle(player.position, UITheme.Accent, 14, 0.8f);
                FX.Ring(player.position, UITheme.Accent, 1.8f, 0.4f);
            }

            // Comemora e então a loja troca as ofertas
            transform.DOKill(true);
            transform.DOPunchScale(Vector3.one * 0.12f, 0.25f, 6).SetUpdate(true).SetLink(gameObject)
                     .OnComplete(() =>
                     {
                         if (ShopCanvasController.instance != null)
                             ShopCanvasController.instance.OnPurchaseCompleted();
                     });
        }
        else
        {
            Sfx.Play(SfxType.Deny);
            transform.DOKill(true);
            transform.DOShakePosition(0.3f, new Vector3(12f, 0f, 0f), 20, 0f).SetUpdate(true).SetLink(gameObject);
            GameplayUI.Toast(MissingText(), UITheme.Danger, 0.5f);
            RefreshButton();
        }
    }

    private string MissingText()
    {
        if (_offer == null || ResourceManager.instance == null) return "Recursos insuficientes";

        var parts = new List<string>();
        foreach (var cost in _offer.Cost)
        {
            int missing = cost.amount - ResourceManager.instance.GetAmount(cost.resourceType);
            if (missing > 0) parts.Add($"{missing} de {ResourceName(cost.resourceType)}");
        }
        return parts.Count == 0 ? "Recursos insuficientes" : "Faltam " + string.Join(" e ", parts);
    }

    private static string ResourceName(ResourceType t) => t switch
    {
        ResourceType.Glass   => "vidro",
        ResourceType.Plastic => "plástico",
        ResourceType.Metal   => "metal",
        _ => t.ToString()
    };

    private void BuildCosts(ShopOffer offer)
    {
        List<ResourceCost> costs = offer.Cost;

        if (costs.Count >= 1)
        {
            SetIconWithNativeAspect(iconCostLine1, GetCostIcon(offer, 0), maxCostIconSize);
            if (valueCostLine1 != null) valueCostLine1.text = costs[0].amount.ToString();
        }

        bool hasSecond = costs.Count >= 2;
        if (valueForBuy2 != null) valueForBuy2.SetActive(hasSecond);

        if (hasSecond)
        {
            SetIconWithNativeAspect(iconCostLine2, GetCostIcon(offer, 1), maxCostIconSize);
            if (valueCostLine2 != null) valueCostLine2.text = costs[1].amount.ToString();
        }
    }

    /// <summary>
    /// Define a sprite no Image e ajusta o RectTransform pra respeitar a
    /// proporção real (largura/altura) da sprite, encaixando dentro de um
    /// tamanho máximo (comportamento tipo "object-fit: contain").
    /// </summary>
    private void SetIconWithNativeAspect(Image image, Sprite sprite, float maxSize)
    {
        if (image == null) return;

        image.sprite = sprite;
        image.enabled = sprite != null;

        if (sprite == null) return;

        RectTransform rt = image.rectTransform;
        Rect spriteRect = sprite.rect;

        if (spriteRect.height <= 0f) return;

        float aspect = spriteRect.width / spriteRect.height;

        float width, height;
        if (aspect >= 1f)
        {
            width = maxSize;
            height = maxSize / aspect;
        }
        else
        {
            height = maxSize;
            width = maxSize * aspect;
        }

        rt.sizeDelta = new Vector2(width, height);
    }

    private Sprite GetCostIcon(ShopOffer offer, int index)
    {
        if (index >= offer.Cost.Count) return null;

        ResourceType type = offer.Cost[index].resourceType;

        if (iconDatabase != null) return iconDatabase.GetIcon(type);
        if (ResourceIconDatabase.instance != null) return ResourceIconDatabase.instance.GetIcon(type);

        return null;
    }

    /// <summary>Mostra o ganho deste nível e o valor final, ex.: "+20 HP  (100 → 120)".</summary>
    private string FormatValue(ShopOffer offer)
    {
        UpgradeStat stat = PlayerUpgradeManager.ResolveStat(offer.Upgrade);
        float before = offer.Upgrade.GetValueAtLevel(offer.CurrentLevel);
        float after  = offer.ValueAfterPurchase;
        float delta  = after - before;

        string unit = stat switch
        {
            UpgradeStat.Life   => " HP",
            UpgradeStat.Oxygen => "s de O2",
            UpgradeStat.Damage => " de dano",
            UpgradeStat.Bag    => " espaços",
            _ => ""
        };

        string main = $"+{Fmt(delta)}{unit}";

        var pum = PlayerUpgradeManager.instance;
        if (pum == null || stat == UpgradeStat.Unknown) return main;

        float from = pum.GetStatWithBonus(stat, before);
        float to   = pum.GetStatWithBonus(stat, after);
        return $"{main}  <size=75%><color=#A0C4D6>({Fmt(from)} → {Fmt(to)})</color></size>";
    }

    private static string Fmt(float v) =>
        Mathf.Approximately(v, Mathf.Round(v)) ? Mathf.RoundToInt(v).ToString() : v.ToString("0.#");
}
