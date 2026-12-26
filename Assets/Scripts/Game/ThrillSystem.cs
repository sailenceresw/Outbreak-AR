using System.Collections;
using UnityEngine;

// What makes the heart race in a fight: waves of pressure (PaceDirector), the blood rush that good shooting earns
// (BloodRush), and in later levels the moment the lights go out.
public class ThrillSystem : GameSystem
{
    // the first levels keep their gentle, even pace
    const int FirstPacedLevel = 2, FirstDarkLevel = 4;
    const float EvenGap = 1.5f;
    const float RushHeal = 4f;
    const float DarkSeconds = 6f;

    readonly PaceDirector pace = new PaceDirector();
    readonly BloodRush rush = new BloodRush();
    // how far into the level the lights fail; past 1 when they don't
    float darkAt;
    // a Blackout event has more than one coming
    int darkLeft;
    Coroutine darkness;

    public bool Rushing => rush.Active;
    public bool Peaking => Paced && pace.Pace == Pace.Peak;
    public float SpawnGap => Paced ? pace.SpawnGap : EvenGap;
    public int ExtraAlive => Paced ? pace.ExtraAlive : 0;

    bool Paced => Flow.Level != null && Flow.CurrentLevelIndex >= FirstPacedLevel && Flow.Level.objective != LevelObjective.Hunt;

    protected override void OnBind()
    {
        Flow.LevelPrepared += _ =>
        {
            pace.Reset();
            rush.Reset();
            LightsOn();
            bool canFail = Flow.Encounter == null && Flow.CurrentLevelIndex >= FirstDarkLevel && Flow.Level.objective != LevelObjective.Boss;
            darkLeft = Flow.Encounter != null ? Flow.Encounter.lightsOut : 0;
            darkAt = darkLeft > 0 ? NextDark(0f) : canFail && Random.value < 0.6f ? Random.Range(0.3f, 0.7f) : 2f;
        };
        Flow.StateChanged += state =>
        {
            if (state == GameControllerScript.GameState.Playing) return;
            rush.Reset();
            LightsOn();
            if (Hud != null) Hud.SetRush(0f, false);
            if (PostFX.Instance != null) PostFX.Instance.SetRush(false);
        };
        Spawner.ZombieKilled += _ => OnKill();
    }

    // during fights only
    public void Tick()
    {
        if (Paced && pace.Tick(Time.deltaTime, Player.Current / Mathf.Max(Player.Max, 1f))) BreakOut();
        if (rush.Tick(Time.deltaTime) && PostFX.Instance != null) PostFX.Instance.SetRush(false);
        if (Hud != null) Hud.SetRush(rush.Amount, rush.Active);

        // never on top of a bite, which has its own clock and needs eyes
        if (Flow.Progress >= darkAt && !Game.Infection.Bitten)
        {
            darkLeft--;
            darkAt = darkLeft > 0 ? NextDark(Flow.Progress) : 2f;
            // the next can come due before this one is over when kills are the measure
            LightsOn();
            darkness = StartCoroutine(LightsOut());
        }
    }

    // spreads those still to come over what's left of the fight
    float NextDark(float from) => from + ((0.92f - from) / (darkLeft + 1) * Random.Range(0.8f, 1.1f));

    void BreakOut()
    {
        // the siren already announces hordes
        if (Spawner.HordeActive) return;
        ShowMessage("THEY SMELL YOU", 1.6f, new Color(1f, 0.35f, 0.25f));
        GameAudio.Play(GameAudio.Shriek, 0.35f, 0.7f);
        if (Hud != null) Hud.Shake(5f);
    }

    // ---------- Blood rush ----------

    void OnKill()
    {
        if (!Flow.IsPlaying) return;
        if (rush.Active)
        {
            Player.Heal(RushHeal);
            return;
        }
        if (rush.Kill(Flow.Combo)) StartRush();
    }

    public void OnHeadshotKill()
    {
        if (Flow.IsPlaying && rush.Headshot()) StartRush();
    }

    void StartRush()
    {
        Pickups.StartRapidFire(BloodRush.Seconds);
        ShowMessage("BLOOD RUSH!\n<size=65%>Double score. Kills heal you</size>", 2f, UIStyle.Gold);
        GameAudio.Play(GameAudio.PowerUp, 0.9f, 0.75f);
        if (PostFX.Instance != null)
        {
            PostFX.Instance.SetRush(true);
            PostFX.Instance.Jolt(0.6f);
        }
        if (Hud != null) Hud.Shake(8f);
    }

    // ---------- Lights out ----------

    // the room drops into near darkness; every shot lights it for a moment. People are standing among real
    // furniture, so it never goes fully black and the first thing it says is to stand still.
    IEnumerator LightsOut()
    {
        GameAudio.Play(GameAudio.Impact, 1f, 0.45f);
        if (PostFX.Instance != null) PostFX.Instance.SetDark(true);
        ShowMessage("LIGHTS OUT. STAND STILL.", 2.2f, UIStyle.Bone);
        yield return new WaitForSeconds(1.6f);

        // breathing, somewhere behind
        Transform eye = MainCamera.transform;
        GameAudio.PlayAt(Spawner.GroanClip(), eye.position - eye.forward * 1.6f, 1f, 0.6f);
        Spawner.ComeFromBehind();
        yield return new WaitForSeconds(DarkSeconds - 1.6f);
        LightsOn();
    }

    void LightsOn()
    {
        if (darkness != null) StopCoroutine(darkness);
        darkness = null;
        if (PostFX.Instance != null) PostFX.Instance.SetDark(false);
    }

    public void OnShot()
    {
        if (darkness != null && PostFX.Instance != null) PostFX.Instance.LightUp();
    }
}
