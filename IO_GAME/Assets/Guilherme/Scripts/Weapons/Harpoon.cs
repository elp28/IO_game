using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

public class Harpoon : MonoBehaviour
{
    // Dano recebido do PlayerCombat no momento do disparo
    private float damage;

    [SerializeField] private float returnSpeed = 30f;
    [SerializeField] private LineRenderer lineRenderer;
    [Tooltip("Tempo máximo de vida (segurança caso o jogador suma).")]
    [SerializeField] private float maxLifetime = 4f;

    private Transform firePoint;
    private bool isReturning = false;
    private Tween moveTween;
    private float _returnSpeedCurrent;

    // Cada inimigo só leva dano uma vez por arremesso (ida e volta)
    private readonly HashSet<GenericEnemy> _alreadyHit = new HashSet<GenericEnemy>();

    public void SetDamage(float newDamage)
    {
        damage = newDamage;
    }

    /// <summary>
    /// Inicia o disparo em direção ao alvo.
    /// </summary>
    public void Fire(Transform origin, Vector3 targetPosition, float speed)
    {
        firePoint = origin;
        isReturning = false;

        if (lineRenderer != null)
            lineRenderer.positionCount = 2;

        float distance = Vector3.Distance(transform.position, targetPosition);
        float duration = Mathf.Max(0.05f, distance / Mathf.Max(0.01f, speed));

        moveTween = transform.DOMove(targetPosition, duration)
            .SetEase(Ease.OutQuad)
            .SetLink(gameObject)
            .OnComplete(ReturnToPlayer);

        Destroy(gameObject, maxLifetime);
    }

    void Update()
    {
        if (lineRenderer != null && firePoint != null)
        {
            lineRenderer.SetPosition(0, firePoint.position);
            lineRenderer.SetPosition(1, transform.position);
        }

        if (!isReturning) return;

        if (firePoint == null)
        {
            Destroy(gameObject);
            return;
        }

        // Volta acelerando, como se a corda estivesse sendo recolhida
        _returnSpeedCurrent = Mathf.Min(_returnSpeedCurrent + returnSpeed * 3f * Time.deltaTime, returnSpeed);
        transform.position = Vector3.MoveTowards(transform.position, firePoint.position, _returnSpeedCurrent * Time.deltaTime);

        Vector3 toPlayer = firePoint.position - transform.position;
        if (toPlayer.sqrMagnitude > 0.0001f) transform.right = -toPlayer.normalized;

        if (toPlayer.sqrMagnitude < 0.25f)
            Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.isTrigger) return;
        if (collision.CompareTag("Player") || collision.CompareTag("Trash")) return;
        if (collision.GetComponentInParent<PlayerLife>() != null) return;

        GenericEnemy enemy = collision.GetComponentInParent<GenericEnemy>();
        if (enemy != null)
        {
            if (enemy.IsDead || !_alreadyHit.Add(enemy)) return;

            enemy.TakeDamage(damage);
            FX.Burst(transform.position, Color.white, 6, 3.5f, 0.12f, 0.25f);
            GameFeel.HitStop(0.035f);
        }
        else if (!isReturning)
        {
            // bateu em parede/cenário
            FX.Burst(transform.position, new Color(0.8f, 0.9f, 1f), 4, 2f, 0.1f, 0.25f);
            Sfx.Play(SfxType.Hit, 0.35f, 1.4f);
        }

        if (!isReturning)
            ReturnToPlayer();
    }

    private void ReturnToPlayer()
    {
        if (isReturning) return;
        isReturning = true;
        _returnSpeedCurrent = returnSpeed * 0.3f;

        if (moveTween != null)
            moveTween.Kill();
    }

    private void OnDestroy()
    {
        if (moveTween != null)
            moveTween.Kill();
    }
}
