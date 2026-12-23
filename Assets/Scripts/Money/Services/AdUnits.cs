// The ad units of this game in AdMob. Empty means Google's test ads. See docs/earning.md.
public static class AdUnits
{
#if UNITY_IOS
    public const string Rewarded = "";
    public const string FullScreen = "";
#else
    public const string Rewarded = "";
    public const string FullScreen = "";
#endif

    // builds for testers always show test ads, whatever is filled in above
#if UNITY_EDITOR || DEVELOPMENT_BUILD || OUTBREAK_TEST_MONEY
    public const bool TestBuild = true;
#else
    public const bool TestBuild = false;
#endif
}
