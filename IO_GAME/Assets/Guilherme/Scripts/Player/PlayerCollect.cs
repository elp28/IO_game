using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

public class PlayerCollect : MonoBehaviour
{
    [Header("Configurações")]
    [SerializeField] private int maxCapacity = 10;
    [Tooltip("Tempo entre cada item sendo entregue na estação.")]
    [SerializeField] private float deliveryInterval = 0.15f;
    [Tooltip("Itens dentro deste raio são puxados até o jogador (ímã).")]
    [SerializeField] private float magnetRadius = 1.6f;

    [Header("Managers")]
    [SerializeField] private HUDManager hudManager;

    [Header("Ícones Visuais")]
    [SerializeField] private GameObject resourceIconPrefab;
    [SerializeField] private Sprite iconGlass;
    [SerializeField] private Sprite iconPlastic;
    [SerializeField] private Sprite iconMetal;

    private int currentTotal;
    public int CurrentTotal => currentTotal;
    public int MaxCapacity  => maxCapacity;
    public bool IsFull => currentTotal >= maxCapacity;

    private readonly List<TrashItemGeneric.TypeItem> _itemTypes = new List<TrashItemGeneric.TypeItem>();
    private readonly Collider2D[] _magnetHits = new Collider2D[24];
    private float _nextMagnetCheck;
    private float _comboPitch = 1f;
    private float _lastPickupTime;
    private bool _isDelivering;
    private BoxCollect _currentStation;
    private float _nextStationCheck;

    /// <summary>Estação em que o jogador está agora (null = nenhuma).</summary>
    public BoxCollect CurrentStation => _currentStation;

    void OnDisable()
    {
        // Coroutines param ao desativar — não deixa a entrega "presa"
        _isDelivering = false;
    }

    // ─────────────────────────────────────────────
    // COLETA
    // ─────────────────────────────────────────────

    void Update()
    {
        UpdateStation();

        // Ímã: puxa lixo próximo (checado algumas vezes por segundo)
        if (magnetRadius <= 0f || Time.time < _nextMagnetCheck) return;
        _nextMagnetCheck = Time.time + 0.1f;

        ContactFilter2D filter = ContactFilter2D.noFilter;
        int count = Physics2D.OverlapCircle(transform.position, magnetRadius, filter, _magnetHits);
        for (int i = 0; i < count; i++)
        {
            Collider2D c = _magnetHits[i];
            if (c != null && c.CompareTag("coletable"))
                TryCollect(c.GetComponent<TrashItemGeneric>(), quietWhenFull: true);
        }
    }

