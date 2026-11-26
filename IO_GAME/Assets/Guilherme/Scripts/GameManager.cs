using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using EasyTransition;
using DG.Tweening;

public class GameManager : MonoBehaviour
{
    public static GameManager instance;

    [Header("Painéis")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject gameWinPanel;

    [Header("Transição — Abrir Painel")]
    [SerializeField] private TransitionSettings openPanelTransition;

    [Header("Transição — Botões")]
    [SerializeField] private TransitionSettings restartTransition;
    [SerializeField] private TransitionSettings menuTransition;
    [SerializeField] private float transitionDelay = 0f;

    [Header("Fim de jogo")]
    [Tooltip("Tempo entre a vitória/derrota e o painel aparecer (deixa a animação respirar).")]
    [SerializeField] private float endPanelDelay = 1.1f;

    private int _totalAreas = 0;
    private int _clearedAreas = 0;
    private bool _gameEnded = false;
    private bool _isLoadingScene = false;

    // ─────────────────────────────────────────────
    // EVENTOS / ESTADO PÚBLICO
    // ─────────────────────────────────────────────

    /// <summary>(áreas limpas, total de áreas)</summary>
    public event Action<int, int> AreasChanged;

    /// <summary>true = vitória, false = derrota</summary>
    public event Action<bool> GameEnded;

    public int TotalAreas => _totalAreas;
    public int ClearedAreas => _clearedAreas;
    public bool IsGameEnded => _gameEnded;

    void Awake()
    {
        if (instance == null || instance == this) instance = this;

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (gameWinPanel != null) gameWinPanel.SetActive(false);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ─────────────────────────────────────────────
    // ÁREAS
    // ─────────────────────────────────────────────

    public void RegisterArea()
    {
        _totalAreas++;
        AreasChanged?.Invoke(_clearedAreas, _totalAreas);
    }

    public void OnAreaCleared()
    {
        _clearedAreas = Mathf.Min(_clearedAreas + 1, _totalAreas);
        AreasChanged?.Invoke(_clearedAreas, _totalAreas);

        if (_clearedAreas >= _totalAreas)
        {
            GameplayUI.Instance?.ShowBanner("OCEANO LIMPO!", "Você salvou o fundo do mar", UITheme.Accent, 0.9f);
            TriggerGameWin();
        }
        else
        {
            GameplayUI.Instance?.OnAreaCleared(_clearedAreas, _totalAreas);
        }
    }

    // ─────────────────────────────────────────────
    // GAME OVER
    // ─────────────────────────────────────────────

    public void TriggerGameOver()
    {
        if (_gameEnded) return;
        _gameEnded = true;

        FreezePlayer();
        Sfx.Play(SfxType.Lose);
        GameEnded?.Invoke(false);

        StartCoroutine(ShowPanelAfterDelay(gameOverPanel, endPanelDelay * 0.6f));
    }

    public void OnRestartClicked()
    {
        if (_isLoadingScene) return;
        _isLoadingScene = true;

        Time.timeScale = 1f;
        AudioListener.pause = false;

        if (restartTransition != null && FindFirstObjectByType<TransitionManager>() != null)
            TransitionManager.Instance().Transition(
                SceneManager.GetActiveScene().buildIndex,
                restartTransition,
                transitionDelay);
        else
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ─────────────────────────────────────────────
    // GAME WIN
    // ─────────────────────────────────────────────

    private void TriggerGameWin()
    {
        if (_gameEnded) return;
        _gameEnded = true;

        FreezePlayer();
        Sfx.Play(SfxType.Win);
        GameEnded?.Invoke(true);

        // Comemoração: chuva de bolhas em volta do jogador
        var player = FindFirstObjectByType<PlayerMove>();
        if (player != null) StartCoroutine(Celebrate(player.transform));

        StartCoroutine(ShowPanelAfterDelay(gameWinPanel, endPanelDelay));
    }

    public void OnMenuClicked()
    {
        if (_isLoadingScene) return;
        _isLoadingScene = true;

        Time.timeScale = 1f;
        AudioListener.pause = false;

        if (menuTransition != null && FindFirstObjectByType<TransitionManager>() != null)
            TransitionManager.Instance().Transition(
                0,
                menuTransition,
                transitionDelay);
        else
            SceneManager.LoadScene(0);
    }

    // ─────────────────────────────────────────────
    // HELPERS
    // ─────────────────────────────────────────────

    /// <summary>Trava controles do jogador para nada acontecer atrás do painel.</summary>
    private void FreezePlayer()
    {
        var move = FindFirstObjectByType<PlayerMove>();
        if (move != null) move.enabled = false;

        var combat = FindFirstObjectByType<PlayerCombat>();
        if (combat != null) combat.enabled = false;

        var life = FindFirstObjectByType<PlayerLife>();
        if (life != null) life.SetInvulnerable(true);
    }

    private IEnumerator Celebrate(Transform target)
    {
        for (int i = 0; i < 6 && target != null; i++)
        {
            FX.Bubbles(target.position + (Vector3)UnityEngine.Random.insideUnitCircle * 1.5f, 8, 0.8f);
            FX.Sparkle(target.position, UITheme.Accent, 8, 1.2f);
            yield return new WaitForSeconds(0.18f);
        }
    }

    private IEnumerator ShowPanelAfterDelay(GameObject panel, float delay)
    {
        yield return new WaitForSeconds(delay);
        ShowPanelWithTransition(panel);
    }

    private void ShowPanelWithTransition(GameObject panel)
    {
        if (panel == null) return;

        if (openPanelTransition == null || TransitionManagerExtension.instance == null)
        {
            OpenPanel(panel);
            return;
        }

        TransitionManagerExtension.instance.TransitionWithCallback(
            openPanelTransition,
            transitionDelay,
            () => OpenPanel(panel)
        );
    }

    private static void OpenPanel(GameObject panel)
    {
        panel.SetActive(true);

        // Entrada com "pop" (se o painel já tiver AppearAnimation, ela cuida disso)
        if (panel.GetComponent<AppearAnimation>() == null)
        {
            Transform t = panel.transform;
            Vector3 baseScale = t.localScale;
            t.localScale = baseScale * 0.85f;
            t.DOScale(baseScale, 0.35f).SetEase(Ease.OutBack).SetLink(panel);
        }
    }
}
