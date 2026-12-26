using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using Object = UnityEngine.Object;

// Pictures of every menu and of the fight's buttons without a phone, to check the layout.
// Unity.exe -batchmode -projectPath . -executeMethod ScreenPreview.RenderAll   (no -quit: it runs the game and exits itself)
// Pictures go to Logs/ScreenPreview.
public static class ScreenPreview
{
    const string Flag = "ScreenPreview";
    const string Folder = "Logs/ScreenPreview";
    // a long phone; the game's canvas has the same units
    const int Width = 1778, Height = 800;

    static Camera lens;
    static RenderTexture target;

    [MenuItem("Tools/Outbreak/Preview Screens")]
    public static void RenderAll()
    {
        SessionState.SetBool(Flag, true);
        EditorSceneManager.OpenScene("Assets/Scenes/Level1.unity");
        EditorApplication.EnterPlaymode();
    }

    // presses every fight button where a thumb would, in the scene of chapters 2 to 5
    public static void CheckButtons()
    {
        SessionState.SetBool(Flag + "Buttons", true);
        SessionState.SetBool(Flag, true);
        EditorSceneManager.OpenScene("Assets/Scenes/Level2.unity");
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        if (!SessionState.GetBool(Flag, false)) return;
        SessionState.SetBool(Flag, false);
        GameControllerScript game = Object.FindAnyObjectByType<GameControllerScript>();
        bool buttonsOnly = SessionState.GetBool(Flag + "Buttons", false);
        SessionState.SetBool(Flag + "Buttons", false);
        game.StartCoroutine(Guard(buttonsOnly ? RunButtons(game) : Run(game)));
    }

    // a screen that throws must still end the run
    static IEnumerator Guard(IEnumerator steps)
    {
        while (true)
        {
            try
            {
                if (!steps.MoveNext()) break;
            }
            catch (Exception exception)
            {
                Debug.LogError("ScreenPreview stopped: " + exception);
                break;
            }
            yield return steps.Current;
        }
        Debug.Log("ScreenPreview: done");
        if (Application.isBatchMode) EditorApplication.Exit(0);
        else EditorApplication.ExitPlaymode();
    }

    static IEnumerator RunButtons(GameControllerScript game)
    {
        yield return SetUp(game);
        // the scene fades in under a black picture that takes every press
        while (game.fadeImage != null && game.fadeImage.activeSelf) yield return null;
        HomeScreen home = Object.FindAnyObjectByType<HomeScreen>();
        if (home != null) home.gameObject.SetActive(false);
        game.scanPrompt.SetActive(false);
        game.UI.ShowCombatButtons(true);
        game.shootButton.SetActive(true);
        Get<GameObject>(game.UI, "leftFireButton").SetActive(true);
        Get<GameObject>(game.UI, "pauseButton").SetActive(true);
        game.UI.Hud.SetVisible(true);
        yield return Capture("20-fight-chapter-2");
        yield return PressButtons(game);
    }

