using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
using DG.Tweening;

public class GenericEnemy : MonoBehaviour
{
    [System.Serializable]
    public struct TrashDrop
    {
        public GameObject prefab;
        public int amount;
    }

    public enum TypeDrop { fix, random }
    public TypeDrop type;
    public enum State { patrol, chase }
    public State currentState;

    protected NavMeshAgent agent;
    protected BoxCollider2D fisCollider;
    protected CircleCollider2D areaCollider;
    protected Rigidbody2D rb;
    protected PlayerMove player;

    public float life = 30f;
    public float damage = 10f;
    public float cooldown = 1f;

    [Header("Configuração de Drops")]
    [SerializeField] private List<TrashDrop> listTrashDrops;
    public int maxAmount;

    protected bool feltPlayer;
    protected bool isAttack;
    protected bool canAttack;
    bool haveAPoint = false;
    Vector2 randomPoint;

    [Header("Efeitos de Dano")]
    [SerializeField] private GameObject damageNumberPrefab;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private float flashDuration = 0.12f;
    [SerializeField] private float knockbackForce = 4f;

    [Header("Efeitos de Morte")]
    [SerializeField] private AudioClip deathSound;
    [SerializeField] private float deathAnimDuration = 0.4f;
    [Tooltip("Cor dos estilhaços ao morrer.")]
    [SerializeField] private Color deathParticleColor = new Color(0.55f, 0.75f, 0.35f);

    private bool _isDead;
    private float _maxLife;
    private Color _baseColor = Color.white;
    private Vector3 _baseScale;
    private Coroutine _flashRoutine;
    private Coroutine _knockbackRoutine;

    public bool IsDead => _isDead;
    protected Vector3 BaseScale => _baseScale;
    /// <summary>False quando outro script (ex.: PulseAnimation) já anima a escala.</summary>
    protected bool CanAnimateScale => GetComponent<PulseAnimation>() == null;
    public float LifePercent => _maxLife > 0f ? Mathf.Clamp01(life / _maxLife) : 0f;

    // ─────────────────────────────────────────────
    // ÁREA
    // ─────────────────────────────────────────────

    private PollutedArea _area;
    private bool _playerInArea = false;

    // ─────────────────────────────────────────────
    // ANTI-STUCK
    // ─────────────────────────────────────────────

    private Vector3 _lastPosition;
    private float _stuckTimer = 0f;
    private const float StuckThreshold = 1f;      // segundos parado
    private const float StuckMinDistance = 0.05f; // distância mínima para considerar "movendo"

    /// <summary>Agente existe, está ligado e posicionado no NavMesh.</summary>
    protected bool AgentReady => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;

    protected void SetAgentStopped(bool stopped)
    {
        if (AgentReady) agent.isStopped = stopped;
    }

    public void SetArea(PollutedArea area)
    {
        _area = area;
    }

    public void OnPlayerEnteredArea()
    {
        if (_isDead) return;
        _playerInArea = true;

        if (player == null)
            player = FindFirstObjectByType<PlayerMove>();

        if (player != null)
        {
            feltPlayer = true;
            currentState = State.chase;
        }
    }

    public virtual void OnPlayerExitedArea()
    {
        _playerInArea = false;
        feltPlayer = false;
        currentState = State.patrol;
        haveAPoint = false;
    }

    /// <summary>
    /// Reavalia manualmente se o player já está na área/perto do inimigo.
    /// Usado pelo EnemyCuller ao reativar o inimigo (OnBecameVisible).
    /// </summary>
    public virtual void RecheckPlayerProximity()
    {
        if (_playerInArea && player != null)
        {
            feltPlayer = true;
            currentState = State.chase;
        }
    }

    // ─────────────────────────────────────────────
    // LIFECYCLE
    // ─────────────────────────────────────────────

    protected virtual void Start()
    {
        currentState = State.patrol;
        player = FindFirstObjectByType<PlayerMove>();
        agent = GetComponent<NavMeshAgent>();

        if (agent != null)
        {
            agent.updateUpAxis = false;
            agent.updateRotation = false;
        }

        _maxLife = life;
        _baseScale = transform.localScale;
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) _baseColor = spriteRenderer.color;

