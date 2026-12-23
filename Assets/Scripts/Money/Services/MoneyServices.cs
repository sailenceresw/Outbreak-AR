using System;

// What the game needs from an ad network and from the phone's shop, and nothing about which ones they are.
// The adapters beside this folder sign themselves in here when their packages are installed; without them both
// stay null, the game hides everything that would need them, and it still compiles.
public interface IAds
{
    void Begin();
    bool RewardedReady { get; }
    // true when the player watched to the end
    void ShowRewarded(Action<bool> closed);
    bool FullScreenReady { get; }
    void ShowFullScreen(Action closed);
    // some countries let players change their mind about ad consent; the settings screen then shows a way to
    bool HasPrivacyChoices { get; }
    void ShowPrivacyChoices();
}

public interface IPurchases
{
    // the products with their kind: true for bought once and kept, false for used up
    void Begin((string id, bool kept)[] products);
    // the price in the player's own money, or null when the shop hasn't answered
    string Price(string id);
    void Buy(string id, Action<bool> finished);
    void Restore(Action<bool> finished);
    // a product now belongs to the player: true when just paid for, false when found again on a new phone
    event Action<string, bool> Granted;
}

public static class MoneyServices
{
    public static IAds Ads;
    public static IPurchases Purchases;
}
