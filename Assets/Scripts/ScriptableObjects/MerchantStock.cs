using System;
using System.Collections.Generic;

using UnityEngine;

/// <summary>
/// What a merchant offers at the start of a run. Sold amounts live in RunState.stock,
/// the price of an item is its <see cref="ItemObject.value"/>.
/// Owned by story step 7 (track T).
/// </summary>
[CreateAssetMenu(fileName = "MerchantStock", menuName = "TombTrail/Merchant Stock")]
public class MerchantStock : ScriptableObject {
    [Tooltip("Everything on offer, in the order of the list in the trade window.")]
    public List<MerchantOffer> offers = new List<MerchantOffer>();

    /// <summary>
    /// Pieces of the offer that are still left in this run: start stock minus what this merchant sold.
    /// </summary>
    public int GetRemaining(string merchantId, MerchantOffer offer) {
        if (offer == null || offer.item == null) {
            return 0;
        }
        return Mathf.Max(0, offer.startStock - GameSession.Run.GetSold(merchantId, offer.item));
    }
}

/// <summary>
/// One line of a merchant's stock: the item and how many pieces the merchant has at the start of a run.
/// </summary>
[Serializable]
public class MerchantOffer {
    public ItemObject item;
    [Min(0)] public int startStock = 1;
}
