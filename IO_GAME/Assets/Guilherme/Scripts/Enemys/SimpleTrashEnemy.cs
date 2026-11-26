using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using DG.Tweening;

/// <summary>Inimigo corpo-a-corpo: persegue e causa dano por contato.</summary>
public class SimpleTrashEnemy : GenericEnemy
{
    private PlayerLife _playerLife;
    private float _pathUpdateTimer;
    private const float PathUpdateInterval = 0.2f; // atualiza rota 5x por segundo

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
            StartCoroutine(CicleDamage());
        }
    }

    protected override void OnCollisionEnter2D(Collision2D collision)
    {
        base.OnCollisionEnter2D(collision);
        if (IsDead) return;

        PlayerLife playerLife = collision.gameObject.GetComponent<PlayerLife>();
        if (playerLife != null)
        {
            SetAgentStopped(true);
            _playerLife = playerLife;
            canAttack = true;
        }
    }

    protected override void OnCollisionExit2D(Collision2D collision)
    {
        base.OnCollisionExit2D(collision);
        if (IsDead) return;

        if (collision.gameObject.GetComponent<PlayerLife>() != null)
        {
            SetAgentStopped(false);
            canAttack = false;
        }
    }

    IEnumerator CicleDamage()
    {
        if (_playerLife != null && !_playerLife.IsDead)
        {
            // "Mordida": pulsa ao causar dano
            if (CanAnimateScale)
            {
                transform.DOKill(true);
                transform.DOPunchScale(BaseScale * 0.18f, 0.18f, 4).SetLink(gameObject);
            }
            _playerLife.TakeDamage(damage);
        }

        yield return new WaitForSeconds(cooldown);
        isAttack = false;
    }

    protected override void Chase()
    {
        // Atualiza rota só a cada PathUpdateInterval — não todo frame
        if (_pathUpdateTimer >= PathUpdateInterval)
        {
            _pathUpdateTimer = 0f;
            base.Chase();
        }
    }
}
