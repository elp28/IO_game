using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

public class PlayerCombat : MonoBehaviour
{
    public enum WeaponType { Harpoon, Laser, Bomba }

    [Header("Sistema de Armas")]
    public WeaponType currentWeapon = WeaponType.Harpoon;
    [Tooltip("Cooldown do arpão.")]
    [SerializeField] private float cooldown = 0.5f;
    private float nextFireTime = 0f;

    [Header("Dano Base")]
    [SerializeField] private float baseDamage = 10f;

    [Header("Arma: Arpão")]
    [SerializeField] private GameObject harpoonPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float fireForce = 20f;

    [Header("Arma: Laser (atravessa inimigos)")]
    [SerializeField] private float laserCooldown = 0.9f;
    [SerializeField] private float laserRange = 7f;
    [SerializeField] private float laserDamageMultiplier = 0.8f;
    [SerializeField] private float laserWidth = 0.18f;
    [SerializeField] private Color laserColor = new Color(0.35f, 1f, 0.9f, 1f);

    [Header("Arma: Bomba (pulso sônico em área)")]
    [SerializeField] private float bombCooldown = 2f;
    [SerializeField] private float bombRadius = 2.6f;
    [SerializeField] private float bombDamageMultiplier = 1.6f;

    [Header("Mira Automática")]
    [SerializeField] private float detectionRadius = 8f;
    [SerializeField] private LayerMask enemyLayer;

    [Header("Teste no PC")]
    [SerializeField] private KeyCode attackKey = KeyCode.Space;
    [SerializeField] private KeyCode switchWeaponKey = KeyCode.Q;

    /// <summary>Disparado quando a arma muda (pra UI atualizar).</summary>
    public event Action<WeaponType> WeaponChanged;

    /// <summary>0 = pronto pra atirar, 1 = acabou de atirar.</summary>
    public float CooldownPercent
    {
        get
        {
            float total = GetCooldown(currentWeapon);
            return total <= 0f ? 0f : Mathf.Clamp01((nextFireTime - Time.time) / total);
        }
    }

    private Material _laserMaterial;
    private PlayerLife _life;

    void Awake()
    {
        _life = GetComponent<PlayerLife>();
    }

    void Update()
    {
        if (GameplayUI.IsPaused) return;
        if (Input.GetKeyDown(attackKey)) Shoot();
        if (Input.GetKeyDown(switchWeaponKey)) SwitchToNextWeapon();
    }

    public void Shoot()
    {
        if (!isActiveAndEnabled || GameplayUI.IsPaused) return;
        if (_life != null && _life.IsDead) return;
        if (Time.time < nextFireTime) return;

        nextFireTime = Time.time + GetCooldown(currentWeapon);

        switch (currentWeapon)
        {
            case WeaponType.Harpoon: ShootHarpoon(); break;
            case WeaponType.Laser:   ShootLaser();   break;
            case WeaponType.Bomba:   SonicPulse();   break;
        }
    }

    private float GetCooldown(WeaponType w) => w switch
    {
        WeaponType.Laser => laserCooldown,
        WeaponType.Bomba => bombCooldown,
        _ => cooldown
    };

    private Vector3 Origin => firePoint != null ? firePoint.position : transform.position;

    // ─────────────────────────────────────────────
    // ARPÃO
    // ─────────────────────────────────────────────

    private void ShootHarpoon()
    {
        if (harpoonPrefab == null || firePoint == null) return;

        GameObject harpoonObj = Instantiate(harpoonPrefab, firePoint.position, firePoint.rotation);
        Harpoon harpoonScript = harpoonObj.GetComponent<Harpoon>();

        if (harpoonScript != null)
        {
            harpoonScript.SetDamage(GetDamage());

            Transform target = GetNearestEnemy();
            Vector3 targetPosition;

            if (target != null)
            {
                Vector2 direction = (target.position - firePoint.position).normalized;
                targetPosition = target.position;
                harpoonObj.transform.right = direction;
            }
            else
            {
                targetPosition = firePoint.position + (firePoint.right * detectionRadius);
            }

            harpoonScript.Fire(firePoint, targetPosition, fireForce);
        }

        Sfx.Play(SfxType.Shoot, 0.8f);
        Recoil();
    }

    // ─────────────────────────────────────────────
    // LASER — feixe instantâneo que atravessa todos os inimigos na linha
    // ─────────────────────────────────────────────

    private void ShootLaser()
    {
        Vector3 origin = Origin;
        Transform target = GetNearestEnemy();
        Vector2 dir = target != null
            ? (Vector2)(target.position - origin).normalized
            : (Vector2)(firePoint != null ? firePoint.right : transform.right);

        // Para em paredes (colliders sólidos que não são inimigos)
        float length = laserRange;
        RaycastHit2D[] all = Physics2D.RaycastAll(origin, dir, laserRange);
        foreach (var h in all)
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            if (h.collider.GetComponentInParent<GenericEnemy>() != null) continue;
            if (h.collider.GetComponentInParent<PlayerLife>() != null) continue;
            length = Mathf.Min(length, h.distance);
            break;
        }

        // Dano em todos os inimigos no caminho
        var damaged = new HashSet<GenericEnemy>();
        RaycastHit2D[] hits = Physics2D.CircleCastAll(origin, laserWidth * 1.5f, dir, length, EnemyMask);
        float dmg = GetDamage() * laserDamageMultiplier;
        foreach (var h in hits)
        {
            if (h.collider == null || h.collider.isTrigger) continue;
            var enemy = h.collider.GetComponentInParent<GenericEnemy>();
            if (enemy == null || !damaged.Add(enemy)) continue;
            enemy.TakeDamage(dmg);
            FX.Burst(h.point, laserColor, 5, 3f, 0.12f, 0.3f);
        }

