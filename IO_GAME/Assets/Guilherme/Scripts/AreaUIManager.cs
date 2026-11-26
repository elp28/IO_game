using UnityEngine;
using TMPro;
using DG.Tweening;

public class AreaUIManager : MonoBehaviour
{
    public static AreaUIManager instance;

    [Header("Referências")]
    [SerializeField] private GameObject areaPanel;
    [SerializeField] private GameObject enemyCount;      // pai com icon + text
    [SerializeField] private TextMeshProUGUI enemyCountText;
    [SerializeField] private TextMeshProUGUI clearedText;

    private Vector3 _panelBaseScale = Vector3.one;
    private int _lastCount = -1;

    void Awake()
    {
        instance = this;
        if (areaPanel != null)
        {
            _panelBaseScale = areaPanel.transform.localScale;
            areaPanel.SetActive(false);
        }
        if (enemyCount  != null) enemyCount.SetActive(false);
        if (clearedText != null) clearedText.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public void ShowArea(PollutedArea area)
    {
        if (areaPanel == null) return;
        PopIn();

        if (area.IsCleared)
        {
            ShowCleared();
        }
        else
        {
            if (clearedText != null) clearedText.gameObject.SetActive(false);
            if (enemyCount  != null) enemyCount.SetActive(true);
            _lastCount = -1;
            UpdateEnemyCount(area);
        }
    }

    public void HideArea()
    {
        if (areaPanel == null || !areaPanel.activeSelf) return;

        Transform t = areaPanel.transform;
        t.DOKill();
        t.DOScale(_panelBaseScale * 0.8f, 0.15f).SetEase(Ease.InBack).SetLink(areaPanel)
         .OnComplete(() =>
         {
             areaPanel.SetActive(false);
             t.localScale = _panelBaseScale;
         });
    }

    public void UpdateEnemyCount(PollutedArea area)
    {
        if (enemyCountText == null) return;

        int count = area.EnemyCount;
        enemyCountText.text = count.ToString();

        if (_lastCount >= 0 && count != _lastCount)
        {
            RectTransform rt = enemyCountText.rectTransform;
            rt.DOKill(true);
            rt.DOPunchScale(Vector3.one * 0.4f, 0.3f, 8).SetLink(enemyCountText.gameObject);
        }
        _lastCount = count;
    }

    public void OnAreaCleared(PollutedArea area)
    {
        if (areaPanel == null) return;
        PopIn();
        ShowCleared();
    }

    private void ShowCleared()
    {
        if (enemyCount != null) enemyCount.SetActive(false);
        if (clearedText == null) return;

        clearedText.text = "Área Limpa!";
        clearedText.gameObject.SetActive(true);
        RectTransform rt = clearedText.rectTransform;
        rt.DOKill(true);
        rt.DOPunchScale(Vector3.one * 0.25f, 0.35f, 8).SetLink(clearedText.gameObject);
    }

    private void PopIn()
    {
        bool wasActive = areaPanel.activeSelf;
        areaPanel.SetActive(true);

        Transform t = areaPanel.transform;
        t.DOKill();
        if (!wasActive) t.localScale = _panelBaseScale * 0.8f;
        t.DOScale(_panelBaseScale, 0.25f).SetEase(Ease.OutBack).SetLink(areaPanel);
    }
}
