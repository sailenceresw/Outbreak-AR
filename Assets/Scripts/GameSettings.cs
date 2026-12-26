using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;

public enum GraphicsQuality { Low, High }

// Player options saved on the device.
public static class GameSettings
{
    const string SoundKey = "Settings_Sound";
    const string VibrationKey = "Settings_Vibration";
    const string QualityKey = "Settings_Quality";
    const string RoomKey = "Settings_RuinedRoom";

    // raised when the graphics quality changes, so effects already on screen can follow it
    public static event System.Action QualityChanged;

    public static bool Sound
    {
        get => PlayerPrefs.GetInt(SoundKey, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(SoundKey, value ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
        }
    }

    public static bool Vibration
    {
        get => PlayerPrefs.GetInt(VibrationKey, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(VibrationKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    // asks for a 60 fps camera picture; more light-hungry, so it can be turned off for dark rooms
    public static bool SmoothCamera
    {
        get => PlayerPrefs.GetInt("SmoothCamera", 1) == 1;
        set
        {
            PlayerPrefs.SetInt("SmoothCamera", value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    // the view levels itself when the phone is held low; off keeps zombies pinned exactly to the real floor
    public static bool RelaxedHold
    {
        get => PlayerPrefs.GetInt("RelaxedHold", 1) == 1;
        set
        {
            PlayerPrefs.SetInt("RelaxedHold", value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    // sliding a thumb moves the crosshair and a tap shoots; off keeps it in the middle, aimed only by the phone
    public static bool ThumbAim
    {
        get => PlayerPrefs.GetInt("ThumbAim", 1) == 1;
        set
        {
            PlayerPrefs.SetInt("ThumbAim", value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    // zombies from every side of the room; off keeps them ahead, for playing without turning right round
    public static bool WholeRoom
    {
        get => PlayerPrefs.GetInt("WholeRoom", 0) == 1;
        set
        {
            PlayerPrefs.SetInt("WholeRoom", value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    // the scanned room is drawn as ruins; off shows the real room as the camera sees it
    public static bool RuinedRoom
    {
        get => PlayerPrefs.GetInt(RoomKey, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(RoomKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    // Low: the 3D view is drawn at 70% resolution (text and buttons stay sharp), without bloom or grain.
    // High: full resolution and every effect. Both aim for 60 FPS. Phones start on Low.
    public static GraphicsQuality Quality
    {
        get => (GraphicsQuality)PlayerPrefs.GetInt(QualityKey, (int)(Application.isMobilePlatform ? GraphicsQuality.Low : GraphicsQuality.High));
        set
        {
            PlayerPrefs.SetInt(QualityKey, (int)value);
            PlayerPrefs.DeleteKey(LighterKey);
            PlayerPrefs.Save();
            Apply();
            QualityChanged?.Invoke();
        }
    }

    // mid-range phones can't fill a full-resolution screen with zombies inside a 60 FPS frame
    const float LowRenderScale = 0.7f;

    // how far below the chosen quality this phone has to be drawn to keep up, found out in its first fights
    // (AutoQuality) and remembered: 0 as chosen, 1 lighter, 2 lighter still, without shadows and at a steady 30
    const string LighterKey = "Settings_Lighter";
    static readonly float[] LighterScale = { 1f, 0.86f, 0.78f };
    static readonly float[] LighterShadows = { 1f, 0.6f, 0f };

    public static int Lighter
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(LighterKey, 0), 0, QualityGovernor.Lightest);
        set
        {
            PlayerPrefs.SetInt(LighterKey, value);
            SaveQueue.Request();
            ApplyGraphicsQuality();
            ApplyTargetFrameRate();
        }
    }

    // the ruined room costs a lot to draw. Decided as the scene opens: it shouldn't vanish in the middle of a fight
    public static bool DrawRuinedRoom => RuinedRoom && !roomTooHeavy;
    static bool roomTooHeavy;

    public static bool HighQuality => Quality == GraphicsQuality.High;

    public static void Apply()
    {
        AudioListener.volume = Sound ? 1f : 0f;
        roomTooHeavy = Lighter >= QualityGovernor.Lightest;
        ApplyGraphicsQuality();
        ApplyFrameRate();
    }

    static void ApplyGraphicsQuality()
    {
        string targetName = HighQuality ? "High Fidelity" : "Performant";
        string[] qualityNames = QualitySettings.names;
        int targetIndex = System.Array.IndexOf(qualityNames, targetName);
        if (targetIndex < 0)
        {
            Debug.LogError("Graphics quality profile not found: " + targetName);
            return;
        }

        if (QualitySettings.GetQualityLevel() != targetIndex)
        {
            QualitySettings.SetQualityLevel(targetIndex, true);
        }

        // in the editor the rest would be written into the pipeline asset on disk
        if (Application.isEditor) return;

        bool high = HighQuality;
        Camera camera = Camera.main;
        if (camera != null) camera.allowHDR = high;

        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            urp.supportsHDR = high;
            ApplyRenderScale(urp);
            // 4x is too much for a mid-range phone at full resolution
            urp.msaaSampleCount = 2;
            urp.mainLightShadowmapResolution = high ? 2048 : 1024;
            urp.shadowCascadeCount = high ? 2 : 1;
            urp.shadowDistance = (high ? 20f : 12f) * LighterShadows[Lighter];
        }
    }

    // a story scene fills the whole screen with detail, so it's drawn at the low scale on either setting;
    // the subtitles stay sharp
    static bool storyPlaying;

    public static void SetStoryPlaying(bool playing)
    {
        if (storyPlaying == playing) return;
        storyPlaying = playing;
        ApplyTargetFrameRate();
        if (!Application.isEditor && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp) ApplyRenderScale(urp);
    }

    static void ApplyRenderScale(UniversalRenderPipelineAsset urp)
    {
        urp.renderScale = (HighQuality && !storyPlaying ? 1f : LowRenderScale) * LighterScale[Lighter];
    }

    static void ApplyFrameRate()
    {
        QualitySettings.vSyncCount = 0;

        // matching the camera's frame rate makes every frame wait for the next camera image, which
        // arrives out of step with the screen and shows up as stutter
        ARSession session = Object.FindFirstObjectByType<ARSession>();
        if (session != null) session.matchFrameRateRequested = false;
        ApplyTargetFrameRate();
    }

    // the camera and AR tracking run behind the menu, so a phone left on it would heat up and then
    // slow down in the next fight
    const int IdleMenuFrameRate = 30;
    static bool menuIdle;

    public static void SetMenuIdle(bool idle)
    {
        if (menuIdle == idle) return;
        menuIdle = idle;
        ApplyTargetFrameRate();
    }

    // nobody is holding the phone: just enough frames to notice the tap that wakes the game
    const int RestingFrameRate = 10;
    static bool resting;

    public static void SetResting(bool value)
    {
        if (resting == value) return;
        resting = value;
        ApplyTargetFrameRate();
    }

    static void ApplyTargetFrameRate()
    {
        Application.targetFrameRate = resting ? RestingFrameRate : menuIdle && !storyPlaying ? IdleMenuFrameRate
            // an even 30 looks smoother than anything uneven above it
            : Lighter >= QualityGovernor.Lightest ? 30 : 60;
    }
}
