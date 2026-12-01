using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Enquadramento para qualquer celular (16:9, 18:9, 19.5:9, 20:9, 21:9, tablets 4:3...).
///
/// A arte da UI foi desenhada em 1920×1080. Com a escala "Expand", essa área de
/// referência SEMPRE cabe inteira na tela; o espaço que sobra (telas mais largas
/// ou mais altas) aparece nas bordas. Os grupos do HUD são presos ao canto mais
/// próximo, mantendo a mesma distância da borda que tinham no design 16:9.
/// </summary>
public static class ScreenFit
{
    public static readonly Vector2 Reference = new Vector2(1920f, 1080f);

    /// <summary>Configura o CanvasScaler para "Expand" com referência 1920×1080.</summary>
    public static void UseExpand(Canvas canvas)
    {
        if (canvas == null) return;
        canvas = canvas.rootCanvas;
        if (canvas.renderMode == RenderMode.WorldSpace) return;

        var scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
    }

    /// <summary>
    /// Prende um elemento ao canto mais próximo do container, mantendo a distância
    /// da borda que ele tinha no layout de referência. Só funciona para elementos
    /// cuja posição era relativa ao centro (âncoras no meio) — o caso do HUD.
    /// </summary>
    public static void PinToNearestCorner(RectTransform rt, RectTransform container)
    {
        if (rt == null || container == null) return;

        // posição do pivô em relação ao centro do container (unidades de referência)
        if (rt.parent != container) rt.SetParent(container, true);
        Vector3 local = container.InverseTransformPoint(rt.position);
        Vector2 rc = container.rect.center;
        Vector2 p = new Vector2(local.x - rc.x, local.y - rc.y);

        // centro visual do elemento decide o canto
        Vector3 cLocal = container.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
        Vector2 c = new Vector2(cLocal.x - rc.x, cLocal.y - rc.y);

        float ax = Mathf.Abs(c.x) < Reference.x * 0.12f ? 0.5f : (c.x > 0 ? 1f : 0f);
        float ay = Mathf.Abs(c.y) < Reference.y * 0.12f ? 0.5f : (c.y > 0 ? 1f : 0f);

        rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
        rt.anchoredPosition = p - new Vector2((ax - 0.5f) * Reference.x, (ay - 0.5f) * Reference.y);
    }

    /// <summary>True se o elemento está ancorado num ponto só, no meio do pai.</summary>
    public static bool IsCenterAnchored(RectTransform rt)
    {
        return rt.anchorMin == rt.anchorMax &&
               Mathf.Abs(rt.anchorMin.x - 0.5f) < 0.01f && Mathf.Abs(rt.anchorMin.y - 0.5f) < 0.01f;
    }

    /// <summary>True se o elemento tem o tamanho da tela inteira de referência (painel de fundo).</summary>
    public static bool IsFullScreenSized(RectTransform rt)
    {
        Vector2 s = rt.rect.size;
        return s.x >= Reference.x * 0.95f && s.y >= Reference.y * 0.95f && rt.anchorMin == rt.anchorMax;
    }
}

/// <summary>
/// Encolhe o elemento (escala uniforme) se ele não couber no pai — janelas e cartões
/// nunca ficam cortados em telas pequenas, com notch ou em tablets.
/// </summary>
public class FitInParent : MonoBehaviour
{
    public float margin = 24f;
    private RectTransform _rt;
    private Vector2 _lastParent, _lastSize;

    public static FitInParent Add(RectTransform rt, float margin = 24f)
    {
        var f = rt.GetComponent<FitInParent>();
        if (f == null) f = rt.gameObject.AddComponent<FitInParent>();
        f.margin = margin;
        f.Apply();
        return f;
    }

    void LateUpdate() => Apply();

    private void Apply()
    {
        if (_rt == null) _rt = (RectTransform)transform;
        var parent = _rt.parent as RectTransform;
        if (parent == null) return;

        Vector2 ps = parent.rect.size;
        Vector2 s = _rt.rect.size;
        if (ps == _lastParent && s == _lastSize) return;
        _lastParent = ps;
        _lastSize = s;
        if (s.x <= 0f || s.y <= 0f) return;

        float k = Mathf.Min(1f, (ps.x - margin * 2f) / s.x, (ps.y - margin * 2f) / s.y);
        k = Mathf.Max(0.3f, k);
        // escala do próprio elemento é animada por tweens às vezes — guardamos no pai lógico
        _rt.localScale = new Vector3(k, k, 1f);
    }
}

/// <summary>Faz um painel de fundo cobrir a tela toda (o canvas raiz), qualquer que seja a proporção.</summary>
public class FillRootCanvas : MonoBehaviour
{
    private RectTransform _rt, _root;

    void Start()
    {
        _rt = (RectTransform)transform;
        var c = GetComponentInParent<Canvas>();
        if (c != null) _root = (RectTransform)c.rootCanvas.transform;
    }

    void LateUpdate()
    {
        if (_rt == null || _root == null) return;

        // tamanho da tela em unidades do pai deste painel
        var parent = _rt.parent as RectTransform;
        if (parent == null) return;
        float rel = Mathf.Abs(parent.lossyScale.x) > 1e-5f ? _root.lossyScale.x / parent.lossyScale.x : 1f;
        Vector2 want = _root.rect.size * rel;

        Vector3 rootCenterInParent = parent.InverseTransformPoint(_root.TransformPoint(_root.rect.center));

        _rt.anchorMin = _rt.anchorMax = new Vector2(0.5f, 0.5f);
        _rt.pivot = new Vector2(0.5f, 0.5f);
        Vector2 parentCenter = parent.rect.center;
        Vector2 pos = new Vector2(rootCenterInParent.x - parentCenter.x, rootCenterInParent.y - parentCenter.y);
        if ((_rt.sizeDelta - want).sqrMagnitude > 0.5f) _rt.sizeDelta = want;
        if ((_rt.anchoredPosition - pos).sqrMagnitude > 0.5f) _rt.anchoredPosition = pos;
    }
}
