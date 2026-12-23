using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.Scripting;

// the game never names this assembly, so the build has to be told to keep it
[assembly: AlwaysLinkAssembly]

// Google Play and the App Store through Unity's purchasing package, version 5. Compiled only when that package
// is installed.
[Preserve]
public class UnityPurchases : IPurchases
{
    public event Action<string, bool> Granted;

    StoreController store;
    readonly List<ProductDefinition> definitions = new List<ProductDefinition>();
    // the one purchase the player is waiting for
    string buying;
    Action<bool> finished;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SignIn()
    {
        MoneyServices.Purchases = new UnityPurchases();
    }

    public async void Begin((string id, bool kept)[] products)
    {
        if (store != null) return;
        foreach ((string id, bool kept) in products)
            definitions.Add(new ProductDefinition(id, kept ? ProductType.NonConsumable : ProductType.Consumable));

        store = UnityIAPServices.StoreController();
        store.OnPurchasePending += OnPending;
        store.OnPurchaseFailed += order => Finish(IdOf(order), false);
        // paying in cash at a shop, or a parent's approval: it arrives later through OnPurchasePending
        store.OnPurchaseDeferred += order => Finish(IdOf(order), false);
        store.OnProductsFetched += _ => store.FetchPurchases();
        store.OnPurchasesFetched += OnFetched;
        store.OnProductsFetchFailed += problem => Debug.LogWarning("UnityPurchases: no products: " + problem.FailureReason);
        store.OnPurchasesFetchFailed += problem => Debug.LogWarning("UnityPurchases: earlier purchases not read: " + problem.Message);
        store.OnStoreDisconnected += problem => Debug.LogWarning("UnityPurchases: shop disconnected: " + problem.Message);
        try
        {
            await store.Connect();
            store.FetchProducts(definitions);
        }
        catch (Exception problem)
        {
            Debug.LogWarning("UnityPurchases: shop not reached: " + problem.Message);
        }
    }

    public string Price(string id)
    {
        Product product = store?.GetProductById(id);
        return product != null && product.availableToPurchase ? product.metadata.localizedPriceString : null;
    }

    public void Buy(string id, Action<bool> whenFinished)
    {
        if (buying != null || Price(id) == null)
        {
            whenFinished(false);
            return;
        }
        buying = id;
        finished = whenFinished;
        store.PurchaseProduct(id);
    }

    // paid for: hand it over first, then tell the shop. A crash in between hands it over again instead of losing it
    void OnPending(PendingOrder order)
    {
        foreach (CartItem item in order.CartOrdered.Items()) Granted?.Invoke(item.Product.definition.id, true);
        store.ConfirmPurchase(order);
        Finish(IdOf(order), true);
    }

    // everything kept that this account already owns, on every start
    void OnFetched(Orders orders)
    {
        foreach (ConfirmedOrder order in orders.ConfirmedOrders)
        {
            foreach (CartItem item in order.CartOrdered.Items())
                if (item.Product.definition.type == ProductType.NonConsumable) Granted?.Invoke(item.Product.definition.id, false);
        }
    }

    public void Restore(Action<bool> whenFinished)
    {
        if (store == null)
        {
            whenFinished(false);
            return;
        }
        store.RestoreTransactions((worked, _) =>
        {
            if (worked) store.FetchPurchases();
            whenFinished(worked);
        });
    }

    static string IdOf(Order order)
    {
        foreach (CartItem item in order.CartOrdered.Items()) return item.Product.definition.id;
        return null;
    }

    void Finish(string id, bool worked)
    {
        if (buying == null || id != null && id != buying) return;
        buying = null;
        Action<bool> tell = finished;
        finished = null;
        tell?.Invoke(worked);
    }
}
