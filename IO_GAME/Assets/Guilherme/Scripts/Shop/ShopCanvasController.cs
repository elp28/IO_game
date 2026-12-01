using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

public class ShopCanvasController : MonoBehaviour
{
    public static ShopCanvasController instance;

    [Header("Referências")]
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private Transform  offersContainer;
    [SerializeField] private GameObject shopOfferUIPrefab;

    // Estação que abriu a loja atualmente
    private ShopStation _currentStation;
    private readonly List<ShopOfferUI> _banners = new List<ShopOfferUI>();
    private CanvasGroup _group;
    private Vector3 _panelBaseScale = Vector3.one;

    public bool IsOpen => shopPanel != null && shopPanel.activeSelf;

    void Awake()
    {
        if (instance == null || instance == this) instance = this;

        if (shopPanel != null)
        {
            _panelBaseScale = shopPanel.transform.localScale;
            _group = shopPanel.GetComponent<CanvasGroup>();
            if (_group == null) _group = shopPanel.AddComponent<CanvasGroup>();
            shopPanel.SetActive(false);
        }
        ClearBanners();
    }

    void OnEnable()
    {
        if (ResourceManager.instance != null) ResourceManager.instance.ResourcesChanged += RefreshAll;
    }

    void Start()
    {
        // ResourceManager pode acordar depois de nós
        if (ResourceManager.instance != null)
        {
            ResourceManager.instance.ResourcesChanged -= RefreshAll;
            ResourceManager.instance.ResourcesChanged += RefreshAll;
        }
    }

    void OnDisable()
    {
        if (ResourceManager.instance != null) ResourceManager.instance.ResourcesChanged -= RefreshAll;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Update()
    {
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) CloseShop();
    }

    /// <summary>
    /// Abre a loja para uma estação específica.
    /// </summary>
    public void OpenShop(ShopStation station)
    {
        // A loja nova (ShopScreen) substitui o painel antigo da cena
        if (station != null)
        {
            ShopScreen.Open(station);
            return;
        }
        if (station == null || shopPanel == null) return;
        _currentStation = station;

        BuildBanners(station.GetOffers());

        shopPanel.SetActive(true);
        Transform t = shopPanel.transform;
        t.DOKill();
        _group.DOKill();
        t.localScale = _panelBaseScale * 0.85f;
        _group.alpha = 0f;
        _group.interactable = true;
        _group.blocksRaycasts = true;
        t.DOScale(_panelBaseScale, 0.3f).SetEase(Ease.OutBack).SetUpdate(true);
        _group.DOFade(1f, 0.2f).SetUpdate(true);

        Sfx.Play(SfxType.UIOpen);
    }

    public void CloseShop()
    {
        if (shopPanel == null) return;
        _currentStation = null;

        if (!shopPanel.activeSelf)
        {
            ClearBanners();
            return;
        }

        _group.interactable = false;
        Transform t = shopPanel.transform;
        t.DOKill();
        _group.DOKill();
        t.DOScale(_panelBaseScale * 0.9f, 0.15f).SetEase(Ease.InQuad).SetUpdate(true);
        _group.DOFade(0f, 0.15f).SetUpdate(true).OnComplete(() =>
        {
            shopPanel.SetActive(false);
            t.localScale = _panelBaseScale;
            ClearBanners();
        });
    }

    /// <summary>
    /// Chamado pelo ShopOfferUI após uma compra bem-sucedida.
    /// Gera novas ofertas na hora, para o jogador poder continuar comprando.
    /// </summary>
    public void OnPurchaseCompleted()
    {
        if (_currentStation == null)
        {
            CloseShop();
            return;
        }

        _currentStation.OnPurchaseCompleted();
        List<ShopOffer> offers = _currentStation.GetOffers();

        if (offers.Count == 0)
        {
            GameplayUI.Toast("Todos os upgrades estão no máximo!", UITheme.Accent);
            CloseShop();
            return;
        }

        BuildBanners(offers);
    }

    private void RefreshAll()
    {
        foreach (var b in _banners)
            if (b != null) b.RefreshButton();
    }

    private void BuildBanners(List<ShopOffer> offers)
    {
        ClearBanners();
        if (offersContainer == null || shopOfferUIPrefab == null) return;

        int i = 0;
        foreach (var offer in offers)
        {
            GameObject obj     = Instantiate(shopOfferUIPrefab, offersContainer);
            ShopOfferUI banner = obj.GetComponent<ShopOfferUI>();
            if (banner != null)
            {
                banner.Setup(offer);
                banner.PlayIntro(0.06f + i * 0.07f);
                _banners.Add(banner);
            }
            i++;
        }
    }

    private void ClearBanners()
    {
        _banners.Clear();
        if (offersContainer == null) return;

        foreach (Transform child in offersContainer)
        {
            child.gameObject.SetActive(false); // some na hora (Destroy só ocorre no fim do frame)
            Destroy(child.gameObject);
        }
    }
}
