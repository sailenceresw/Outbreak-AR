using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// This week's event: what's different about it, the three fights to choose from, and what the marks from them bring.
// Built at runtime.
public class EventScreen : MonoBehaviour
{
    const float Split = 0.4f, TrackTop = 0.36f;

    TMP_Text template;
    Action<int> onFight;

    // onFight: the stage picked, counted from 1
    public static EventScreen Show(Canvas canvas, TMP_Text template, Action<int> onFight)
    {
        RectTransform rect = UIKit.Screen(canvas, "Event");
        EventScreen screen = rect.gameObject.AddComponent<EventScreen>();
        screen.template = template;
        screen.onFight = onFight;
        screen.Build(rect);
        return screen;
    }

    void Update()
    {
        if (PauseMenu.BackPressed()) Close();
    }

    void Build(RectTransform root)
    {
        DateTime now = DateTime.Now;
        WeeklyEvent of = WeeklyEvents.On(now);
        RectTransform body = UIKit.Header(root, template, of.name.ToUpper(), Close, out TMP_Text status);
        status.text = WeeklyEvents.TimeLeft(now);

        RectTransform about = UIKit.Card(body, "About", new Vector2(0f, TrackTop + 0.03f), new Vector2(Split, 1f), UIStyle.PanelLight, UIStyle.Line);
        UIStyle.AddTick(about, UIStyle.Blood);
        TMP_Text line = UIKit.Heading(about, template, of.line, 42f, TextAlignmentOptions.TopLeft, new Vector2(0.07f, 0.66f), new Vector2(0.95f, 0.92f));
        UIKit.AutoSize(line, 24f);
        TMP_Text story = UIKit.Text(about, template, of.story, 30f, TextAlignmentOptions.TopLeft, new Vector2(0.07f, 0.24f), new Vector2(0.95f, 0.64f));
        UIKit.AutoSize(story, 18f);
        TMP_Text back = UIKit.Text(about, template, "Comes round again on " + WeeklyEvents.Date(WeeklyEvents.Returns(now)), 24f, TextAlignmentOptions.BottomLeft, new Vector2(0.07f, 0.06f), new Vector2(0.95f, 0.2f));
        back.color = UIStyle.Dim;
        UIKit.AutoSize(back, 15f);

        RectTransform fights = UIKit.Rect(body, "Fights", new Vector2(Split + 0.02f, TrackTop + 0.03f), Vector2.one);
        for (int stage = 1; stage <= WeeklyEvents.Stages; stage++) BuildStage(fights, now, stage);
        BuildTrack(body, now, of);
    }

    void BuildStage(RectTransform fights, DateTime now, int stage)
    {
        bool open = WeeklyEvents.StageOpen(now, stage);
        RectTransform card = UIKit.Card(fights, "Stage " + stage, Vector2.zero, Vector2.one, UIStyle.PanelLight, open ? UIStyle.Gold : UIStyle.Line);
        UIKit.PlaceInGrid(card, stage - 1, 1, WeeklyEvents.Stages);
        TMP_Text name = UIKit.Heading(card, template, WeeklyEvents.StageName(stage).ToUpper(), 36f, TextAlignmentOptions.BottomLeft, new Vector2(0.04f, 0.48f), new Vector2(0.68f, 0.92f));
        name.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(name, 20f);
        if (!open) name.color = UIStyle.Dim;

        string marks = stage == 1 ? "1 mark" : stage + " marks";
        string note = !open ? "Clear " + WeeklyEvents.StageName(stage - 1) + " first"
            : marks + " a win" + (WeeklyEvents.BonusReady(now) ? "  <color=#FFB540>+" + WeeklyEvents.DailyBonus + " for today's first</color>" : string.Empty);
        TMP_Text detail = UIKit.Text(card, template, note, 26f, TextAlignmentOptions.TopLeft, new Vector2(0.04f, 0.1f), new Vector2(0.68f, 0.46f));
        detail.color = UIStyle.Dim;
        UIKit.AutoSize(detail, 15f);

        int picked = stage;
        Button fight = UIStyle.NewButton(card, template, !open ? "LOCKED" : WeeklyEvents.StageCleared(now, stage) ? "AGAIN" : "FIGHT", open ? UIStyle.Blood : UIStyle.Steel, 32f, () =>
        {
            GameAudio.Play(GameAudio.Pickup, 0.5f, 0.9f);
            onFight?.Invoke(picked);
        });
        if (open) UIStyle.Primary(fight, UIStyle.Blood);
        fight.interactable = open;
        UIKit.Stretch((RectTransform)fight.transform, new Vector2(0.71f, 0.16f), new Vector2(0.97f, 0.84f));
        UIKit.AutoSize(fight.GetComponentInChildren<TMP_Text>(), 16f);
    }

    void BuildTrack(RectTransform body, DateTime now, WeeklyEvent of)
    {
        int have = WeeklyEvents.Marks(now);
        RectTransform track = UIKit.Rect(body, "Track", Vector2.zero, new Vector2(1f, TrackTop));
        TMP_Text count = UIKit.Text(track, template, Mathf.Min(have, WeeklyEvents.LastMark) + " / " + WeeklyEvents.LastMark + " marks   <color=#B0A99D>Prizes are handed over the moment you reach them</color>",
            26f, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 0.84f), Vector2.one);
        UIKit.AutoSize(count, 16f);

        RectTransform row = UIKit.Rect(track, "Prizes", Vector2.zero, new Vector2(1f, 0.8f));
        for (int i = 0; i < WeeklyEvents.Track.Length; i++)
        {
            EventPrize prize = WeeklyEvents.Track[i];
            bool reached = have >= prize.marks;
            RectTransform card = UIKit.Card(row, "Prize " + prize.marks, Vector2.zero, Vector2.one, UIStyle.PanelLight, reached ? UIStyle.Toxic : UIStyle.Line);
            UIKit.PlaceInGrid(card, i, WeeklyEvents.Track.Length, 1, 1f, 12f);
            Vector2 pictureMin = new Vector2(0.2f, 0.46f), pictureMax = new Vector2(0.8f, 0.94f);
            if (prize.isFinish)
            {
                Color swatch = GunFinish.Get(of.finish).swatch;
                RectTransform stage = UIKit.Stage(card, pictureMin, pictureMax, swatch, reached ? 0.3f : 1f);
                UIKit.Picture(stage, Resources.Load<Sprite>("WeaponIcons/Revolver"), new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), Color.Lerp(swatch, Color.white, 0.35f));
            }
            else UIKit.Picture(card, UIStyle.Icon(prize.isItem ? prize.item.ToString() : "Cache"), pictureMin, pictureMax, reached ? UIStyle.Track : UIStyle.Gold);
            TMP_Text what = UIKit.Text(card, template, WeeklyEvents.Label(prize, of), 24f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.23f), new Vector2(0.96f, 0.45f));
            UIKit.AutoSize(what, 13f);
            TMP_Text at = UIKit.Text(card, template, reached ? "Yours" : prize.marks + " marks", 21f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.22f));
            at.color = reached ? UIStyle.Toxic : UIStyle.Dim;
            UIKit.AutoSize(at, 13f);
        }
    }

    void Close()
    {
        GameAudio.Play(GameAudio.DryFire, 0.6f, 1.2f);
        Destroy(gameObject);
    }
}
