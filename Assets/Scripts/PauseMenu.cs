using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

// Pause overlay: freezes the game and offers resume, restart, controls, missions and home. Built at runtime.
public class PauseMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    // frame the menu closed on, so the same back press can't reopen it
    public static int ClosedFrame { get; private set; } = -1;

    Action onResume;

    public static PauseMenu Show(Canvas canvas, TMP_Text template, string levelName,
        Action onResume, Action onRestart, Action onMissions, Action onHome)
    {
        GameObject panel = new GameObject("PauseMenu", typeof(RectTransform));
        RectTransform root = panel.GetComponent<RectTransform>();
        root.SetParent(canvas.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        root.SetAsLastSibling();

        // the dim also swallows taps meant for the fight underneath
        Image dim = panel.AddComponent<Image>();
        dim.sprite = GameFX.WhiteSprite;
        dim.color = new Color(UIStyle.Ink.r, UIStyle.Ink.g, UIStyle.Ink.b, 0.84f);

        PauseMenu menu = panel.AddComponent<PauseMenu>();
        menu.onResume = onResume;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        IsOpen = true;

        RectTransform page = UIKit.Rect(root, "Page", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        page.sizeDelta = new Vector2(760f, 600f);
        TMP_Text title = UIKit.Heading(page, template, "PAUSED", 84f, TextAlignmentOptions.BottomLeft, new Vector2(0f, 0.8f), Vector2.one);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        TMP_Text subtitle = UIKit.Text(page, template, levelName, 30f, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0.7f), new Vector2(1f, 0.8f));
        subtitle.color = UIStyle.Dim;

        // back to the fight is the large red one; the rest wait in a quiet block under it
        Button resume = AddButton(page, template, "RESUME", "Play", UIStyle.Blood, new Vector2(0f, 0.43f), new Vector2(1f, 0.67f), menu.Resume);
        resume.GetComponentInChildren<TMP_Text>().fontSize = 46f;
        UIStyle.Primary(resume, UIStyle.Blood);
        AddButton(page, template, "RESTART LEVEL", "Swap", UIStyle.Steel, new Vector2(0f, 0.22f), new Vector2(0.49f, 0.4f), () => menu.Close(onRestart));
        // the fight's buttons, moved and resized by hand; the menu steps aside while it's open
        AddButton(page, template, "CONTROLS", "Settings", UIStyle.Steel, new Vector2(0.51f, 0.22f), new Vector2(1f, 0.4f), () =>
        {
            panel.SetActive(false);
            ControlsEditor.Show(canvas, template, () => { if (panel != null) panel.SetActive(true); });
        });
        AddButton(page, template, "MISSIONS", "Missions", UIStyle.Steel, new Vector2(0f, 0.01f), new Vector2(0.49f, 0.19f), () => onMissions?.Invoke());
        AddButton(page, template, "LEAVE FIGHT", "Home", UIStyle.Steel, new Vector2(0.51f, 0.01f), new Vector2(1f, 0.19f), () => menu.Close(onHome));
        UIEnter.Play(panel, page);
        return menu;
    }

    void Update()
    {
        // Android back button resumes, like closing any other overlay
        if (BackPressed() && Time.frameCount != ControlsEditor.ClosedFrame) Resume();
    }

    // the Input System reports Android's back button as the keyboard's escape key
    public static bool BackPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
    }

    void Resume()
    {
        Close(onResume);
    }

    void Close(Action then)
    {
        // always back to full speed: a hit-stop or slow-mo caught by the pause must not stick
        Time.timeScale = 1f;
        AudioListener.pause = false;
        IsOpen = false;
        ClosedFrame = Time.frameCount;
        Destroy(gameObject);
        then?.Invoke();
    }

    void OnDestroy()
    {
        // never leave the game frozen if the scene unloads under the menu
        if (IsOpen)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            IsOpen = false;
        }
    }

    static Button AddButton(RectTransform parent, TMP_Text template, string label, string icon, Color accent, Vector2 min, Vector2 max, Action onClick)
    {
        Button button = UIStyle.NewButton(parent, template, label, accent, 28f, onClick);
        UIKit.Stretch((RectTransform)button.transform, min, max);
        UIStyle.AddIcon(button, icon);
        return button;
    }
}
