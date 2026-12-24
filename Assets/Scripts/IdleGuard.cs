using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using TMPro;

// A phone put down with the game open keeps the camera, AR tracking and 60 frames a second running until
// it overheats. When nobody touches or moves it, a fight pauses itself, and a little later on any screen
// the camera and tracking stop until the next tap.
public class IdleGuard : MonoBehaviour
{
    const float PauseAfterSeconds = 45f;
    const float RestAfterSeconds = 90f;
    // in g: a hand is never this steady, a table always is
    const float HandShake = 0.02f;
    // the home screen draws its own street and shows nothing of the camera, so after this long on it or its
    // menus the camera and tracking stop, quietly, until the player sets off for a fight
    const float MenuCameraSeconds = 20f;

    static IdleGuard current;

    GameControllerScript game;
    ARSession session;
    GameObject overlay;
    Vector3 restingPull;
    float lastActiveTime;
    float restStartTime;
    float menuSince;
    bool resting;
    bool waking;
    bool menuPaused;
    TMP_Text overlayText;

    public static void Attach(GameControllerScript game)
    {
        IdleGuard guard = game.gameObject.AddComponent<IdleGuard>();
        current = guard;
        guard.game = game;
        guard.session = FindFirstObjectByType<ARSession>();
        guard.restingPull = Input.acceleration;
        guard.lastActiveTime = Time.unscaledTime;
    }

    void Update()
    {
        bool touched = Input.touchCount > 0 || Input.GetMouseButton(0) || PauseMenu.BackPressed();

        if (waking) return;
        if (!resting) MenuCamera();
        if (resting)
        {
            // stay up until the finger lifts, so the waking tap can't also press a button underneath
            if (touched) lastActiveTime = Time.unscaledTime;
            else if (lastActiveTime > restStartTime) StartCoroutine(Wake());
            return;
        }

        Vector3 pull = Input.acceleration;
        if (touched || (pull - restingPull).sqrMagnitude > HandShake * HandShake)
        {
            lastActiveTime = Time.unscaledTime;
            restingPull = pull;
        }

        float idle = Time.unscaledTime - lastActiveTime;
        if (idle > PauseAfterSeconds && game.IsPlaying && !PauseMenu.IsOpen) game.UI.OpenPauseMenu();
        // the first night asks the player to hold still
        if (idle > RestAfterSeconds && !game.Night.Running) Rest();
    }

    void Rest()
    {
        resting = true;
        restStartTime = Time.unscaledTime;
        GameSettings.SetResting(true);
        if (session != null) session.enabled = false;
        ShowOverlay();
    }

    // The phone's camera service can crash and restart on its own while the camera is off (seen on a
    // Redmi Note 10 Pro). If AR starts in that gap, ARCore finds no camera and its own thread takes the
    // whole app down, so wait until the camera is listed again.
    IEnumerator Wake()
    {
        waking = true;
        if (!CameraReady() && overlayText != null) overlayText.text = "STARTING CAMERA...";
        for (float waited = 0f; waited < 30f && !CameraReady(); waited += 0.5f)
        {
            yield return new WaitForSecondsRealtime(0.5f);
        }
        waking = false;
        resting = false;
        restingPull = Input.acceleration;
        lastActiveTime = Time.unscaledTime;
        GameSettings.SetResting(false);
        // woken on the home screen, the camera can stay off
        if (session != null && !menuPaused) session.enabled = true;
        if (overlay != null) Destroy(overlay);
    }

    void MenuCamera()
    {
        if (session == null) return;
        bool onMenu = game.Flow.State == GameControllerScript.GameState.Intro;
        if (!onMenu)
        {
            menuSince = Time.unscaledTime;
            if (menuPaused) StartCoroutine(MenuCameraBack());
            return;
        }
        if (!menuPaused && Time.unscaledTime - menuSince > MenuCameraSeconds)
        {
            menuPaused = true;
            session.enabled = false;
        }
    }

    // on the way to a fight; the scan waits for tracking anyway, so the wait for the camera is hidden in it
    IEnumerator MenuCameraBack()
    {
        waking = true;
        yield return WaitForCamera();
        menuPaused = false;
        waking = false;
        lastActiveTime = Time.unscaledTime;
        session.enabled = true;
    }

    static IEnumerator WaitForCamera()
    {
        for (float waited = 0f; waited < 30f && !CameraReady(); waited += 0.5f)
        {
            yield return new WaitForSecondsRealtime(0.5f);
        }
    }

    // The next scene starts its own AR session straight away, so a scene loaded while the camera is off waits for
    // it like waking does. The screen is already black by then.
    public static IEnumerator BeforeSceneLoad()
    {
        if (current != null && (current.menuPaused || current.resting)) yield return WaitForCamera();
    }

    static bool CameraReady()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject manager = activity.Call<AndroidJavaObject>("getSystemService", "camera"))
            {
                string[] ids = manager.Call<string[]>("getCameraIdList");
                if (ids == null || ids.Length == 0) return false;
                using (AndroidJavaObject characteristics = manager.Call<AndroidJavaObject>("getCameraCharacteristics", ids[0]))
                {
                    return characteristics != null;
                }
            }
        }
        catch (System.Exception)
        {
            return false;
        }
#else
        return true;
#endif
    }

    // leaving the app and coming back counts as activity
    void OnApplicationPause(bool paused)
    {
        if (!paused) lastActiveTime = Time.unscaledTime;
    }

    void OnDestroy()
    {
        if (resting) GameSettings.SetResting(false);
        if (overlay != null) Destroy(overlay);
    }

    // its own canvas on top of every menu, which also swallows the waking tap
    void ShowOverlay()
    {
        overlay = new GameObject("Resting", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        // TextMesh Pro reads each letter's size from these; the scene's canvas passes them too
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        CanvasScaler scaler = overlay.GetComponent<CanvasScaler>();
        ScreenLayout.Apply(scaler);

        GameObject dim = new GameObject("Dim", typeof(RectTransform));
        dim.transform.SetParent(overlay.transform, false);
        Fill((RectTransform)dim.transform);
        Image image = dim.AddComponent<Image>();
        image.sprite = GameFX.WhiteSprite;
        image.color = Color.black;

        if (game.playerHealthText == null) return;
        TMP_Text text = Instantiate(game.playerHealthText, overlay.transform, false);
        overlayText = text;
        foreach (Transform child in text.transform) Destroy(child.gameObject);
        Fill(text.rectTransform);
        text.gameObject.SetActive(true);
        text.richText = true;
        text.text = "RESTING\n<size=33>Camera off to keep your phone cool.\nTap to go on.</size>";
        text.enableAutoSizing = false;
        text.fontSize = 62f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(1f, 1f, 1f, 0.75f);
        text.raycastTarget = false;
    }

    static void Fill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
