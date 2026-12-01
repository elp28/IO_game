using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vida ambiente discreta na cena de jogo:
///  • "neve marinha" — partículas em suspensão que flutuam devagar (profundidade)
///  • brilhos ocasionais no lixo solto (chama o olhar para o que dá pra coletar)
/// Tudo leve, com limite de partículas, pensado para celular.
/// </summary>
public class AmbientFX : MonoBehaviour
{
    [SerializeField] private float snowPerSecond = 9f;
    [SerializeField] private float glintInterval = 0.35f;

    private Camera _cam;
    private float _snowAcc;
    private float _nextGlint;
    private readonly List<TrashItemGeneric> _trash = new List<TrashItemGeneric>();
    private float _nextTrashScan;

    void Start()
    {
        _cam = Camera.main;
        // Começa com a água já "povoada"
        for (int i = 0; i < 25; i++) SpawnSnow(true);
    }

    void Update()
    {
        if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }
        if (Time.timeScale <= 0f) return;

        _snowAcc += snowPerSecond * Time.deltaTime;
        while (_snowAcc >= 1f)
        {
            _snowAcc -= 1f;
            SpawnSnow(false);
        }

        if (Time.time >= _nextTrashScan)
        {
            _nextTrashScan = Time.time + 1.5f;
            _trash.Clear();
            _trash.AddRange(FindObjectsByType<TrashItemGeneric>(FindObjectsSortMode.None));
        }

        if (Time.time >= _nextGlint && _trash.Count > 0)
        {
            _nextGlint = Time.time + glintInterval;
            var t = _trash[Random.Range(0, _trash.Count)];
            if (t != null && t.CanBeCollected && IsOnScreen(t.transform.position))
            {
                Vector3 p = t.transform.position + (Vector3)(Random.insideUnitCircle * 0.2f);
                FX.Snow(p, Vector2.up * 0.15f, 0.12f, 0.45f, new Color(1f, 1f, 0.92f, 0.95f));
            }
        }
    }

    private void SpawnSnow(bool anywhere)
    {
        if (!_cam.orthographic) return;
        float h = _cam.orthographicSize;
        float w = h * _cam.aspect;
        Vector3 c = _cam.transform.position;

        Vector3 pos = new Vector3(c.x + Random.Range(-w, w) * 1.1f, c.y + Random.Range(-h, h) * 1.1f, 0f);
        Vector2 vel = new Vector2(Random.Range(-0.08f, 0.12f), Random.Range(-0.18f, -0.04f));
        float size = Random.Range(0.035f, 0.075f);
        float life = Random.Range(3.5f, 6.5f);
        float a = Random.Range(0.18f, 0.4f);
        FX.Snow(pos, vel, size, life, new Color(0.75f, 0.9f, 1f, a));
    }

    private bool IsOnScreen(Vector3 world)
    {
        Vector3 v = _cam.WorldToViewportPoint(world);
        return v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
    }
}
