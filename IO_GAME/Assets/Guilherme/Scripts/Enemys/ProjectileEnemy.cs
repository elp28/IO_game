using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using DG.Tweening;

/// <summary>Inimigo à distância: se aproxima até o alcance e dispara projéteis.</summary>
public class ProjectileEnemy : GenericEnemy
{
    [Header("Projétil")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float shootRange = 6f;
    [Tooltip("Tempo de 'carga' antes do disparo (avisa o jogador).")]
    [SerializeField] private float windUp = 0.3f;

    private float _pathUpdateTimer;
    private const float PathUpdateInterval = 0.2f;

    protected override void Start()
    {
        base.Start();
        fisCollider = GetComponent<BoxCollider2D>();
        areaCollider = GetComponentInChildren<CircleCollider2D>();
        rb = GetComponent<Rigidbody2D>();
        agent = GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            agent.updateUpAxis = false;
            agent.updateRotation = false;
            agent.stoppingDistance = 0f;
        }
    }

    protected override void Update()
    {
        base.Update();
        if (IsDead) return;

        _pathUpdateTimer += Time.deltaTime;

        if (canAttack && !isAttack)
        {
            isAttack = true;
            StartCoroutine(ShootCycle());
        }
    }

    protected override void Chase()
    {
        if (player == null) return;

        if (agent != null && !agent.enabled) agent.enabled = true;

        float dist = Vector2.Distance(transform.position, player.transform.position);

        if (dist <= shootRange)
        {
            SetAgentStopped(true);
            canAttack = true;
        }
        else
        {
            SetAgentStopped(false);
            canAttack = false;

            if (_pathUpdateTimer >= PathUpdateInterval && AgentReady)
            {
                _pathUpdateTimer = 0f;
                agent.SetDestination(player.transform.position);
            }
        }
    }

    public override void OnPlayerExitedArea()
    {
        canAttack = false;
        isAttack = false;
        SetAgentStopped(false);
        base.OnPlayerExitedArea();
    }

    private IEnumerator ShootCycle()
    {
        if (player != null && projectilePrefab != null)
        {
            // Telegrafa o tiro: incha um pouco antes de disparar
            bool anim = CanAnimateScale;
            if (anim) transform.DOScale(BaseScale * 1.15f, windUp).SetEase(Ease.OutQuad).SetLink(gameObject);
            yield return new WaitForSeconds(windUp);
            if (anim) transform.DOScale(BaseScale, 0.12f).SetEase(Ease.OutBack).SetLink(gameObject);

            if (!IsDead && player != null && canAttack)
            {
                Vector3 origin = firePoint != null ? firePoint.position : transform.position;
                Vector2 direction = (player.transform.position - origin).normalized;

                GameObject proj = Instantiate(projectilePrefab, origin, Quaternion.identity);
                Projectil projectile = proj.GetComponent<Projectil>();
                if (projectile != null)
                    projectile.Fire(direction, damage);

                FX.Ring(origin, new Color(1f, 0.55f, 0.4f), 0.6f, 0.2f);
                Sfx.Play(SfxType.EnemyShoot, 0.6f);
            }
        }

        yield return new WaitForSeconds(cooldown);
        isAttack = false;
    }
}
