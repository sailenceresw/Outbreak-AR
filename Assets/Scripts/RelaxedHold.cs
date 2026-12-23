using UnityEngine;
using UnityEngine.InputSystem;

// Tilts the game's view up by as much as the player rests the phone down (HoldAngle), so zombies stand in the
// middle of the screen while the arms are low. The AR tracking writes the phone's true pose onto the camera several
// times a frame; this adds the lift after each write. Only the camera turns: the scanned room stays where it is.
public class RelaxedHold : MonoBehaviour
{
    readonly HoldAngle hold = new HoldAngle();
    GameControllerScript game;
    // the phone's own rotation, and what was last written over it
    Quaternion tracked, written;

    public static void Attach(GameControllerScript game, Camera camera)
    {
        if (camera == null) return;
        RelaxedHold relaxed = camera.gameObject.AddComponent<RelaxedHold>();
        relaxed.game = game;
        relaxed.tracked = relaxed.written = camera.transform.localRotation;
    }

    void OnEnable()
    {
        // the tracking driver listens to the same event and was there first
        InputSystem.onAfterUpdate += Apply;
        Application.onBeforeRender += Apply;
    }

    void OnDisable()
    {
        InputSystem.onAfterUpdate -= Apply;
        Application.onBeforeRender -= Apply;
        ReadPhone();
        transform.localRotation = tracked;
    }

    void Update()
    {
        if (game == null) return;
        ReadPhone();
        Vector3 ahead = tracked * Vector3.forward;
        if (transform.parent != null) ahead = transform.parent.rotation * ahead;
        float down = -Mathf.Asin(Mathf.Clamp(ahead.y, -1f, 1f)) * Mathf.Rad2Deg;

        GameControllerScript.GameState state = game.Flow.State;
        bool settling = state == GameControllerScript.GameState.LevelIntro || state == GameControllerScript.GameState.LevelComplete;
        bool active = GameSettings.RelaxedHold && (settling || state == GameControllerScript.GameState.Playing
            || state == GameControllerScript.GameState.Turned || state == GameControllerScript.GameState.Night);
        hold.Tick(Time.deltaTime, down, active, settling);
    }

    // anything other than what was written here is a new reading from the tracking; when tracking is lost
    // nothing new comes, and lifting the old value again would send the view climbing
    void ReadPhone()
    {
        Quaternion now = transform.localRotation;
        if (now.x != written.x || now.y != written.y || now.z != written.z || now.w != written.w) tracked = now;
    }

    void Apply()
    {
        ReadPhone();
        transform.localRotation = tracked * Quaternion.Euler(-hold.Lift, 0f, 0f);
        written = transform.localRotation;
    }
}