    static IEnumerator PressButtons(GameControllerScript game)
    {
        WeaponSystem guns = game.Weapons;
        guns.ResetLoadout(5);
        guns.TickReload();
        game.Flow.SetState(GameControllerScript.GameState.Playing);
        for (float end = Time.time + 4f; Time.time < end;)
        {
            guns.TickReload();
            yield return null;
        }
        foreach (string name in new[] { "FIRE", "leftFireButton", "aimButton", "reloadButton", "grenadeButton", "trapButton", "swapButton", "pauseButton" })
        {
            GameObject button = name == "FIRE" ? game.shootButton : Get<GameObject>(game.UI, name);
            PointerEventData press = new PointerEventData(EventSystem.current) { position = lens.WorldToScreenPoint(((RectTransform)button.transform).TransformPoint(((RectTransform)button.transform).rect.center)) };
            List<RaycastResult> hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(press, hits);
            GameObject top = hits.Count > 0 ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) : null;
            string result = top == button ? "reached" : "COVERED by " + (hits.Count > 0 ? hits[0].gameObject.name : "nothing");
            if (top == button && (name == "FIRE" || name == "leftFireButton"))
            {
                int before = guns.LoadedRounds;
                ExecuteEvents.Execute(button, press, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(button, press, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(button, press, ExecuteEvents.pointerClickHandler);
                result += ", rounds " + before + " -> " + guns.LoadedRounds;
                for (float end = Time.time + 1f; Time.time < end;) yield return null;
            }
            Debug.Log("ScreenPreview button " + name + " at " + press.position + ": " + result);
        }
    }

    static IEnumerator SetUp(GameControllerScript game)
    {
        Directory.CreateDirectory(Folder);
        for (int i = 0; i < 20; i++) yield return null;
        // nothing may change on its own while the pictures are taken
        game.enabled = false;
        // on a slow computer the run outlasts the idle timer, and RESTING would cover the buttons
        // removed, not just switched off: on a slow start it may already be showing RESTING, and removing it takes that down too
        foreach (IdleGuard guard in Object.FindObjectsByType<IdleGuard>(FindObjectsInactive.Include)) Object.DestroyImmediate(guard);

        lens = new GameObject("PreviewCamera").AddComponent<Camera>();
        lens.transform.position = Vector3.up * 1000f;
        lens.clearFlags = CameraClearFlags.SolidColor;
        // a dim room
        lens.backgroundColor = new Color(0.3f, 0.29f, 0.27f);
        target = new RenderTexture(Width, Height, 24);
        lens.targetTexture = target;
    }

    static IEnumerator Run(GameControllerScript game)
    {
        yield return SetUp(game);

        TMP_Text template = game.playerHealthText;
        Canvas canvas = template.canvas.rootCanvas;
        UIController ui = game.UI;
        HomeScreen home = Object.FindAnyObjectByType<HomeScreen>();

        yield return Capture("01-home");
        Call(home, "ShowSettings");
        yield return Capture("02-settings");
        Object.Destroy(Get<GameObject>(home, "settingsPanel"));

        yield return Menu("03-levels", LevelSelectMenu.Show(canvas, template, _ => { }));
        yield return Menu("03-event", EventScreen.Show(canvas, template, _ => { }));
        yield return Menu("04-missions", MissionBoard.Show(canvas, template, _ => { }, null));
        ShopMenu shop = ShopMenu.Show(canvas, template, null);
        Type tabs = typeof(ShopMenu).GetNestedType("Tab", BindingFlags.NonPublic);
        foreach (object tab in Enum.GetValues(tabs))
        {
            Call(shop, "SelectTab", tab);
            yield return Capture("05-shop-" + tab.ToString().ToLower());
        }
        Object.Destroy(shop.gameObject);
        yield return Menu("06-dex", DexMenu.Show(canvas, template, null));
        yield return Menu("07-profile", ProfileMenu.Show(canvas, template, null));
        yield return Menu("08-achievements", AchievementsMenu.Show(canvas, template, null));
        yield return Menu("09-map", MapScreen.Show(canvas, template, _ => { }, null));

        PerkPicker.Show(canvas, template, RunPerks.Offer(true, n => 0), _ => { });
        yield return Capture("10-upgrades");
        PerkPicker.CloseOpen();

        home.gameObject.SetActive(false);
        game.scanPrompt.SetActive(true);
        Get<GameObject>(ui, "homeButton").SetActive(true);
        yield return Capture("11-scan");
        game.scanPrompt.SetActive(false);
        Get<GameObject>(ui, "homeButton").SetActive(false);

        ui.ShowCombatButtons(true);
        game.shootButton.SetActive(true);
        Get<GameObject>(ui, "leftFireButton").SetActive(true);
        Get<TMP_Text>(ui, "swapButtonLabel").text = "PUMP SHOTGUN\n<size=130%>18</size>";
        Get<TMP_Text>(ui, "grenadeCount").text = "2";
        Get<TMP_Text>(ui, "trapCount").text = "3";
        Get<Image>(ui, "reloadRing").fillAmount = 0.65f;
        Get<GameObject>(ui, "pauseButton").SetActive(true);
        GameHUD hud = ui.Hud;
        hud.SetVisible(true);
        hud.SetCrosshairVisible(true);
        hud.SetHealth(72f, 100f);
        hud.SetXP(5, 0.6f);
        hud.SetAmmo("MAGNUM REVOLVER", "6<size=55%><color=#BBBBBB> / 24</color></size>", Color.white);
        hud.SetScore(3300, 4);
        hud.SetObjective("Eliminate 12 more");
        hud.SetCatchHint("TRAP 62%");
        hud.Callout("HEADSHOT!", Color.yellow, 60f);
        List<Image> dots = Get<List<Image>>(hud, "mapDots");
        for (int i = 0; i < 5; i++)
        {
            dots[i].gameObject.SetActive(true);
            dots[i].rectTransform.anchoredPosition = Quaternion.Euler(0f, 0f, i * 67f) * Vector2.up * (30f + 12f * i);
            dots[i].rectTransform.sizeDelta = Vector2.one * 14f;
            dots[i].color = Color.red;
        }
        yield return Capture("12-fight");

        // the radio talking during the fight
        Call(game.Story, "Show", "MIRA", "Are you OK? I heard screaming in your street. Call me back!");
        for (float end = Time.realtimeSinceStartup + 0.6f; Time.realtimeSinceStartup < end;) yield return null;
        yield return Capture("12e-radio");
        Get<CanvasGroup>(game.Story, "fade").alpha = 0f;
        game.Story.GetType().GetField("showUntil", Hidden).SetValue(game.Story, 0f);

        // things on the floor: the floor is where the AR camera stands, less its height, so the
        // phone's camera is put by the lens for these, and the lens looks down at the floor ahead
        Camera phone = Camera.main != null ? Camera.main : lens;
        Vector3 phoneWas = phone.transform.position;
        Quaternion lensWas = lens.transform.rotation;
        phone.transform.position = lens.transform.position;
        lens.transform.rotation = Quaternion.Euler(34f, lensWas.eulerAngles.y, 0f);
        Vector3 ahead = Quaternion.Euler(0f, lensWas.eulerAngles.y, 0f) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0f, lensWas.eulerAngles.y, 0f) * Vector3.right;
        Vector3 floor = lens.transform.position + Vector3.down * (lens.transform.position.y - ARWorld.FloorY);

        // salvage the dead dropped
        List<GameObject> pieces = new List<GameObject>();
        for (int i = 0; i < Salvage.Types.Length; i++)
        {
            Vector3 spot = floor + ahead * (1.7f + 0.2f * (i % 2)) + right * ((i - 1.5f) * 0.42f);
            pieces.Add(SalvagePickup.Spawn(Salvage.Types[i], spot).gameObject);
        }
        yield return Capture("12c-salvage");
        foreach (GameObject piece in pieces) Object.Destroy(piece);
        pieces.Clear();

        // a supply drop of each kind and two story items, standing on the floor
        pieces.Add(SupplyDrop.Spawn(game.ammoPickupPrefab, true, floor + ahead * 1.9f - right * 0.55f, ahead));
        pieces.Add(SupplyDrop.Spawn(game.healthPickupPrefab, false, floor + ahead * 1.9f + right * 0.55f, ahead));
        pieces.Add(StoryItem.Spawn("Keycard", floor + ahead * 1.45f - right * 0.1f, ahead, null).gameObject);
        pieces.Add(StoryItem.Spawn("Diary", floor + ahead * 2.5f + right * 0.05f, ahead, null).gameObject);
        for (float end = Time.realtimeSinceStartup + 0.5f; Time.realtimeSinceStartup < end;) yield return null;
        yield return Capture("12d-drops");
        foreach (GameObject piece in pieces) Object.Destroy(piece);

        // the ruined room: a made-up rectangular room around the player, its walls as RoomScan
        // would measure them, with the floor where the phone is held at 1.3 m
        ARWorld world = ARWorld.Instance;
        if (world != null && RoomScan.Instance != null)
        {
            System.Reflection.FieldInfo hasFloor = typeof(ARWorld).GetField("hasFloor", Hidden);
            System.Reflection.FieldInfo floorY = typeof(ARWorld).GetField("floorY", Hidden);
            hasFloor.SetValue(world, true);
            RoomWorld.ShowForPreview = true;
            floorY.SetValue(world, lens.transform.position.y - 1.3f);
            float yaw = lensWas.eulerAngles.y;
            RoomScan.Instance.Preview(lens.transform.position, bin =>
            {
                Vector3 d = Quaternion.Euler(0f, -yaw, 0f) * RoomScan.Direction(bin);
                float front = d.z > 0f ? 2.6f / d.z : d.z < 0f ? 2.2f / -d.z : 99f;
                float side = d.x > 0f ? 2.0f / d.x : d.x < 0f ? 1.9f / -d.x : 99f;
                return Mathf.Min(front, side);
            });
            lens.transform.rotation = Quaternion.Euler(8f, yaw + 25f, 0f);
            for (float end = Time.realtimeSinceStartup + 1.2f; Time.realtimeSinceStartup < end;) yield return null;
            RoomWorld room = Object.FindAnyObjectByType<RoomWorld>();
            if (room != null)
            {
                MeshFilter ring = room.GetType().GetField("walls", Hidden).GetValue(room) as MeshFilter;
                GameObject ground = room.GetType().GetField("floor", Hidden).GetValue(room) as GameObject;
                Debug.Log("ScreenPreview room: visible=" + room.GetType().GetField("visible", Hidden).GetValue(room) +
                    " ruined=" + GameSettings.RuinedRoom + " state=" + game.State + " floor=" + (ground != null && ground.activeInHierarchy) +
                    " wall vertices=" + (ring != null ? ring.sharedMesh.vertexCount : -1) + " known=" + RoomScan.KnownFraction() +
                    " realFloor=" + ARWorld.HasRealFloor + " floorY=" + ARWorld.FloorY + " lens=" + lens.transform.position + " cullingMask=" + lens.cullingMask);
            }
            else Debug.Log("ScreenPreview room: no RoomWorld");
            yield return Capture("12f-room");
            lens.transform.rotation = Quaternion.Euler(8f, yaw - 140f, 0f);
            for (float end = Time.realtimeSinceStartup + 0.4f; Time.realtimeSinceStartup < end;) yield return null;
            yield return Capture("12g-room-behind");
            hasFloor.SetValue(world, false);
            RoomWorld.ShowForPreview = false;
        }
        phone.transform.position = phoneWas;
        lens.transform.rotation = lensWas;
        // the level 1 scene has its own copy of the FIRE button
        yield return PressButtons(game);
        game.Flow.SetState(GameControllerScript.GameState.Intro);
        game.UI.HideHomeScreen();

        Call(game.Coach, "ShowBubble", "Zombies rise from the floor. Turn around to find them.");
        yield return Capture("12b-tip");
        Call(game.Coach, "Hide");
        Call(game.Hunt, "BuildRadar");
        Call(game.Hunt, "SetRadar", true);
        yield return Capture("12c-hunt");
        Call(game.Coach, "Hide");
        Call(game.Hunt, "SetRadar", false);

        hud.SetBoss("SECURITY CHIEF", 0.6f);
        hud.ShowBanner("LEVEL 4: THE CHIEF", "Bring him down", 0f);
        for (int i = 0; i < 40; i++) yield return null;
        yield return Capture("13-banner");
        hud.HideBanner();
        hud.HideBoss();
        hud.Callout(string.Empty, Color.white, 0f);

        PauseMenu pause = PauseMenu.Show(canvas, template, "Level 1: First Contact", null, null, null, null);
        yield return Capture("14-pause");
        // pause > CONTROLS: the fight's buttons, each with a ring to drag
        pause.gameObject.SetActive(false);
        ControlsEditor editor = ControlsEditor.Show(canvas, template, null);
        Call(editor, "Pick", (int?)0);
        yield return Capture("14b-controls");
        Call(editor, "Cancel");
        pause.gameObject.SetActive(true);
        Call(pause, "Resume");

        ui.ShowCombatButtons(false);
        foreach (string button in new[] { "leftFireButton", "grenadeButton", "trapButton", "reloadButton", "aimButton", "pauseButton" }) Get<GameObject>(ui, button).SetActive(false);
        game.shootButton.SetActive(false);
        foreach (string button in new[] { "homeButton", "missionsButton" }) Get<GameObject>(ui, button).SetActive(true);
        hud.ShowResults("YOU DIED", new Color(0.9f, 0.15f, 0.1f), "Score 3,300\nKills 24   Accuracy 61%\nBest combo x7\n+120 XP   +45 SP");
        hud.SetShare("preview");
        game.youLostPrompt.SetActive(true);
        typeof(LevelFlowManager).GetMethod("SetPromptTextVisible", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { game.youLostPrompt, false });
        for (int i = 0; i < 80; i++) yield return null;
        yield return Capture("15-lost");
        game.youLostPrompt.SetActive(false);
        if (game.youWonPrompt != null) game.youWonPrompt.SetActive(true);
        yield return Capture("16-won");
        if (game.youWonPrompt != null) game.youWonPrompt.SetActive(false);
        hud.HideResults();
        foreach (string button in new[] { "homeButton", "missionsButton" }) Get<GameObject>(ui, button).SetActive(false);

        StoryPlayer.Show(template, StoryScript.Opening(4), "Chapter 2: Halden Academy", "5. The Corridors", "START LEVEL", null);
        for (float end = Time.realtimeSinceStartup + 3f; Time.realtimeSinceStartup < end;) yield return null;
        yield return Capture("17-story");
        StoryPlayer.ShowJournal(template);
        for (float end = Time.realtimeSinceStartup + 3f; Time.realtimeSinceStartup < end;) yield return null;
        yield return Capture("18-journal");
    }

    static IEnumerator Menu(string name, Component menu)
    {
        yield return Capture(name);
        Object.Destroy(menu.gameObject);
    }

    static IEnumerator Capture(string name)
    {
        foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
        {
            if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = lens;
            // just past the near plane, so the controls stay in front of the room as on the phone
            canvas.planeDistance = lens.nearClipPlane + 0.05f;
        }
        // the canvases settle on the new size
        for (int i = 0; i < 6; i++) yield return null;
        // and a menu that has just opened finishes moving in
        while (UIEnter.Playing > 0) yield return null;
        lens.Render();
        RenderTexture.active = target;
        Texture2D picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        RenderTexture.active = null;
        File.WriteAllBytes(Folder + "/" + name + ".png", picture.EncodeToPNG());
        Object.Destroy(picture);
    }

    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    static void Call(object on, string method, params object[] with) => on.GetType().GetMethod(method, Hidden).Invoke(on, with);

    static T Get<T>(object from, string field) => (T)from.GetType().GetField(field, Hidden).GetValue(from);
}
