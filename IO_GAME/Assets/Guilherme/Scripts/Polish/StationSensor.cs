using UnityEngine;

/// <summary>
/// Descobre se um ponto está dentro de uma estação de reciclagem consultando a física
/// diretamente. Mais confiável que contar OnTriggerEnter/Exit (eventos podem se perder
/// quando a estação aparece com o jogador em cima, colliders são desligados etc.).
/// </summary>
public static class StationSensor
{
    private static readonly Collider2D[] _hits = new Collider2D[16];

    /// <summary>Raio de tolerância em volta do jogador.</summary>
    public const float Radius = 0.3f;

    public static BoxCollect Find(Vector2 position)
    {
        int count = Physics2D.OverlapCircle(position, Radius, ContactFilter2D.noFilter, _hits);
        BoxCollect best = null;
        float bestDist = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            Collider2D c = _hits[i];
            if (c == null || !c.enabled || !c.isTrigger) continue;

            BoxCollect box = c.GetComponent<BoxCollect>();
            if (box == null) box = c.GetComponentInParent<BoxCollect>();
            if (box == null || !box.isActiveAndEnabled) continue;

            float d = ((Vector2)c.bounds.center - position).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                best = box;
            }
        }
        return best;
    }
}
