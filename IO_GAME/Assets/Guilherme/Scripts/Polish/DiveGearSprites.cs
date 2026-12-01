using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sprites pixel art "de equipamento de mergulho", desenhados por código:
///  • Escotilha (porthole) com rebites — botões de ação
///  • Mostrador de sonar — fundo do joystick
///  • Manopla de válvula — alavanca do joystick
///  • Tubo de manômetro — sombreamento das barras de vida/oxigênio
/// Todos com filtro Point, contorno escuro e luz vindo do alto à esquerda,
/// como o resto da arte do jogo.
/// </summary>
public static class DiveGearSprites
{
    public enum Rim { Brass, Mint, Navy, Disabled }

    private static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

    // 32 texels × 5 = 160 unidades de UI (o tamanho dos botões do HUD)
    private const float UIPPU = 100f / UITheme.PixelSize;

    private static readonly Color Brass     = new Color32(232, 158, 52, 255);
    private static readonly Color BrassLt   = new Color32(255, 214, 128, 255);
    private static readonly Color BrassDk   = new Color32(150, 86, 22, 255);
    private static readonly Color Steel     = new Color32(92, 108, 120, 255);
    private static readonly Color SteelLt   = new Color32(140, 156, 168, 255);
    private static readonly Color SteelDk   = new Color32(52, 62, 72, 255);
    private static readonly Color Glass     = new Color32(18, 44, 62, 255);
    private static readonly Color GlassLt   = new Color32(44, 96, 122, 255);
    private static readonly Color GlassShine= new Color32(150, 214, 236, 255);

    private static void RimColors(Rim rim, out Color fill, out Color light, out Color dark)
    {
        switch (rim)
        {
            case Rim.Mint:     fill = UITheme.Mint;      light = UITheme.MintLt;    dark = UITheme.MintDk;  break;
            case Rim.Navy:     fill = UITheme.NavyLight; light = new Color32(70, 124, 150, 255); dark = UITheme.NavyDark; break;
            case Rim.Disabled: fill = Steel;             light = SteelLt;           dark = SteelDk;         break;
            default:           fill = Brass;             light = BrassLt;           dark = BrassDk;         break;
        }
    }

    // ─────────────────────────────────────────────
    // ESCOTILHA (botões redondos)
    // ─────────────────────────────────────────────

