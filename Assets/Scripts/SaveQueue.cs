using UnityEngine;

// Writes PlayerPrefs to storage a few seconds after a change instead of straight away. One kill changes
// XP, missions and stats, and PlayerPrefs.Save() blocks the frame each time it's called.
// Purchases and settings still save immediately.
public class SaveQueue : MonoBehaviour
{
    const float DelaySeconds = 8f;

    static SaveQueue instance;
    static bool pending;
    static float saveAt;

    public static void Request()
    {
        if (instance == null)
        {
            GameObject holder = new GameObject("SaveQueue");
            DontDestroyOnLoad(holder);
            instance = holder.AddComponent<SaveQueue>();
        }
        if (pending) return;
        pending = true;
        saveAt = Time.unscaledTime + DelaySeconds;
    }

    static void Flush()
    {
        if (!pending) return;
        pending = false;
        PlayerPrefs.Save();
    }

    void Update()
    {
        if (pending && Time.unscaledTime >= saveAt) Flush();
    }

    // Android can kill the app any time after it leaves the screen
    void OnApplicationPause(bool paused)
    {
        if (paused) Flush();
    }

    void OnApplicationQuit()
    {
        Flush();
    }

    void OnDestroy()
    {
        Flush();
    }
}
