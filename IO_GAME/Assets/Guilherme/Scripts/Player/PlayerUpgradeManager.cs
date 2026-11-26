using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>Qual atributo do jogador um upgrade melhora.</summary>
public enum UpgradeStat { Life, Oxygen, Damage, Bag, Unknown }

/// <summary>
/// Guarda os níveis atuais de cada upgrade e aplica os efeitos nos sistemas do jogador.
///
/// O valor do UpgradeData é um BÔNUS somado ao atributo base do jogador:
///   Vida nível 1 (+20) → vida máx = 100 + 20 = 120
///
/// NÃO conhece a loja. A loja chama ApplyUpgrade(UpgradeData) e para por aí.
/// </summary>
public class PlayerUpgradeManager : MonoBehaviour
{
    public static PlayerUpgradeManager instance;

    [Header("Referências do Jogador")]
    [SerializeField] private PlayerLife playerLife;
    [SerializeField] private PlayerCollect playerCollect;
    [SerializeField] private PlayerCombat playerCombat;

    // Chave: o asset UpgradeData | Valor: nível atual (0 = não comprado)
    private readonly Dictionary<UpgradeData, int> _levels = new Dictionary<UpgradeData, int>();

    // Atributos base (antes de qualquer upgrade)
    private bool _basesCaptured;
    private float _baseLife, _baseOxygen, _baseDamage;
    private int _baseBag;

    void Awake()
    {
        if (instance == null || instance == this) instance = this;

        if (playerLife == null)    playerLife    = FindFirstObjectByType<PlayerLife>();
        if (playerCollect == null) playerCollect = FindFirstObjectByType<PlayerCollect>();
        if (playerCombat == null)  playerCombat  = FindFirstObjectByType<PlayerCombat>();
    }

    void Start()
    {
        CaptureBases();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void CaptureBases()
    {
        if (_basesCaptured) return;
        _basesCaptured = true;

        _baseLife   = playerLife    != null ? playerLife.MaxLife      : 100f;
        _baseOxygen = playerLife    != null ? playerLife.MaxOxygen    : 60f;
        _baseDamage = playerCombat  != null ? playerCombat.GetDamage() : 10f;
        _baseBag    = playerCollect != null ? playerCollect.MaxCapacity : 10;
    }

    // ─────────────────────────────────────────────
    // API PÚBLICA
    // ─────────────────────────────────────────────

    /// <summary>Retorna o nível atual de um upgrade. 0 = não comprado.</summary>
    public int GetLevel(UpgradeData upgrade)
    {
        if (upgrade == null) return 0;
        return _levels.TryGetValue(upgrade, out int level) ? level : 0;
    }

    /// <summary>Sobe um nível no upgrade e aplica o efeito imediatamente.</summary>
    public void ApplyUpgrade(UpgradeData upgrade)
    {
        if (upgrade == null) return;
        CaptureBases();

        int currentLevel = GetLevel(upgrade);
        if (upgrade.IsMaxLevel(currentLevel)) return;

        int newLevel = currentLevel + 1;
        _levels[upgrade] = newLevel;

        float bonus = upgrade.GetValueAtLevel(newLevel);
        ApplyEffect(ResolveStat(upgrade), bonus);
    }

    /// <summary>Valor final do atributo com um bônus aplicado (pra mostrar "100 → 120" na loja).</summary>
    public float GetStatWithBonus(UpgradeStat stat, float bonus)
    {
        CaptureBases();
        return stat switch
        {
            UpgradeStat.Life   => _baseLife + bonus,
            UpgradeStat.Oxygen => _baseOxygen + bonus,
            UpgradeStat.Damage => _baseDamage + bonus,
            UpgradeStat.Bag    => _baseBag + Mathf.RoundToInt(bonus),
            _ => bonus
        };
    }

    // ─────────────────────────────────────────────
    // MAPEAMENTO UPGRADE → ATRIBUTO
    // ─────────────────────────────────────────────

    /// <summary>Descobre qual atributo o upgrade afeta (pelo nome, depois pela categoria).</summary>
    public static UpgradeStat ResolveStat(UpgradeData upgrade)
    {
        if (upgrade == null) return UpgradeStat.Unknown;

        string n = Normalize(upgrade.upgradeName);
        if (n.Contains("vida") || n.Contains("hp") || n.Contains("traje") || n.Contains("life")) return UpgradeStat.Life;
        if (n.Contains("oxig") || n.Contains("o2") || n.Contains("tanque") || n.Contains("oxygen")) return UpgradeStat.Oxygen;
        if (n.Contains("dano") || n.Contains("ataque") || n.Contains("damage")) return UpgradeStat.Damage;
        if (n.Contains("mochila") || n.Contains("bolsa") || n.Contains("bag") || n.Contains("capacidade")) return UpgradeStat.Bag;

        return upgrade.category switch
        {
            UpgradeCategory.Combat   => UpgradeStat.Damage,
            UpgradeCategory.Survival => UpgradeStat.Life,
            UpgradeCategory.Utility  => UpgradeStat.Bag,
            UpgradeCategory.Resource => UpgradeStat.Oxygen,
            _ => UpgradeStat.Unknown
        };
    }

    private static string Normalize(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        string d = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (char c in d)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString();
    }

    // ─────────────────────────────────────────────
    // APLICAÇÃO DOS EFEITOS
    // ─────────────────────────────────────────────

    private void ApplyEffect(UpgradeStat stat, float bonus)
    {
        switch (stat)
        {
            case UpgradeStat.Life:
                if (playerLife != null) playerLife.SetMaxLife(_baseLife + bonus);
                break;
            case UpgradeStat.Oxygen:
                if (playerLife != null) playerLife.SetMaxOxygen(_baseOxygen + bonus);
                break;
            case UpgradeStat.Damage:
                if (playerCombat != null) playerCombat.SetDamage(_baseDamage + bonus);
                break;
            case UpgradeStat.Bag:
                if (playerCollect != null) playerCollect.SetMaxCapacity(_baseBag + Mathf.RoundToInt(bonus));
                break;
            default:
                Debug.LogWarning("[Upgrades] Upgrade sem efeito mapeado.");
                break;
        }
    }
}
