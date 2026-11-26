using UnityEngine;
using TMPro;
using DG.Tweening;

/// <summary>
/// Texto que surge no mundo, sobe e some. Ex.: "+1", "Mochila cheia!".
///   FloatingText.Spawn(pos, "+1", UITheme.Plastic);
/// </summary>
public static class FloatingText
{
    public static void Spawn(Vector3 position, string text, Color color, float fontSize = 4f,
                             float rise = 0.9f, float duration = 0.9f)
    {
        var go = new GameObject("FloatingText");
        go.transform.position = new Vector3(position.x, position.y, 0f);

        var tmp = go.AddComponent<TextMeshPro>();
        if (UITheme.Font != null) tmp.font = UITheme.Font;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.sortingLayerID = FXSorting.TopLayerId;
        tmp.sortingOrder = 2100;
        tmp.outlineWidth = 0.22f;
        tmp.outlineColor = new Color32(10, 20, 35, 255);

        Transform t = go.transform;
        t.localScale = Vector3.zero;

        Sequence seq = DOTween.Sequence().SetLink(go);
        seq.Append(t.DOScale(1f, 0.18f).SetEase(Ease.OutBack));
        seq.Join(t.DOMoveY(position.y + rise, duration).SetEase(Ease.OutCubic));
        seq.Insert(duration * 0.55f, tmp.DOFade(0f, duration * 0.45f));
        seq.OnComplete(() => Object.Destroy(go));
    }
}
