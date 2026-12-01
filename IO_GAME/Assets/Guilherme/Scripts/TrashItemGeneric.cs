using UnityEngine;
using DG.Tweening;

public class TrashItemGeneric : MonoBehaviour
{
    public enum TypeItem { glass, plastic, metal }

    [Header("Tipo de Recurso")]
    public TypeItem typeItem;

    [Header("Animação de Spawn")]
    [SerializeField] private float jumpForce = 1.5f;
    [SerializeField] private float jumpTime = 0.5f;
    private bool isSpawning = true;

    [Header("Efeito Flutuante (Bobbing)")]
    [SerializeField] private AnimationCurve movementCurve;
    [SerializeField] private float minAmplitude = 0.1f;
    [SerializeField] private float maxAmplitude = 0.3f;
    [SerializeField] private float minFrequencie = 1f;
    [SerializeField] private float maxFrequencie = 3f;

    private float randomAmplitude;
    private float randomFrequencie;
    private float randomState;
    private Vector3 inicialPosition;
    private Vector3 originalScale;

    [Header("Coleta")]
    [SerializeField] float suctionSpeed = 10f;
    [Tooltip("Aceleração da sucção — o item 'acelera' em direção ao jogador.")]
    [SerializeField] float suctionAcceleration = 30f;
    private bool isBeingCollected = false;
    private bool isFinished = false;
    private Transform targetPlayer;
    private float _currentSuction;
    private float _pickupPitch = 1f;

    /// <summary>Ainda está solto no mundo e pode ser pego.</summary>
    public bool CanBeCollected => !isBeingCollected && !isFinished && !_isGoingToStation;

    // ─────────────────────────────────────────────
    // ENTREGA NA ESTAÇÃO
    // ─────────────────────────────────────────────

    private Transform _stationTarget;
    private System.Action _onDelivered;
    private bool _isGoingToStation = false;

    void Start()
    {
        originalScale = transform.localScale;

        randomAmplitude  = Random.Range(minAmplitude, maxAmplitude);
        randomFrequencie = Random.Range(minFrequencie, maxFrequencie);
        randomState      = Random.Range(0f, Mathf.PI * 2f);

        // Espalha um pouco ao nascer, pra não empilhar tudo no mesmo ponto
        Vector3 landing = transform.position + (Vector3)(Random.insideUnitCircle * 0.35f);

        transform.localScale = Vector3.zero;
        transform.DOScale(originalScale, jumpTime).SetEase(Ease.OutBack).SetLink(gameObject);
        transform.DOJump(landing, jumpForce, 1, jumpTime)
            .SetEase(Ease.OutQuad)
            .SetLink(gameObject)
            .OnComplete(() => { inicialPosition = transform.position; isSpawning = false; });
    }

    void Update()
    {
        if (isFinished) return;

        if (_isGoingToStation)
        {
            if (_stationTarget != null)
            {
                transform.position = Vector3.MoveTowards(
                    transform.position,
                    _stationTarget.position,
                    suctionSpeed * 1.5f * Time.deltaTime);

                if (Vector3.Distance(transform.position, _stationTarget.position) < 0.1f)
                    FinishDelivery();
            }
            return;
        }

        if (isBeingCollected)
        {
            if (targetPlayer == null)
            {
                FinishCollection();
                return;
            }

            // Sucção com aceleração (começa devagar, termina rápido)
            _currentSuction = Mathf.Min(_currentSuction + suctionAcceleration * Time.deltaTime, suctionSpeed * 2.2f);
            transform.position = Vector3.MoveTowards(
                transform.position,
                targetPlayer.position,
                _currentSuction * Time.deltaTime);

            if (Vector3.Distance(transform.position, targetPlayer.position) < 0.2f)
                FinishCollection();
            return;
        }

        if (isSpawning) return;

        float newY;
        if (movementCurve != null && movementCurve.length > 0)
        {
            float cicleTime  = Mathf.PingPong(Time.time * randomFrequencie + randomState, 1f);
            float curveValue = movementCurve.Evaluate(cicleTime);
            newY = curveValue * randomAmplitude;
        }
        else
        {
            newY = Mathf.Sin(Time.time * randomFrequencie + randomState) * randomAmplitude;
        }
        transform.position = inicialPosition + new Vector3(0, newY, 0);
    }

    public void GoToPlayer(Transform playerTransform, PlayerCollect bag, float pickupPitch = 1f)
    {
        if (!CanBeCollected) return;

        targetPlayer     = playerTransform;
        isBeingCollected = true;
        _pickupPitch     = pickupPitch;
        _currentSuction  = suctionSpeed * 0.35f;

        // Interrompe o "pulo" de spawn se ainda estiver rolando
        transform.DOKill();
        transform.localScale = originalScale == Vector3.zero ? Vector3.one : originalScale;
        isSpawning = false;

        // Pequena "puxadinha" antes de ir
        transform.DOPunchScale(transform.localScale * 0.35f, 0.2f, 6).SetLink(gameObject);
    }

    /// <summary>
    /// Move o item até a estação. onDelivered é chamado quando chega.
    /// </summary>
    public void GoToStation(Transform stationTransform, System.Action onDelivered)
    {
        if (_isGoingToStation || isFinished) return;

        isBeingCollected = false;
        _stationTarget  = stationTransform;
        _onDelivered    = onDelivered;
        _isGoingToStation = true;

        inicialPosition = transform.position;
    }

    private void FinishCollection()
    {
        if (isFinished) return;
        isFinished = true;
        isBeingCollected = false;

        Vector3 p = transform.position;
        Color c = UITheme.ForTrash(typeItem);
        FX.Burst(p, c, 5, 2.5f, 0.14f, 0.3f);
        Sfx.Play(SfxType.Pickup, 0.75f, _pickupPitch); GameStats.TrashCollected++;
        FloatingText.Spawn(p + Vector3.up * 0.35f, "+1", c, 3f, 0.6f, 0.6f);

        transform.DOKill();
        transform.DOScale(Vector3.zero, 0.1f).SetLink(gameObject).OnComplete(() => Destroy(gameObject));
    }

    private void FinishDelivery()
    {
        if (isFinished) return;
        isFinished = true;
        _isGoingToStation = false;
        _onDelivered?.Invoke();

        transform.DOKill();
        transform.DOScale(Vector3.zero, 0.1f).SetLink(gameObject).OnComplete(() => Destroy(gameObject));
    }

    void OnDestroy()
    {
        transform.DOKill();
    }
}