        Vector3 end = origin + (Vector3)(dir * length);
        DrawBeam(origin, end);
        FX.Burst(end, laserColor, 6, 2.5f, 0.14f, 0.3f);
        FX.Ring(origin, laserColor, 0.6f, 0.2f);

        Sfx.Play(SfxType.Laser, 0.7f);
        GameFeel.Shake(0.12f);
        Recoil();
    }

    private void DrawBeam(Vector3 from, Vector3 to)
    {
        var go = new GameObject("LaserBeam");
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        lr.useWorldSpace = true;
        lr.numCapVertices = 4;
        lr.sortingLayerID = FXSorting.TopLayerId;
        lr.sortingOrder = 1900;
        lr.material = LaserMaterial;
        lr.startColor = Color.white;
        lr.endColor = laserColor;

        float w = laserWidth;
        lr.widthMultiplier = w * 1.8f;
        DOTween.To(() => lr.widthMultiplier, x => lr.widthMultiplier = x, 0f, 0.22f)
               .SetEase(Ease.InQuad)
               .SetLink(go)
               .OnComplete(() => Destroy(go));
    }

    private Material LaserMaterial
    {
        get
        {
            if (_laserMaterial != null) return _laserMaterial;

            // Reaproveita o material da corda do arpão (já funciona no pipeline do projeto)
            if (harpoonPrefab != null)
            {
                var lr = harpoonPrefab.GetComponentInChildren<LineRenderer>(true);
                if (lr != null && lr.sharedMaterial != null) _laserMaterial = lr.sharedMaterial;
            }

            if (_laserMaterial == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (s == null) s = Shader.Find("Sprites/Default");
                if (s != null) _laserMaterial = new Material(s);
            }
            return _laserMaterial;
        }
    }

    // ─────────────────────────────────────────────
    // BOMBA — pulso sônico em volta do jogador
    // ─────────────────────────────────────────────

    private void SonicPulse()
    {
        Vector3 center = transform.position;
        float dmg = GetDamage() * bombDamageMultiplier;

        var damaged = new HashSet<GenericEnemy>();
        foreach (var col in Physics2D.OverlapCircleAll(center, bombRadius, EnemyMask))
        {
            if (col.isTrigger) continue;
            var enemy = col.GetComponentInParent<GenericEnemy>();
            if (enemy == null || !damaged.Add(enemy)) continue;
            enemy.TakeDamage(dmg);
        }

        Color c = new Color(0.55f, 0.85f, 1f, 0.9f);
        FX.Ring(center, c, bombRadius, 0.4f);
        FX.Ring(center, Color.white, bombRadius * 0.6f, 0.3f);
        FX.Bubbles(center, 14, bombRadius * 0.5f);

        Sfx.Play(SfxType.Bomb, 0.9f);
        GameFeel.Shake(0.45f);
        if (damaged.Count > 0) GameFeel.HitStop(0.05f);

        transform.DOKill(true);
        transform.DOPunchScale(transform.localScale * 0.25f, 0.3f, 6).SetLink(gameObject);
    }

    // ─────────────────────────────────────────────
    // HELPERS
    // ─────────────────────────────────────────────

    /// <summary>Camada de inimigos; se não configurada, considera tudo.</summary>
    private int EnemyMask => enemyLayer.value != 0 ? enemyLayer.value : Physics2D.AllLayers;

    private void Recoil()
    {
        transform.DOKill(true);
        transform.DOPunchScale(Vector3.Scale(transform.localScale, new Vector3(-0.12f, 0.12f, 0f)), 0.18f, 6).SetLink(gameObject);
    }

    private Transform GetNearestEnemy()
    {
        Collider2D[] hitEnemies = Physics2D.OverlapCircleAll(transform.position, detectionRadius, EnemyMask);
        Transform nearestEnemy = null;
        float minDistance = Mathf.Infinity;

        foreach (Collider2D col in hitEnemies)
        {
            var enemy = col.GetComponentInParent<GenericEnemy>();
            if (enemy == null || enemy.IsDead) continue;

            float distance = Vector2.Distance(transform.position, enemy.transform.position);
            if (distance < minDistance)
            {
                minDistance = distance;
                nearestEnemy = enemy.transform;
            }
        }
        return nearestEnemy;
    }

    public void SwitchToNextWeapon()
    {
        if (GameplayUI.IsPaused) return;

        int count = Enum.GetValues(typeof(WeaponType)).Length;
        currentWeapon = (WeaponType)(((int)currentWeapon + 1) % count);

        // Troca de arma não deve "travar" no cooldown longo da anterior
        nextFireTime = Mathf.Min(nextFireTime, Time.time + 0.15f);

        Sfx.Play(SfxType.UIClick);
        WeaponChanged?.Invoke(currentWeapon);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
        Gizmos.color = new Color(0.5f, 0.8f, 1f);
        Gizmos.DrawWireSphere(transform.position, bombRadius);
    }

    // ─────────────────────────────────────────────
    // API DE UPGRADES
    // ─────────────────────────────────────────────

    /// <summary>
    /// Atualiza o dano base. Chamado pelo PlayerUpgradeManager.
    /// </summary>
    public void SetDamage(float newDamage)
    {
        baseDamage = newDamage;
    }

    /// <summary>
    /// Retorna o dano base atual.
    /// </summary>
    public float GetDamage() => baseDamage;
}
