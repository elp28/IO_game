using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Partículas 2D procedurais e leves (sem assets): explosões, anéis, bolhas.
/// Usa pool de SpriteRenderers e um único Update — barato até no mobile.
///
///   FX.Burst(pos, cor);       // estilhaços
///   FX.Ring(pos, cor);        // onda de choque
///   FX.Bubbles(pos, 6);       // bolhinhas subindo (tema subaquático)
/// </summary>
public class FX : MonoBehaviour
{
    private enum Kind { Dot, Ring, Bubble }

    private class Particle
    {
        public SpriteRenderer sr;
        public Transform tr;
        public Vector2 velocity;
        public float drag;
        public float gravity;
        public float life;
        public float maxLife;
        public float startSize;
        public float endSize;
        public Color color;
        public float wobble;
        public float wobbleSeed;
        public bool softEdges;
        public bool active;
    }

    private static FX _instance;
    private static Sprite _dotSprite;
    private static Sprite _ringSprite;
    private static Material _unlitMaterial;
    private static bool _materialResolved;

    private readonly List<Particle> _pool = new List<Particle>();
    private readonly List<Particle> _active = new List<Particle>();

    private const int MaxParticles = 400;
    private const int SortingOrder = 2000;

    private static FX Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("[FX]");
                _instance = go.AddComponent<FX>();
            }
            return _instance;
        }
    }

    // ─────────────────────────────────────────────
    // SPRITES PROCEDURAIS
    // ─────────────────────────────────────────────

    public static Sprite DotSprite
    {
        get
        {
            if (_dotSprite == null) _dotSprite = CreatePixelSprite(PixelShape.Dot);
            return _dotSprite;
        }
    }

    public static Sprite RingSprite
    {
        get
        {
            if (_ringSprite == null) _ringSprite = CreatePixelSprite(PixelShape.Ring);
            return _ringSprite;
        }
    }

    private static Sprite _bubbleSprite;
    public static Sprite BubbleSprite
    {
        get
        {
            if (_bubbleSprite == null) _bubbleSprite = CreatePixelSprite(PixelShape.Bubble);
            return _bubbleSprite;
        }
    }

    private enum PixelShape { Dot, Ring, Bubble }

    /// <summary>Sprites minúsculos com filtro Point — partículas com cara de pixel art.</summary>
    private static Sprite CreatePixelSprite(PixelShape shape)
    {
        int size = shape switch { PixelShape.Dot => 4, PixelShape.Ring => 21, _ => 9 };
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Point,
            name = "FX_" + shape
        };

        float r = size * 0.5f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r;
                float dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                byte a = 0;

                switch (shape)
                {
                    case PixelShape.Dot:
                        // quadradinho 4x4 sem as quinas
                        bool corner = (x == 0 || x == size - 1) && (y == 0 || y == size - 1);
                        a = corner ? (byte)0 : (byte)255;
                        break;
                    case PixelShape.Ring:
                        a = (d <= r - 0.3f && d >= r - 2.3f) ? (byte)255 : (byte)0;
                        break;
                    case PixelShape.Bubble:
                        if (d <= r - 0.3f && d >= r - 1.4f) a = 255;          // contorno
                        else if (d < r - 1.4f) a = 70;                        // interior translúcido
                        if (x == 2 && y == size - 3) a = 255;                 // brilho
                        if (x == 3 && y == size - 3) a = 255;
                        if (x == 2 && y == size - 4) a = 255;
                        break;
                }
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    /// <summary>Material unlit pra partícula não ficar escura com as luzes 2D.</summary>
    private static Material UnlitMaterial
    {
        get
        {
            if (!_materialResolved)
            {
                _materialResolved = true;
                Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (s != null) _unlitMaterial = new Material(s) { name = "FX_Unlit" };
            }
            return _unlitMaterial;
        }
    }

    // ─────────────────────────────────────────────
    // API
    // ─────────────────────────────────────────────

    public static void Burst(Vector3 pos, Color color, int count = 10, float speed = 4f, float size = 0.22f, float life = 0.45f)
    {
        var fx = Instance;
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            float spd = speed * Random.Range(0.45f, 1.1f);
            float s = size * Random.Range(0.6f, 1.25f);
            Color c = Color.Lerp(color, Color.white, Random.Range(0f, 0.35f));
            fx.Emit(Kind.Dot, pos, dir * spd, drag: 5f, gravity: 0f, life * Random.Range(0.7f, 1.2f), s, 0f, c, 0f);
        }
    }

    public static void Ring(Vector3 pos, Color color, float radius = 1.2f, float life = 0.35f)
    {
        Instance.Emit(Kind.Ring, pos, Vector2.zero, 0f, 0f, life, radius * 0.25f, radius * 2f, color, 0f);
    }

    public static void Bubbles(Vector3 pos, int count = 5, float spread = 0.35f)
    {
        var fx = Instance;
        Color c = new Color(0.75f, 0.95f, 1f, 0.85f);
        for (int i = 0; i < count; i++)
        {
            Vector3 p = pos + (Vector3)(Random.insideUnitCircle * spread);
            Vector2 v = new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.8f, 1.8f));
            float s = Random.Range(0.08f, 0.2f);
            fx.Emit(Kind.Bubble, p, v, drag: 0.5f, gravity: -1.2f, Random.Range(0.8f, 1.5f), s, s * 1.15f, c, Random.Range(1.5f, 3f));
        }
    }

    /// <summary>Partículas que "sobem" suavemente — cura/brilho.</summary>
    /// <summary>Partícula de "neve marinha": surge e some devagar (efeito de profundidade).</summary>
    public static void Snow(Vector3 pos, Vector2 velocity, float size, float life, Color color)
    {
        var fx = Instance;
        int before = fx._active.Count;
        fx.Emit(Kind.Dot, pos, velocity, drag: 0f, gravity: 0f, life, size, size, color, 0.6f);
        if (fx._active.Count > before) fx._active[fx._active.Count - 1].softEdges = true;
    }

    public static void Sparkle(Vector3 pos, Color color, int count = 6, float spread = 0.5f)
    {
        var fx = Instance;
        for (int i = 0; i < count; i++)
        {
            Vector3 p = pos + (Vector3)(Random.insideUnitCircle * spread);
            Vector2 v = new Vector2(Random.Range(-0.2f, 0.2f), Random.Range(0.6f, 1.4f));
            float s = Random.Range(0.08f, 0.16f);
            fx.Emit(Kind.Dot, p, v, drag: 1.5f, gravity: 0f, Random.Range(0.5f, 0.9f), s, 0f, color, 0f);
        }
    }

    // ─────────────────────────────────────────────
    // INTERNO
    // ─────────────────────────────────────────────

    private void Emit(Kind kind, Vector3 pos, Vector2 velocity, float drag, float gravity, float life,
                      float startSize, float endSize, Color color, float wobble)
    {
        Particle p = GetParticle();
        if (p == null) return;

        p.sr.sprite = kind == Kind.Dot ? DotSprite : kind == Kind.Ring ? RingSprite : BubbleSprite;
        p.tr.position = new Vector3(pos.x, pos.y, 0f);
        p.tr.localScale = Vector3.one * startSize;
        p.velocity = velocity;
        p.drag = drag;
        p.gravity = gravity;
        p.life = 0f;
        p.maxLife = Mathf.Max(0.05f, life);
        p.startSize = startSize;
        p.endSize = endSize;
        p.color = color;
        p.wobble = wobble;
        p.wobbleSeed = Random.value * 10f;
        p.softEdges = false;
        p.sr.color = color;
        p.sr.gameObject.SetActive(true);
        p.active = true;
        _active.Add(p);
    }

    private Particle GetParticle()
    {
        for (int i = 0; i < _pool.Count; i++)
            if (!_pool[i].active) return _pool[i];

        if (_pool.Count >= MaxParticles)
        {
            // recicla a mais antiga
            if (_active.Count == 0) return null;
            Particle oldest = _active[0];
            _active.RemoveAt(0);
            oldest.active = false;
            return oldest;
        }

        var go = new GameObject("p");
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerID = FXSorting.TopLayerId;
        sr.sortingOrder = SortingOrder;
        if (UnlitMaterial != null) sr.sharedMaterial = UnlitMaterial;
        go.SetActive(false);

        var p = new Particle { sr = sr, tr = go.transform };
        _pool.Add(p);
        return p;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        for (int i = _active.Count - 1; i >= 0; i--)
        {
            Particle p = _active[i];
            p.life += dt;
            float t = p.life / p.maxLife;

            if (t >= 1f)
            {
                p.active = false;
                p.sr.gameObject.SetActive(false);
                _active.RemoveAt(i);
                continue;
            }

            p.velocity *= Mathf.Clamp01(1f - p.drag * dt);
            p.velocity.y -= p.gravity * dt;

            Vector3 pos = p.tr.position + (Vector3)(p.velocity * dt);
            if (p.wobble > 0f)
                pos.x += Mathf.Sin((Time.time + p.wobbleSeed) * p.wobble * 3f) * 0.004f;
            p.tr.position = pos;

            float size = Mathf.Lerp(p.startSize, p.endSize, EaseOut(t));
            p.tr.localScale = new Vector3(size, size, 1f);

            Color c = p.color;
            c.a = p.color.a * (p.softEdges ? Mathf.Sin(t * Mathf.PI) : (1f - t * t));
            p.sr.color = c;
        }
    }

    private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }
}

/// <summary>Camada de sorting mais alta do projeto — efeitos sempre visíveis por cima do cenário.</summary>
public static class FXSorting
{
    public static int TopLayerId
    {
        get
        {
            var layers = SortingLayer.layers;
            return layers.Length > 0 ? layers[layers.Length - 1].id : 0;
        }
    }
}
