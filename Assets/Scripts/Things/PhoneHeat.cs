using UnityEngine;

// How warm Android says the phone is, from 0 (not at all) to 6 (about to switch off). Asked now and then: it's slow
// to change, and the question isn't free. Always 0 where the phone can't say.
public static class PhoneHeat
{
    const float AskEvery = 5f;
    static float nextAsk;
    static int level;
#if UNITY_ANDROID && !UNITY_EDITOR
    static AndroidJavaObject power;
#endif

    public static int Level
    {
        get
        {
            if (Time.unscaledTime < nextAsk) return level;
            nextAsk = Time.unscaledTime + AskEvery;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (power == null)
                {
                    using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    {
                        power = activity.Call<AndroidJavaObject>("getSystemService", "power");
                    }
                }
                level = power.Call<int>("getCurrentThermalStatus");
            }
            catch (AndroidJavaException)
            {
                level = 0;
            }
#endif
            return level;
        }
    }
}
