#if UNITY_EDITOR || OUTBREAK_TEST_MONEY
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Pretend ads and a pretend shop, for trying every offer before any account exists. In the editor, and in builds
// made with Build > Android APK, test ads and shop. Never in a normal or Play Store build. No money moves.
public class TestMoney : MonoBehaviour, IAds, IPurchases
{
    const float AdSeconds = 3f;

    public event Action<string, bool> Granted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void SignIn()
    {
        if (MoneyServices.Ads != null && MoneyServices.Purchases != null) return;
        GameObject holder = new GameObject("TestMoney");
        DontDestroyOnLoad(holder);
        TestMoney test = holder.AddComponent<TestMoney>();
        // whichever real one is missing
        if (MoneyServices.Ads == null) MoneyServices.Ads = test;
        if (MoneyServices.Purchases == null) MoneyServices.Purchases = test;
    }

    public void Begin() { }
    public bool RewardedReady => true;
    public bool FullScreenReady => true;
    public bool HasPrivacyChoices => true;
    public void ShowPrivacyChoices() => Debug.Log("TestMoney: the consent form would open here");
    public void ShowRewarded(Action<bool> closed) => StartCoroutine(Ad("TEST REWARD AD", () => closed(true)));
    public void ShowFullScreen(Action closed) => StartCoroutine(Ad("TEST FULL-SCREEN AD", closed));

    IEnumerator Ad(string title, Action closed)
    {
        GameObject root = new GameObject("TestAd", typeof(RectTransform));
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        root.AddComponent<GraphicRaycaster>();
        root.AddComponent<Image>().color = new Color(0.1f, 0.2f, 0.35f, 1f);
        Text text = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
        text.rectTransform.SetParent(root.transform, false);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 60;
        text.alignment = TextAnchor.MiddleCenter;
        for (float left = AdSeconds; left > 0f; left -= Time.unscaledDeltaTime)
        {
            text.text = title + "\n" + Mathf.CeilToInt(left);
            yield return null;
        }
        Destroy(root);
        closed();
    }

    static readonly Dictionary<string, string> prices = new Dictionary<string, string>
    {
        { Products.Pro, "£4.99" }, { Products.NoAds, "£1.99" }, { Products.Starter, "£1.99" },
        { "supply_small", "£0.99" }, { "supply_large", "£3.99" }, { Products.Pass, "£3.99" }, { Products.Finishes, "£1.99" },
    };

    public void Begin((string id, bool kept)[] products) { }
    public string Price(string id) => prices.TryGetValue(id, out string price) ? price : null;

    public void Buy(string id, Action<bool> finished)
    {
        Granted?.Invoke(id, true);
        finished(true);
    }

    public void Restore(Action<bool> finished) => finished(true);
}
#endif
