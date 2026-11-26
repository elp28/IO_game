using UnityEngine;
using UnityEngine.AI;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;

/// <summary>Inimigo "ninho": mantém distância e libera lacaios periodicamente.</summary>
public class ShootEnemy : GenericEnemy
{
    [Header("Spawn Settings")]
    [SerializeField] GameObject shotPrefab;
    [SerializeField] float distacePlayer = 5;
    [SerializeField] int maxSpawnedEnemies = 4;

    private readonly List<GameObject> activeSpawns = new List<GameObject>();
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
            agent.stoppingDistance = distacePlayer;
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

    IEnumerator CicleDamage()
    {
        activeSpawns.RemoveAll(enemy => enemy == null);

        if (shotPrefab != null && activeSpawns.Count < maxSpawnedEnemies)
        {
            // "Contração" antes de liberar o lacaio
            if (CanAnimateScale)
            {
                transform.DOKill(true);
                transform.DOPunchScale(BaseScale * 0.25f, 0.35f, 5).SetLink(gameObject);
            }
            yield return new WaitForSeconds(0.2f);

            if (!IsDead)
            {
                GameObject newEnemy = Instantiate(shotPrefab, transform.position, Quaternion.identity);
                activeSpawns.Add(newEnemy);

                FX.Ring(transform.position, new Color(0.7f, 1f, 0.5f), 1f, 0.3f);
                FX.Bubbles(transform.position, 4, 0.3f);
                Sfx.Play(SfxType.Spawn, 0.6f);
            }
        }

        yield return new WaitForSeconds(cooldown);
        isAttack = false;
    }

    protected override void Chase()
    {
        if (!feltPlayer || player == null || agent == null) return;

        if (!agent.enabled) agent.enabled = true;
        if (!agent.isOnNavMesh) return;

        float distanceToPlayer = Vector2.Distance(transform.position, player.transform.position);

        if (distanceToPlayer > agent.stoppingDistance)
        {
            agent.isStopped = false;
            canAttack = false;

            if (_pathUpdateTimer >= PathUpdateInterval)
            {
                _pathUpdateTimer = 0f;
                agent.SetDestination(player.transform.position);
            }
        }
        else
        {
            agent.isStopped = true;
            canAttack = true;
        }
    }

    public override void OnPlayerExitedArea()
    {
        canAttack = false;
        base.OnPlayerExitedArea();
    }
}
