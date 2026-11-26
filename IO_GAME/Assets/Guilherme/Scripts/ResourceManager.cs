using System;
using System.Collections.Generic;
using UnityEngine;

public class ResourceManager : MonoBehaviour
{
    public static ResourceManager instance;

    [Header("Banco de Materiais (Pós-Processamento)")]
    public int totalGlass;
    public int totalPlastic;
    public int totalMetal;

    [Header("HudManager")]
    [SerializeField] HUDManager hudManager;

    /// <summary>Disparado sempre que algum recurso muda (entrega ou compra).</summary>
    public event Action ResourcesChanged;

    void Awake()
    {
        if (instance == null || instance == this) instance = this;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Start()
    {
        Notify();
    }

    public void ConvertTrashToResource(int glass, int plastic, int metal)
    {
        totalGlass   += glass;
        totalPlastic += plastic;
        totalMetal   += metal;
        Notify();
    }

    public void Add(ResourceType type, int amount)
    {
        switch (type)
        {
            case ResourceType.Glass:   totalGlass   += amount; break;
            case ResourceType.Plastic: totalPlastic += amount; break;
            case ResourceType.Metal:   totalMetal   += amount; break;
        }
        Notify();
    }

    public int GetAmount(ResourceType type)
    {
        return type switch
        {
            ResourceType.Glass   => totalGlass,
            ResourceType.Plastic => totalPlastic,
            ResourceType.Metal   => totalMetal,
            _                    => 0
        };
    }

    public bool CanAfford(List<ResourceCost> costs)
    {
        if (costs == null) return true;
        foreach (var cost in costs)
        {
            if (GetAmount(cost.resourceType) < cost.amount)
                return false;
        }
        return true;
    }

    public void Spend(List<ResourceCost> costs)
    {
        if (costs == null) return;
        foreach (var cost in costs)
        {
            switch (cost.resourceType)
            {
                case ResourceType.Glass:   totalGlass   = Mathf.Max(0, totalGlass   - cost.amount); break;
                case ResourceType.Plastic: totalPlastic = Mathf.Max(0, totalPlastic - cost.amount); break;
                case ResourceType.Metal:   totalMetal   = Mathf.Max(0, totalMetal   - cost.amount); break;
            }
        }
        Notify();
    }

    private void Notify()
    {
        if (hudManager != null) hudManager.UpdateResources(totalGlass, totalPlastic, totalMetal);
        ResourcesChanged?.Invoke();
    }
}
