using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

[RequireComponent(typeof(Collider2D))]
public class PollutedArea : MonoBehaviour
{
    [Header("Configuração")]
    [SerializeField] private GameObject station;

    private List<GenericEnemy> _enemies = new List<GenericEnemy>();
    private Collider2D _areaBounds;
    private bool _isCleared = false;
    private bool _playerInside = false;

    public bool IsCleared => _isCleared;
    public int EnemyCount => _enemies.Count;
    public Bounds Bounds => _areaBounds.bounds;

    void Start()
    {
        _areaBounds = GetComponent<Collider2D>();

        Collider2D[] hits = Physics2D.OverlapBoxAll(
            _areaBounds.bounds.center,
            _areaBounds.bounds.size,
            0f
        );

        foreach (var hit in hits)
            TryRegisterEnemy(hit.GetComponent<GenericEnemy>());

        if (station != null) station.SetActive(false);

        if (GameManager.instance != null) GameManager.instance.RegisterArea();

        // Área sem nenhum inimigo: considera limpa logo de cara
        if (_enemies.Count == 0) StartCoroutine(ClearIfStillEmpty());

        // Checa inimigos spawnados em runtime
        StartCoroutine(WatchForNewEnemies());
    }

    /// <summary>
    /// Registra um inimigo na área. Seguro chamar múltiplas vezes.
    /// </summary>
    public void TryRegisterEnemy(GenericEnemy enemy)
    {
        if (enemy == null || _enemies.Contains(enemy)) return;
        _enemies.Add(enemy);
        enemy.SetArea(this);

        if (_playerInside)
        {
            enemy.OnPlayerEnteredArea();
            AreaUIManager.instance?.UpdateEnemyCount(this);
        }
    }

    /// <summary>
    /// Fica checando se novos inimigos apareceram dentro da área (spawnados em runtime).
    /// </summary>
    private IEnumerator WatchForNewEnemies()
    {
        while (!_isCleared)
        {
            yield return new WaitForSeconds(0.5f);

            Collider2D[] hits = Physics2D.OverlapBoxAll(
                _areaBounds.bounds.center,
                _areaBounds.bounds.size,
                0f
            );

            foreach (var hit in hits)
                TryRegisterEnemy(hit.GetComponent<GenericEnemy>());
        }
    }

    void OnTriggerEnter2D(Collider2D col)
    {
        if (col.GetComponent<PlayerMove>() == null) return;

        _playerInside = true;

        foreach (var enemy in _enemies)
            if (enemy != null) enemy.OnPlayerEnteredArea();

        AreaUIManager.instance?.ShowArea(this);
    }

    void OnTriggerExit2D(Collider2D col)
    {
        if (col.GetComponent<PlayerMove>() == null) return;

        _playerInside = false;

        foreach (var enemy in _enemies)
            if (enemy != null) enemy.OnPlayerExitedArea();

        AreaUIManager.instance?.HideArea();
    }

    private IEnumerator ClearIfStillEmpty()
    {
        // dá tempo de inimigos spawnados em runtime se registrarem
        yield return new WaitForSeconds(1f);
        _enemies.RemoveAll(e => e == null);
        if (_enemies.Count == 0) ClearArea();
    }

    public void OnEnemyDied(GenericEnemy enemy)
    {
        if (_isCleared) return;
        _enemies.Remove(enemy);
        _enemies.RemoveAll(e => e == null);
        AreaUIManager.instance?.UpdateEnemyCount(this);

        if (_enemies.Count == 0)
            ClearArea();
    }

    private void ClearArea()
    {
        if (_isCleared) return;
        _isCleared = true;

        if (AreaUIManager.instance != null && _playerInside) AreaUIManager.instance.OnAreaCleared(this);

        Sfx.Play(SfxType.AreaCleared);
        GameFeel.Shake(0.2f);

        if (station != null)
        {
            station.SetActive(true);

            // Estação "surge" com destaque
            Vector3 p = station.transform.position;
            FX.Ring(p, UITheme.Accent, 2.5f, 0.6f);
            FX.Ring(p, Color.white, 1.5f, 0.45f);
            FX.Bubbles(p, 14, 0.8f);
            FX.Sparkle(p, UITheme.Accent, 12, 1f);

            if (station.GetComponent<AppearAnimation>() == null)
            {
                Transform t = station.transform;
                Vector3 baseScale = t.localScale;
                t.localScale = Vector3.zero;
                t.DOScale(baseScale, 0.6f).SetEase(Ease.OutBack).SetLink(station);
            }
        }

        if (GameManager.instance != null) GameManager.instance.OnAreaCleared();
    }

    public bool ContainsPoint(Vector3 point)
    {
        return _areaBounds.bounds.Contains(point);
    }

    public Vector3 ClampToBounds(Vector3 point)
    {
        Bounds b = _areaBounds.bounds;
        return new Vector3(
            Mathf.Clamp(point.x, b.min.x, b.max.x),
            Mathf.Clamp(point.y, b.min.y, b.max.y),
            point.z
        );
    }
}