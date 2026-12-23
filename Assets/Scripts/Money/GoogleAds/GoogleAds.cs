using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;
using UnityEngine.Scripting;

// the game never names this assembly, so the build has to be told to keep it
[assembly: AlwaysLinkAssembly]

// Google's ads (AdMob). Compiled only when the com.google.ads.mobile package is installed.
// Consent comes first: no ad is even asked for until the player's country allows it or they have answered.
[Preserve]
public class GoogleAds : IAds
{
    // Google's own test units, which are safe to tap. Put yours in AdUnits before publishing.
    const string TestRewardedAndroid = "ca-app-pub-3940256099942544/5224354917";
    const string TestRewardedIos = "ca-app-pub-3940256099942544/1712485313";
    const string TestFullScreenAndroid = "ca-app-pub-3940256099942544/1033173712";
    const string TestFullScreenIos = "ca-app-pub-3940256099942544/4411468910";

    // an ad kept longer than an hour no longer pays
    const float FreshSeconds = 3300f;
    const float FirstRetry = 15f, LongestRetry = 300f;

    RewardedAd rewarded;
    InterstitialAd fullScreen;
    float rewardedAt, fullScreenAt;
    float rewardedRetry = FirstRetry, fullScreenRetry = FirstRetry;
    bool began;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SignIn()
    {
        MoneyServices.Ads = new GoogleAds();
    }

    static string Unit(string own, string testAndroid, string testIos)
    {
        // a developer tapping a real ad can lose the account, so test builds never load one
        if (!string.IsNullOrEmpty(own) && !AdUnits.TestBuild) return own;
        return Application.platform == RuntimePlatform.IPhonePlayer ? testIos : testAndroid;
    }

    public void Begin()
    {
        if (began) return;
        began = true;
        ConsentInformation.Update(new ConsentRequestParameters(), problem =>
        {
            if (problem != null)
            {
                Debug.LogWarning("GoogleAds: consent could not be checked: " + problem.Message);
                StartIfAllowed();
                return;
            }
            ConsentForm.LoadAndShowConsentFormIfRequired(_ => StartIfAllowed());
        });
        // whoever answered on an earlier day doesn't have to wait
        StartIfAllowed();
    }

    bool started;

    void StartIfAllowed()
    {
        if (started || !ConsentInformation.CanRequestAds()) return;
        started = true;
        MobileAds.RaiseAdEventsOnUnityMainThread = true;
        // a horror game for teenagers and up
        MobileAds.SetRequestConfiguration(new RequestConfiguration { MaxAdContentRating = MaxAdContentRating.T });
        MobileAds.Initialize(_ =>
        {
            LoadRewarded();
            LoadFullScreen();
        });
    }

    // ---------- Rewarded ----------

    public bool RewardedReady
    {
        get
        {
            if (rewarded != null && Time.realtimeSinceStartup - rewardedAt > FreshSeconds) LoadRewarded();
            return rewarded != null && rewarded.CanShowAd();
        }
    }

    void LoadRewarded()
    {
        rewarded?.Destroy();
        rewarded = null;
        RewardedAd.Load(Unit(AdUnits.Rewarded, TestRewardedAndroid, TestRewardedIos), new AdRequest(), (ad, problem) =>
        {
            if (problem != null || ad == null)
            {
                Later(LoadRewarded, ref rewardedRetry);
                return;
            }
            rewarded = ad;
            rewardedAt = Time.realtimeSinceStartup;
            rewardedRetry = FirstRetry;
        });
    }

    public void ShowRewarded(Action<bool> closed)
    {
        if (!RewardedReady)
        {
            closed(false);
            return;
        }
        bool earned = false;
        RewardedAd ad = rewarded;
        ad.OnAdFullScreenContentClosed += () => { LoadRewarded(); closed(earned); };
        ad.OnAdFullScreenContentFailed += _ => { LoadRewarded(); closed(false); };
        ad.Show(_ => earned = true);
    }

    // ---------- Full screen ----------

    public bool FullScreenReady
    {
        get
        {
            if (fullScreen != null && Time.realtimeSinceStartup - fullScreenAt > FreshSeconds) LoadFullScreen();
            return fullScreen != null && fullScreen.CanShowAd();
        }
    }

    void LoadFullScreen()
    {
        fullScreen?.Destroy();
        fullScreen = null;
        InterstitialAd.Load(Unit(AdUnits.FullScreen, TestFullScreenAndroid, TestFullScreenIos), new AdRequest(), (ad, problem) =>
        {
            if (problem != null || ad == null)
            {
                Later(LoadFullScreen, ref fullScreenRetry);
                return;
            }
            fullScreen = ad;
            fullScreenAt = Time.realtimeSinceStartup;
            fullScreenRetry = FirstRetry;
        });
    }

    public void ShowFullScreen(Action closed)
    {
        if (!FullScreenReady)
        {
            closed();
            return;
        }
        InterstitialAd ad = fullScreen;
        ad.OnAdFullScreenContentClosed += () => { LoadFullScreen(); closed(); };
        ad.OnAdFullScreenContentFailed += _ => { LoadFullScreen(); closed(); };
        ad.Show();
    }

    // ---------- Consent ----------

    public bool HasPrivacyChoices => ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
    public void ShowPrivacyChoices() => ConsentForm.ShowPrivacyOptionsForm(_ => StartIfAllowed());

    // no signal or no ad to be had: ask again, waiting longer each time
    static void Later(Action load, ref float wait)
    {
        AdRetry.In(wait, load);
        wait = Mathf.Min(wait * 2f, LongestRetry);
    }
}

// Runs something after a wait, across scene loads.
public class AdRetry : MonoBehaviour
{
    public static void In(float seconds, Action then)
    {
        GameObject holder = new GameObject("AdRetry");
        DontDestroyOnLoad(holder);
        holder.AddComponent<AdRetry>().StartCoroutine(Wait(holder, seconds, then));
    }

    static System.Collections.IEnumerator Wait(GameObject holder, float seconds, Action then)
    {
        yield return new WaitForSecondsRealtime(seconds);
        Destroy(holder);
        then();
    }
}