    public void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("coletable"))
            TryCollect(collision.GetComponent<TrashItemGeneric>(), quietWhenFull: false);
    }

    // ─────────────────────────────────────────────
    // ESTAÇÃO — detectada por consulta de física (não depende de eventos
    // de entrada/saída, que podem se perder e deixavam a loja "travada")
    // ─────────────────────────────────────────────

    private void UpdateStation()
    {
        if (Time.time < _nextStationCheck) return;
        _nextStationCheck = Time.time + 0.1f;

        BoxCollect now = StationSensor.Find(transform.position);
        if (now != _currentStation)
        {
            BoxCollect old = _currentStation;
            _currentStation = now;

            if (old != null && now == null)
            {
                if (hudManager != null)
                {
                    hudManager.ActiveButtonStation(false);
                    hudManager.ClearCurrentStation();
                }
                ShopScreen.CloseIfOpen();
            }

            if (now != null && hudManager != null)
            {
                hudManager.ActiveButtonStation(true);
                hudManager.SetCurrentStation(now.ShopStation);
            }
        }

        // Na estação com lixo na mochila → entrega (também se coletou algo estando lá)
        if (_currentStation != null && !_isDelivering && _itemTypes.Count > 0)
            StartCoroutine(DeliverItemsOneByOne(_currentStation.transform));
    }

    private void TryCollect(TrashItemGeneric trash, bool quietWhenFull)
    {
        if (trash == null || !trash.CanBeCollected) return;

        if (currentTotal >= maxCapacity)
        {
            if (!quietWhenFull) NotifyBagFull();
            return;
        }

        currentTotal++;
        _itemTypes.Add(trash.typeItem);

        // Coletas em sequência sobem o tom — fica gostoso de "varrer" o lixo
        _comboPitch = Time.time - _lastPickupTime < 0.6f ? Mathf.Min(_comboPitch + 0.06f, 1.6f) : 1f;
        _lastPickupTime = Time.time;

        trash.GoToPlayer(transform, this, _comboPitch);

        if (currentTotal >= maxCapacity) NotifyBagFull();
    }

    private float _nextFullNotice;

    private void NotifyBagFull()
    {
        if (Time.time < _nextFullNotice) return;
        _nextFullNotice = Time.time + 1.2f;

        GameplayUI.Toast("Mochila cheia! Leve o lixo a uma estação", UITheme.Warn, 3f);
        if (hudManager != null) hudManager.PunchBag();
        Sfx.Play(SfxType.BagFull, 0.8f);
    }

    // ─────────────────────────────────────────────
    // ENTREGA
    // ─────────────────────────────────────────────

    private IEnumerator DeliverItemsOneByOne(Transform station)
    {
        if (_itemTypes.Count == 0) yield break;
        _isDelivering = true;

        List<TrashItemGeneric.TypeItem> typesToDeliver = new List<TrashItemGeneric.TypeItem>(_itemTypes);
        _itemTypes.Clear();

        float pitch = 1f;
        foreach (var type in typesToDeliver)
        {
            SpawnResourceIcon(type, station, pitch);
            pitch = Mathf.Min(pitch + 0.04f, 1.6f);
            yield return new WaitForSeconds(deliveryInterval);
        }

        // Resumo da entrega
        FloatingText.Spawn(station.position + Vector3.up * 1.1f, $"+{typesToDeliver.Count} reciclados!", UITheme.Accent, 4.2f, 1.1f, 1.3f);
        FX.Ring(station.position, UITheme.Accent, 1.6f, 0.45f);
        _isDelivering = false;
    }

    private void SpawnResourceIcon(TrashItemGeneric.TypeItem type, Transform station, float pitch)
    {
        TrashItemGeneric.TypeItem capturedType = type;

        void Deliver()
        {
            ResourceType resource = capturedType switch
            {
                TrashItemGeneric.TypeItem.glass   => ResourceType.Glass,
                TrashItemGeneric.TypeItem.plastic => ResourceType.Plastic,
                _                                 => ResourceType.Metal,
            };
            if (ResourceManager.instance != null) ResourceManager.instance.Add(resource, 1);

            currentTotal = Mathf.Max(0, currentTotal - 1); GameStats.TrashRecycled++;
            Sfx.Play(SfxType.Deliver, 0.7f, pitch);
            if (station != null) FX.Burst(station.position, UITheme.ForTrash(capturedType), 4, 2f, 0.14f, 0.3f);
        }

        ResourceIconVisual icon = null;
        if (resourceIconPrefab != null)
        {
            GameObject obj = Instantiate(resourceIconPrefab, transform.position, Quaternion.identity);
            icon = obj.GetComponent<ResourceIconVisual>();
            if (icon == null) Destroy(obj);
        }

        // Sem prefab visual: converte direto (nunca perde o recurso)
        if (icon == null || station == null)
        {
            Deliver();
            return;
        }

        Sprite sprite = type switch
        {
            TrashItemGeneric.TypeItem.glass   => iconGlass,
            TrashItemGeneric.TypeItem.plastic => iconPlastic,
            TrashItemGeneric.TypeItem.metal   => iconMetal,
            _                                 => null
        };

        icon.Setup(sprite, station, Deliver);
    }

    public void ClearBag()
    {
        currentTotal = 0;
        _itemTypes.Clear();
    }

    public void SetMaxCapacity(int newCapacity)
    {
        maxCapacity = Mathf.Max(1, newCapacity);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.8f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, magnetRadius);
    }
}
