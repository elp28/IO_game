using UnityEngine;
using TMPro;

/// <summary>
/// Referências visuais da UI gerada por código (carregado de Resources/EcoDeepUISkin).
/// Troque a fonte aqui pra mudar a cara de toda a UI extra do jogo e do menu.
/// </summary>
[CreateAssetMenu(fileName = "EcoDeepUISkin", menuName = "EcoDeep/UI Skin")]
public class UISkinAsset : ScriptableObject
{
    [Tooltip("Fonte pixelada com acentos (use uma fonte DINÂMICA para ter Ç, Ã, É...).")]
    public TMP_FontAsset font;

    private static UISkinAsset _loaded;
    private static bool _tried;

    public static UISkinAsset Load()
    {
        if (!_tried)
        {
            _tried = true;
            _loaded = Resources.Load<UISkinAsset>("EcoDeepUISkin");
        }
        return _loaded;
    }
}
