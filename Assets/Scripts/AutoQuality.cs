using UnityEngine;

// Keeps fights smooth on phones that can't manage 60 frames a second: measures them while the player is fighting
// and has GameSettings draw less when they fall behind (QualityGovernor decides when).
public class AutoQuality : MonoBehaviour
{
    GameControllerScript game;
    QualityGovernor governor;

    public static void Attach(GameControllerScript game)
    {
        AutoQuality auto = game.gameObject.AddComponent<AutoQuality>();
        auto.game = game;
        auto.governor = new QualityGovernor(GameSettings.Lighter);
    }

    void OnEnable()
    {
        GameSettings.QualityChanged += StartOver;
    }

    void OnDisable()
    {
        GameSettings.QualityChanged -= StartOver;
    }

    // the player picked a quality themselves, so it gets a fair try
    void StartOver()
    {
        governor = new QualityGovernor(GameSettings.Lighter);
    }

    void Update()
    {
        // the editor's own windows eat into its frames
        if (Application.isEditor) return;
        if (!game.IsPlaying || PauseMenu.IsOpen)
        {
            governor.Restart();
            return;
        }
        if (!governor.Tick(Time.unscaledDeltaTime)) return;
        GameSettings.Lighter = governor.Step;
        Track.Event("drawn_lighter", "step", governor.Step, "phone", SystemInfo.deviceModel);
    }
}
