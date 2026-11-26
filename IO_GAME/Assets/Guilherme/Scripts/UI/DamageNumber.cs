using UnityEngine;
using TMPro;
using DG.Tweening;

public class DamageNumber : MonoBehaviour
{
    [SerializeField] private TextMeshPro tmp;
    [SerializeField] private float height = 0.8f;
    [SerializeField] private float speed = 0.6f;

    public void Init(float damage) => Init(damage, tmp != null ? tmp.color : Color.white);

    public void Init(float damage, Color color)
    {
        if (tmp == null) tmp = GetComponentInChildren<TextMeshPro>();
        if (tmp == null) { Destroy(gameObject); return; }

        tmp.text = Mathf.RoundToInt(damage).ToString();
        tmp.color = color;
        tmp.sortingLayerID = FXSorting.TopLayerId;
        tmp.sortingOrder = Mathf.Max(tmp.sortingOrder, 2050);

        // "Pop" na entrada + sobe com leve deriva lateral
        Vector3 baseScale = transform.localScale;
        transform.localScale = baseScale * 0.4f;
        float drift = Random.Range(-0.25f, 0.25f);

        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        seq.Append(transform.DOScale(baseScale * 1.25f, 0.1f).SetEase(Ease.OutQuad));
        seq.Append(transform.DOScale(baseScale, 0.12f).SetEase(Ease.InQuad));
        seq.Insert(0f, transform.DOMove(transform.position + new Vector3(drift, height, 0f), Mathf.Max(0.1f, speed))
                                .SetEase(Ease.OutCubic));
        seq.Insert(0.35f, tmp.DOFade(0f, 0.45f).SetEase(Ease.InQuad));
        seq.OnComplete(() => Destroy(gameObject));
    }
}
