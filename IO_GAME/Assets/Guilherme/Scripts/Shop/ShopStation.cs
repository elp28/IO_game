using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Coloque este componente em cada estação da cena.
/// Cada estação guarda suas próprias ofertas independentemente.
/// Ofertas são regeneradas após uma compra (ou se ficaram desatualizadas
/// por uma compra feita em outra estação).
/// </summary>
public class ShopStation : MonoBehaviour
{
    // Ofertas desta estação — persistem até uma compra ser feita
    private List<ShopOffer> _offers = null;

    // Flag: indica que uma compra foi feita e as ofertas devem ser regeneradas
    private bool _needsRegeneration = true;

    /// <summary>
    /// Retorna as ofertas desta estação. Gera novas apenas se necessário.
    /// </summary>
    public List<ShopOffer> GetOffers()
    {
        if (ShopManager.instance == null) return new List<ShopOffer>();

        if (_needsRegeneration || _offers == null || IsStale())
        {
            _offers = ShopManager.instance.GenerateOffers();
            _needsRegeneration = false;
        }

        return _offers;
    }

    /// <summary>
    /// Chamado pelo ShopCanvasController após uma compra bem-sucedida.
    /// </summary>
    public void OnPurchaseCompleted()
    {
        _needsRegeneration = true;
    }

    private bool IsStale()
    {
        if (PlayerUpgradeManager.instance == null) return false;
        foreach (var offer in _offers)
            if (offer == null || PlayerUpgradeManager.instance.GetLevel(offer.Upgrade) != offer.CurrentLevel)
                return true;
        return false;
    }
}
