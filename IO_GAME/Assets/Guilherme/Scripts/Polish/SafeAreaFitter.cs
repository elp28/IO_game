using UnityEngine;

/// <summary>
/// Ajusta um RectTransform à área segura da tela (notch, câmera furada, barra de gestos).
/// Coloque como filho direto de um Canvas e ponha a UI dentro dele.
/// </summary>
public class SafeAreaFitter : MonoBehaviour
{
    private RectTransform _rt;
    private Rect _lastSafe;
    private Vector2Int _lastScreen;

    /// <summary>Cria um container de área segura dentro do canvas.</summary>
    public static RectTransform Create(Transform canvas)
    {
        RectTransform rt = UITheme.Rect("SafeArea", canvas);
        UITheme.Stretch(rt);
        rt.gameObject.AddComponent<SafeAreaFitter>();
        return rt;
    }

    void Awake()
    {
        _rt = (RectTransform)transform;
        Apply();
    }

    void Update()
    {
        if (Screen.safeArea != _lastSafe || Screen.width != _lastScreen.x || Screen.height != _lastScreen.y)
            Apply();
    }

    private void Apply()
    {
        if (_rt == null) _rt = (RectTransform)transform;
        _lastSafe = Screen.safeArea;
        _lastScreen = new Vector2Int(Screen.width, Screen.height);
        if (Screen.width <= 0 || Screen.height <= 0) return;

        Rect s = Screen.safeArea;
        Vector2 min = new Vector2(s.xMin / Screen.width, s.yMin / Screen.height);
        Vector2 max = new Vector2(s.xMax / Screen.width, s.yMax / Screen.height);

        _rt.anchorMin = min;
        _rt.anchorMax = max;
        _rt.offsetMin = Vector2.zero;
        _rt.offsetMax = Vector2.zero;
    }
}
