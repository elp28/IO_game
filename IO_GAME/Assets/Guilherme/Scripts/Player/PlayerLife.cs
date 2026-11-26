using System;
using System.Collections;
using UnityEngine;
using DG.Tweening;

public class PlayerLife : MonoBehaviour
{
    [SerializeField] float maxLife = 100f;
    private float currentLife;
    private PlayerCollect playerBag;
    public float LifePercent => maxLife > 0f ? Mathf.Clamp01(currentLife / maxLife) : 0f;
    public float MaxLife => maxLife;

    [SerializeField] float maxOxygen = 60f;
    float currentOxygen;
    public float oxygenPercent => maxOxygen > 0f ? Mathf.Clamp01(currentOxygen / maxOxygen) : 0f;
    public float MaxOxygen => maxOxygen;

    [SerializeField] private GameObject damageNumberPrefab;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private float flashDuration = 0.12f;

    [Header("Invencibilidade após dano")]
    [SerializeField] private float invulnerabilityTime = 0.35f;

    [Header("Regeneração Passiva")]
    [SerializeField] private float regenDelay = 5f;
    [SerializeField] private float regenPerSecond = 2f;

    [Header("Regeneração na Estação")]
    [SerializeField] private float stationLifeRegenPerSecond = 20f;
    [SerializeField] private float stationOxyRegenPerSecond = 40f;

    bool isAtStation;
    private int _stationContacts;
    private float _timeSinceLastDamage;
    private float _invulnerableUntil;
    private bool _forceInvulnerable;
    private bool _isDead;
    private float _nextStationSparkle;
    private Color _baseColor = Color.white;
    private Coroutine _flashRoutine;

    // ─────────────────────────────────────────────
    // EVENTOS / ESTADO
    // ─────────────────────────────────────────────

    public event Action<float> Damaged;
    public event Action Died;

    public bool IsDead => _isDead;
    public bool IsAtStation => isAtStation;

    void Awake()
    {
        currentLife = maxLife;
        currentOxygen = maxOxygen;
        if (spriteRenderer != null) _baseColor = spriteRenderer.color;
    }

    void Start()
    {
        playerBag = GetComponent<PlayerCollect>();
        _timeSinceLastDamage = regenDelay;
    }

    void Update()
    {
        if (_isDead) return;

        if (isAtStation)
        {
            RegenAtStation();
            return;
        }

        if (currentOxygen > 0f)
        {
            currentOxygen = Mathf.Max(0f, currentOxygen - Time.deltaTime);
        }
        else
        {
            GameplayUI.Toast("Sem oxigênio!", UITheme.Oxygen, 0f);
            Die();
            return;
        }

        _timeSinceLastDamage += Time.deltaTime;
        if (_timeSinceLastDamage >= regenDelay && currentLife < maxLife)
            currentLife = Mathf.Min(currentLife + regenPerSecond * Time.deltaTime, maxLife);
    }

    private void RegenAtStation()
    {
        bool healing = currentLife < maxLife || currentOxygen < maxOxygen;

        if (currentLife < maxLife)
            currentLife = Mathf.Min(currentLife + stationLifeRegenPerSecond * Time.deltaTime, maxLife);

        if (currentOxygen < maxOxygen)
            currentOxygen = Mathf.Min(currentOxygen + stationOxyRegenPerSecond * Time.deltaTime, maxOxygen);

        // Feedback visual de "recarga" enquanto enche
        if (healing && Time.time >= _nextStationSparkle)
        {
            _nextStationSparkle = Time.time + 0.18f;
            FX.Bubbles(transform.position + Vector3.down * 0.2f, 2, 0.4f);
        }
    }

    // ─────────────────────────────────────────────
    // DANO
    // ─────────────────────────────────────────────

    public void TakeDamage(float damage)
    {
        if (_isDead || damage <= 0f) return;
        if (_forceInvulnerable || Time.time < _invulnerableUntil) return;

        currentLife -= damage;
        _timeSinceLastDamage = 0f;
        _invulnerableUntil = Time.time + invulnerabilityTime;

        SpawnDamageNumber(damage);
        if (_flashRoutine != null) StopCoroutine(_flashRoutine);
        _flashRoutine = StartCoroutine(FlashRed());

        Sfx.Play(SfxType.PlayerHurt);
        GameFeel.Shake(0.35f);
        FX.Burst(transform.position, UITheme.Danger, 8, 3.5f, 0.18f);

        Damaged?.Invoke(damage);

        if (currentLife <= 0f)
            Die();
    }