        _lastPosition = transform.position;
    }

    protected virtual void Update()
    {
        if (_isDead) return;
        SwitchStates();
        CheckStuck();
    }

    // ─────────────────────────────────────────────
    // ANTI-STUCK
    // ─────────────────────────────────────────────

    private void CheckStuck()
    {
        if (currentState != State.patrol)
        {
            _stuckTimer = 0f;
            _lastPosition = transform.position;
            return;
        }

        float moved = Vector3.Distance(transform.position, _lastPosition);

        if (moved < StuckMinDistance)
        {
            _stuckTimer += Time.deltaTime;

            if (_stuckTimer >= StuckThreshold)
            {
                haveAPoint = false; // força novo ponto de patrulha
                _stuckTimer = 0f;
            }
        }
        else
        {
            _stuckTimer = 0f;
            _lastPosition = transform.position;
        }
    }

    // ─────────────────────────────────────────────
    // DANO E MORTE
    // ─────────────────────────────────────────────

    public virtual void TakeDamage(float amount)
    {
        if (_isDead || amount <= 0f) return;

        life -= amount;

        SpawnDamageNumber(amount);
        Sfx.Play(SfxType.Hit, 0.8f, Random.Range(0.95f, 1.1f));
        GameFeel.Shake(0.12f);

        // Ser atingido faz o inimigo perceber o jogador (se estiver na área dele)
        if (_playerInArea && player != null)
        {
            feltPlayer = true;
            currentState = State.chase;
        }

        if (life <= 0f)
        {
            Die();
            return;
        }

        if (_flashRoutine != null) StopCoroutine(_flashRoutine);
        _flashRoutine = StartCoroutine(FlashRed());

        // Squash rápido de impacto (se nada mais estiver animando a escala)
        if (GetComponent<PulseAnimation>() == null)
        {
            transform.DOKill(true);
            transform.localScale = _baseScale;
            transform.DOPunchScale(_baseScale * 0.2f, 0.18f, 6).SetLink(gameObject);
        }

        if (_knockbackRoutine != null) StopCoroutine(_knockbackRoutine);
        _knockbackRoutine = StartCoroutine(Knockback());
    }

    protected virtual void Die()
    {
        if (_isDead) return;
        _isDead = true; GameStats.EnemiesDefeated++;
        canAttack = false;

        if (_area != null)
            _area.OnEnemyDied(this);

        // Spawna os drops imediatamente (não precisa esperar a animação)
        SpawnDrops();

        // Desliga a lógica do inimigo pra ele não continuar perseguindo/atacando enquanto morre
        StopAllCoroutines();
        if (agent != null) agent.enabled = false;
        if (fisCollider != null) fisCollider.enabled = false;
        if (areaCollider != null) areaCollider.enabled = false;
        foreach (var c in GetComponentsInChildren<Collider2D>()) c.enabled = false;
        if (rb != null) rb.simulated = false;

        // Feedback
        Vector3 p = transform.position;
        FX.Burst(p, deathParticleColor, 14, 5f, 0.22f, 0.5f);
        FX.Ring(p, Color.white, 1.4f, 0.3f);
        FX.Bubbles(p, 6, 0.4f);
        GameFeel.Shake(0.28f);
        GameFeel.HitStop(0.06f);

        if (deathSound != null)
            AudioSource.PlayClipAtPoint(deathSound, transform.position);
        else
            Sfx.Play(SfxType.EnemyDie, 0.9f);

        // Animação de morte: flash branco → encolhe girando e some
        transform.DOKill();
        if (spriteRenderer != null) spriteRenderer.color = Color.white;

        Sequence deathSequence = DOTween.Sequence().SetLink(gameObject);
        deathSequence.Append(transform.DOScale(_baseScale * 1.25f, deathAnimDuration * 0.25f).SetEase(Ease.OutQuad));
        deathSequence.Append(transform.DOScale(Vector3.zero, deathAnimDuration * 0.75f).SetEase(Ease.InBack));
        deathSequence.Join(transform.DORotate(new Vector3(0, 0, Random.value < 0.5f ? 180f : -180f), deathAnimDuration * 0.75f, RotateMode.FastBeyond360));

        if (spriteRenderer != null)
            deathSequence.Join(spriteRenderer.DOFade(0f, deathAnimDuration * 0.75f));

        deathSequence.OnComplete(() => Destroy(gameObject));
    }

    private void SpawnDrops()
    {
        if (listTrashDrops == null) return;

        if (type == TypeDrop.fix)
        {
            foreach (TrashDrop drop in listTrashDrops)
            {
                if (drop.prefab == null) continue;
                for (int i = 0; i < drop.amount; i++)
                    Instantiate(drop.prefab, transform.position + RandomOffset(), Quaternion.identity);
            }
        }
        else
        {
            List<GameObject> pool = new List<GameObject>();
            foreach (TrashDrop drop in listTrashDrops)
                if (drop.prefab != null) pool.Add(drop.prefab);

            if (pool.Count > 0 && maxAmount > 0)
            {
                for (int i = 0; i < maxAmount; i++)
                {
                    int idx = Random.Range(0, pool.Count);
                    Instantiate(pool[idx], transform.position + RandomOffset(), Quaternion.identity);
                }
            }
        }
    }

    private Vector3 RandomOffset()
    {
        Vector3 offset = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f), 0);
        if (_area != null)
            return _area.ClampToBounds(transform.position + offset) - transform.position;
        return offset;
    }

    // ─────────────────────────────────────────────
    // TRIGGERS
    // ─────────────────────────────────────────────

    protected virtual void OnTriggerEnter2D(Collider2D collision)
    {
        if (_isDead) return;
        if (collision.isTrigger) return;
        if (!_playerInArea) return;

        PlayerMove tempPlayer = collision.gameObject.GetComponent<PlayerMove>();
        if (tempPlayer != null)
        {
            player = tempPlayer;
            feltPlayer = true;
            currentState = State.chase;
        }
    }

    protected virtual void OnTriggerExit2D(Collider2D collision)
    {
        if (_isDead) return;
        if (collision.isTrigger) return;

        PlayerMove tempPlayer = collision.gameObject.GetComponent<PlayerMove>();
        if (tempPlayer != null && !_playerInArea)
        {
            feltPlayer = false;
            currentState = State.patrol;
        }
    }

    protected virtual void OnCollisionEnter2D(Collision2D collision) { }
    protected virtual void OnCollisionExit2D(Collision2D collision) { }

    // ─────────────────────────────────────────────
    // ESTADOS
    // ─────────────────────────────────────────────

    protected virtual void Chase()
    {
        if (player == null)
        {
            player = FindFirstObjectByType<PlayerMove>();
            if (player == null) return;
        }

        if (agent == null) return;

        if (!agent.enabled)
            agent.enabled = true;

        if (!agent.isOnNavMesh)
            return;

        Vector3 destination = player.transform.position;

        if (_area != null && !_area.ContainsPoint(destination))
            destination = _area.ClampToBounds(destination);

        agent.isStopped = false;
        agent.SetDestination(destination);
    }

    protected virtual void Patrol()
    {
        // Fora da tela o EnemyCuller desliga o agente — respeitamos isso
        if (!AgentReady) return;

        agent.isStopped = false;

        if (!haveAPoint)
        {
            if (_area != null)
            {
                Bounds b = _area.Bounds;
                randomPoint = new Vector2(
                    Random.Range(b.min.x, b.max.x),
                    Random.Range(b.min.y, b.max.y));
            }
            else
            {
                randomPoint = new Vector2(
                    transform.position.x + Random.Range(-5f, 5f),
                    transform.position.y + Random.Range(-5f, 5f));
            }

            haveAPoint = true;
            agent.SetDestination(randomPoint);
        }

        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
        {
            if (!agent.hasPath || agent.velocity.sqrMagnitude == 0f)
                haveAPoint = false;
        }
    }

    protected virtual void SwitchStates()
    {
        switch (currentState)
        {
            case State.patrol: Patrol(); break;
            case State.chase: Chase(); break;
        }
    }

    // ─────────────────────────────────────────────
    // EFEITOS
    // ─────────────────────────────────────────────

    private void SpawnDamageNumber(float amount)
    {
        if (damageNumberPrefab == null) return;

        Vector3 spawnPos = transform.position + new Vector3(
            Random.Range(-0.3f, 0.3f), 0.5f, 0);

        GameObject obj = Instantiate(damageNumberPrefab, spawnPos, Quaternion.identity);
        var number = obj.GetComponent<DamageNumber>();
        if (number != null) number.Init(amount, Color.white);
    }

    private IEnumerator FlashRed()
    {
        if (spriteRenderer == null) yield break;
        spriteRenderer.color = new Color(1f, 0.35f, 0.35f, _baseColor.a);
        yield return new WaitForSeconds(flashDuration);
        if (!_isDead) spriteRenderer.color = _baseColor;
        _flashRoutine = null;
    }

    private IEnumerator Knockback()
    {
        if (player == null) yield break;

        bool useAgent = AgentReady;
        if (useAgent)
        {
            agent.isStopped = true;
            agent.updatePosition = false;
        }

        Vector3 direction = (transform.position - player.transform.position).normalized;
        float distance = Mathf.Clamp(knockbackForce * 0.15f, 0.2f, 1.2f);
        Vector3 targetPos = transform.position + direction * distance;

        if (_area != null)
            targetPos = _area.ClampToBounds(targetPos);

        // Não empurra pra dentro de parede
        if (useAgent && NavMesh.SamplePosition(targetPos, out NavMeshHit hit, 0.6f, NavMesh.AllAreas))
            targetPos = new Vector3(hit.position.x, hit.position.y, transform.position.z);

        yield return transform.DOMove(targetPos, 0.1f)
            .SetEase(Ease.OutQuad)
            .SetLink(gameObject)
            .WaitForCompletion();

        if (!_isDead && agent != null && agent.isActiveAndEnabled)
        {
            agent.Warp(transform.position);
            agent.updatePosition = true;
            if (agent.isOnNavMesh) agent.isStopped = false;
        }
        _knockbackRoutine = null;
    }
}
