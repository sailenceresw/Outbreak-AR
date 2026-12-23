using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Rows of settings in two columns: an icon, what it is, what it does, and a switch or a button at the end.
// The whole row can be tapped.
public class SettingRows
{
    const int Columns = 2;

    readonly RectTransform parent;
    readonly TMP_Text template;
    readonly int rows;
    int count;

    public SettingRows(RectTransform parent, TMP_Text template, int rows)
    {
        this.parent = parent;
        this.template = template;
        this.rows = rows;
    }

    public void Switch(string icon, string name, string note, Func<bool> isOn, Action<bool> set)
    {
        RectTransform row = Row(icon, name, note, 136f, out _);
        RectTransform track = UIKit.Rect(row, "Switch", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
        track.sizeDelta = new Vector2(92f, 46f);
        track.anchoredPosition = new Vector2(-70f, 0f);
        Image back = UIStyle.AddPanel(track.gameObject, UIStyle.Track);
        back.raycastTarget = false;
        back.pixelsPerUnitMultiplier = 1.6f;
        RectTransform knob = UIKit.Rect(track, "Knob", Vector2.zero, Vector2.one);
        Image face = UIStyle.AddPanel(knob.gameObject, UIStyle.Bone);
        face.raycastTarget = false;
        face.pixelsPerUnitMultiplier = 2f;

        System.Action show = () =>
        {
            bool on = isOn();
            back.color = on ? UIStyle.Toxic : UIStyle.Track;
            face.color = on ? UIStyle.Ink : UIStyle.Steel;
            UIKit.Stretch(knob, new Vector2(on ? 0.5f : 0f, 0f), new Vector2(on ? 1f : 0.5f, 1f));
            knob.offsetMin = new Vector2(5f, 5f);
            knob.offsetMax = new Vector2(-5f, -5f);
        };
        Tap(row, () =>
        {
            set(!isOn());
            show();
        });
        show();
    }

    // the action gets a way to change the row's note, for "Looking..." and "Tap again"
    public void Action(string icon, string name, string note, string button, Color accent, Action<Action<string>> act)
    {
        RectTransform row = Row(icon, name, note, 190f, out TMP_Text detail);
        Button end = UIStyle.NewButton(row, template, button, accent, 24f, () =>
        {
            GameAudio.Play(GameAudio.Pickup, 0.5f, 0.9f);
            act(text => { if (detail != null) detail.text = text; });
        });
        RectTransform rect = (RectTransform)end.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
        rect.sizeDelta = new Vector2(150f, 62f);
        rect.anchoredPosition = new Vector2(-24f, 0f);
    }

    // end is the room kept free on the right, in canvas units
    RectTransform Row(string icon, string name, string note, float end, out TMP_Text detail)
    {
        RectTransform row = UIKit.Card(parent, name, Vector2.zero, Vector2.one, UIStyle.PanelLight, UIStyle.Line);
        UIKit.PlaceInGrid(row, count++, Columns, rows, 1f, 14f);
        UIKit.Picture(row, UIStyle.Icon(icon), new Vector2(0.03f, 0.24f), new Vector2(0.12f, 0.76f), UIStyle.Gold);
        TMP_Text title = UIKit.Heading(row, template, name, 32f, TextAlignmentOptions.BottomLeft, new Vector2(0.15f, 0.47f), new Vector2(1f, 0.92f));
        title.rectTransform.offsetMax = new Vector2(-end, 0f);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(title, 20f);
        detail = UIKit.Text(row, template, note, 25f, TextAlignmentOptions.TopLeft, new Vector2(0.15f, 0.1f), new Vector2(1f, 0.45f));
        detail.rectTransform.offsetMax = new Vector2(-end, 0f);
        detail.color = UIStyle.Dim;
        detail.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(detail, 15f);
        return row;
    }

    static void Tap(RectTransform row, Action act)
    {
        Image face = row.GetComponent<Image>();
        face.raycastTarget = true;
        Button button = row.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.onClick.AddListener(() =>
        {
            GameAudio.Play(GameAudio.Pickup, 0.5f, 0.9f);
            act();
        });
        row.gameObject.AddComponent<UIPress>();
    }
}