    /// <summary>Usado no fim de jogo para ignorar qualquer dano extra.</summary>
    public void SetInvulnerable(bool value) => _forceInvulnerable = value;

    void OnTriggerEnter2D(Collider2D collider)
    {
        if (collider.GetComponent<BoxCollect>() == null) return;
        _stationContacts++;
        if (!isAtStation && !_isDead)
        {
            isAtStation = true;
            if (currentLife < maxLife || currentOxygen < maxOxygen * 0.98f)
            {
                Sfx.Play(SfxType.UIOpen, 0.7f);
                FloatingText.Spawn(transform.position + Vector3.up * 0.8f, "Recarregando", UITheme.Oxygen, 3.2f);
            }
        }
    }

    void OnTriggerExit2D(Collider2D collider)
    {
        if (collider.GetComponent<BoxCollect>() == null) return;
        _stationContacts = Mathf.Max(0, _stationContacts - 1);
        if (_stationContacts == 0) isAtStation = false;
    }

    void Die()
    {
        if (_isDead) return;
        _isDead = true;
        currentLife = Mathf.Max(0f, currentLife);

        if (playerBag != null)
            playerBag.ClearBag();

        Died?.Invoke();

        // Animação de "desmaio": gira, encolhe um pouco e desbota
        GameFeel.Shake(0.6f);
        FX.Burst(transform.position, UITheme.Danger, 16, 5f, 0.22f, 0.6f);
        FX.Bubbles(transform.position, 10, 0.5f);

        var rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        transform.DOKill();
        transform.DORotate(new Vector3(0, 0, transform.eulerAngles.z + 200f), 1.2f, RotateMode.FastBeyond360)
                 .SetEase(Ease.OutCubic).SetLink(gameObject);
        if (spriteRenderer != null)
            spriteRenderer.DOColor(new Color(0.5f, 0.55f, 0.65f, 0.55f), 1f).SetLink(gameObject);

        if (GameManager.instance != null)
            GameManager.instance.TriggerGameOver();
    }

    private void SpawnDamageNumber(float amount)
    {
        if (damageNumberPrefab == null) return;

        Vector3 spawnPos = transform.position + new Vector3(UnityEngine.Random.Range(-0.3f, 0.3f), 0.5f, 0);
        GameObject obj = Instantiate(damageNumberPrefab, spawnPos, Quaternion.identity);
        var number = obj.GetComponent<DamageNumber>();
        if (number != null) number.Init(amount, UITheme.Danger);
    }

    private IEnumerator FlashRed()
    {
        if (spriteRenderer == null) yield break;

        spriteRenderer.color = Color.red;
        yield return new WaitForSeconds(flashDuration);

        // Pisca durante a invencibilidade
        while (!_isDead && Time.time < _invulnerableUntil)
        {
            spriteRenderer.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, 0.45f);
            yield return new WaitForSeconds(0.06f);
            spriteRenderer.color = _baseColor;
            yield return new WaitForSeconds(0.06f);
        }

        if (!_isDead) spriteRenderer.color = _baseColor;
        _flashRoutine = null;
    }

    // ─────────────────────────────────────────────
    // API DE UPGRADES
    // ─────────────────────────────────────────────

    /// <summary>Muda a vida máxima. Se aumentar, cura a diferença.</summary>
    public void SetMaxLife(float newMax)
    {
        newMax = Mathf.Max(1f, newMax);
        float gained = newMax - maxLife;
        maxLife = newMax;
        currentLife = Mathf.Clamp(currentLife + Mathf.Max(0f, gained), 0f, maxLife);
    }

    /// <summary>Muda o tanque de oxigênio e o enche.</summary>
    public void SetMaxOxygen(float newMax)
    {
        maxOxygen = Mathf.Max(1f, newMax);
        currentOxygen = maxOxygen;
    }
}