    public static Sprite Porthole(Rim rim, bool pressed)
    {
        string key = $"porthole_{rim}_{pressed}";
        if (_cache.TryGetValue(key, out Sprite s) && s != null) return s;

        RimColors(rim, out Color fill, out Color light, out Color dark);
        const int size = 32;
        s = Draw(size, (x, y, d, ang) =>
        {
            if (d > 15.6f) return Color.clear;
            if (d > 14.6f) return UITheme.Ink;

            // aro metálico com luz vindo do alto-esquerda
            if (d > 11.4f)
            {
                // rebites a cada 45°
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f + Mathf.PI / 8f;
                    float rx = 15.5f + Mathf.Cos(a) * 13f, ry = 15.5f + Mathf.Sin(a) * 13f;
                    float rd = Mathf.Max(Mathf.Abs(x - rx), Mathf.Abs(y - ry));
                    if (rd < 0.6f) return pressed ? dark : light;
                    if (rd < 1.1f && x > rx && y < ry) return UITheme.Ink;   // sombra do rebite
                }
                float lightAmt = Mathf.Cos(ang - 2.356f); // 135° = alto-esquerda
                if (pressed) lightAmt -= 0.4f;
                if (lightAmt > 0.55f && d > 13.4f) return light;
                if (lightAmt < -0.45f) return dark;
                return fill;
            }
            if (d > 10.6f) return UITheme.Ink;

            // vidro
            Color g = pressed ? Color.Lerp(Glass, UITheme.Ink, 0.4f) : Glass;
            float glassLight = Mathf.Cos(ang - 2.356f);
            if (!pressed && d > 7.5f && d < 9.5f && glassLight > 0.82f) return GlassShine;     // reflexo
            if (!pressed && d > 8.6f && glassLight > 0.2f) return GlassLt;
            return g;
        });
        _cache[key] = s;
        return s;
    }

    /// <summary>Disco sólido (para a sobreposição radial de recarga).</summary>
    public static Sprite Disc
    {
        get
        {
            if (_cache.TryGetValue("disc", out Sprite s) && s != null) return s;
            s = Draw(32, (x, y, d, a) => d <= 10.6f ? Color.white : Color.clear);
            _cache["disc"] = s;
            return s;
        }
    }

    /// <summary>Anel fino — "pulso" quando a arma fica pronta.</summary>
    public static Sprite ReadyRing
    {
        get
        {
            if (_cache.TryGetValue("readyring", out Sprite s) && s != null) return s;
            s = Draw(32, (x, y, d, a) => d <= 15.6f && d > 14.4f ? Color.white : Color.clear);
            _cache["readyring"] = s;
            return s;
        }
    }

    // ─────────────────────────────────────────────
    // SONAR (fundo do joystick)
    // ─────────────────────────────────────────────

    public static Sprite SonarDial
    {
        get
        {
            if (_cache.TryGetValue("sonar", out Sprite s) && s != null) return s;
            const int size = 48;
            Color face = new Color(Glass.r, Glass.g, Glass.b, 0.62f);
            Color ring = new Color(UITheme.Mint.r, UITheme.Mint.g, UITheme.Mint.b, 0.85f);
            Color faint = new Color(UITheme.Mint.r, UITheme.Mint.g, UITheme.Mint.b, 0.35f);

            s = Draw(size, (x, y, d, ang) =>
            {
                if (d > 23.6f) return Color.clear;
                if (d > 22.6f) return UITheme.Ink;
                if (d > 20.6f)
                {
                    float l = Mathf.Cos(ang - 2.356f);
                    return l > 0.5f ? (Color)new Color32(70, 124, 150, 255) : l < -0.5f ? UITheme.NavyDark : UITheme.NavyLight;
                }
                if (d > 19.8f) return UITheme.Ink;

                // marcações N/L/S/O
                float deg = ang * Mathf.Rad2Deg;
                for (int k = 0; k < 4; k++)
                {
                    float diff = Mathf.Abs(Mathf.DeltaAngle(deg, k * 90f));
                    if (diff < 4f && d > 15.5f) return ring;
                }
                // marcações menores a cada 30°
                for (int k = 0; k < 12; k++)
                {
                    float diff = Mathf.Abs(Mathf.DeltaAngle(deg, k * 30f));
                    if (diff < 2.5f && d > 17.5f) return faint;
                }
                // anel pontilhado do sonar
                if (Mathf.Abs(d - 12f) < 0.55f && ((int)(deg / 9f) & 1) == 0) return faint;
                if (Mathf.Abs(d - 6f) < 0.55f && ((int)(deg / 12f) & 1) == 0) return faint;
                return face;
            });
            _cache["sonar"] = s;
            return s;
        }
    }

    /// <summary>Manopla de válvula (alavanca do joystick) — latão com cruz.</summary>
    public static Sprite ValveKnob
    {
        get
        {
            if (_cache.TryGetValue("knob", out Sprite s) && s != null) return s;
            const int size = 24;
            s = Draw(size, (x, y, d, ang) =>
            {
                if (d > 11.6f) return Color.clear;
                if (d > 10.6f) return UITheme.Ink;

                // cruz da válvula
                float cx = x - 11.5f, cy = y - 11.5f;
                bool cross = (Mathf.Abs(cx) < 1.1f || Mathf.Abs(cy) < 1.1f) && d < 8.6f;
                if (d < 2.1f) return UITheme.Ink;
                if (cross) return BrassDk;

                float l = Mathf.Cos(ang - 2.356f);
                if (l > 0.6f && d > 7.5f) return BrassLt;
                if (l < -0.5f && d > 6.5f) return BrassDk;
                return Brass;
            });
            _cache["knob"] = s;
            return s;
        }
    }

    // ─────────────────────────────────────────────
    // BARRAS (tubo de manômetro)
    // ─────────────────────────────────────────────

    /// <summary>Preenchimento sombreado em faixas (branco → tingido pela cor da barra).</summary>
    public static Sprite TubeFill
    {
        get
        {
            if (_cache.TryGetValue("tube", out Sprite s) && s != null) return s;
            const int w = 4, h = 10;
            float[] shade = { 0.62f, 0.62f, 0.74f, 0.82f, 0.86f, 0.9f, 0.94f, 1f, 1.0f, 0.9f }; // de baixo pra cima
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = shade[y];
                px[y * w + x] = y == h - 2 ? new Color(1f, 1f, 1f, 1f) : new Color(v, v, v, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), UIPPU);
            _cache["tube"] = s;
            return s;
        }
    }

    // ─────────────────────────────────────────────
    // ÍCONES DAS ARMAS (o Arpão usa a arte original do jogo)
    // ─────────────────────────────────────────────

    /// <summary>Laser: feixe diagonal saindo de um emissor de latão.</summary>
    public static Sprite LaserIcon
    {
        get
        {
            if (_cache.TryGetValue("laser", out Sprite s) && s != null) return s;
            s = Draw(20, (x, y, d, a) =>
            {
                // emissor (canto inferior esquerdo)
                if (x >= 1 && x <= 6 && y >= 1 && y <= 6)
                {
                    if (x == 1 || x == 6 || y == 1 || y == 6) return UITheme.Ink;
                    return x + y > 8 ? BrassLt : Brass;
                }
                // feixe na diagonal
                float k = (x - y);
                if (x > 5 && y > 5 && x < 19 && y < 19)
                {
                    if (Mathf.Abs(k) < 0.6f) return UITheme.Cream;
                    if (Mathf.Abs(k) < 1.6f) return UITheme.Mint;
                    if (Mathf.Abs(k) < 2.6f) return UITheme.Ink;
                }
                // brilho na ponta
                if ((x == 18 && y == 15) || (x == 15 && y == 18) || (x == 17 && y == 17)) return UITheme.MintLt;
                return Color.clear;
            });
            _cache["laser"] = s;
            return s;
        }
    }

    /// <summary>Pulso: ondas sonoras concêntricas.</summary>
    public static Sprite PulseIcon
    {
        get
        {
            if (_cache.TryGetValue("pulse", out Sprite s) && s != null) return s;
            Color sky = UITheme.Sky;
            s = Draw(20, (x, y, d, a) =>
            {
                if (d < 2.2f) return UITheme.Cream;
                if (d < 3.1f) return UITheme.Ink;
                if (d > 4.6f && d < 5.8f) return sky;
                if (d > 5.8f && d < 6.6f) return UITheme.Ink;
                if (d > 7.8f && d < 9.0f && ((int)((a + 3.2f) * 4f) & 1) == 0) return sky;
                if (d > 9.0f && d < 9.8f && ((int)((a + 3.2f) * 4f) & 1) == 0) return UITheme.Ink;
                return Color.clear;
            });
            _cache["pulse"] = s;
            return s;
        }
    }

    // ─────────────────────────────────────────────
    // INTERNO
    // ─────────────────────────────────────────────

    private delegate Color Pixel(int x, int y, float dist, float angle);

    private static Sprite Draw(int size, Pixel pixel)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "EcoDeep_Gear"
        };
        var px = new Color[size * size];
        float c = size * 0.5f - 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x - c, dy = y - c;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float ang = Mathf.Atan2(dy, dx);
            // y da textura cresce pra cima — o mesmo sentido do ângulo
            px[y * size + x] = pixel(x, y, d, ang);
        }
        tex.SetPixels(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), UIPPU);
    }
}
