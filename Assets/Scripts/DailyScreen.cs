using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Opens over the home screen on the first visit of a day: one of Mira's old voicemails, the week's seven gifts with
// today's to take (or to double, for an ad) and a switch for a reminder. Built at runtime.
public class DailyScreen : MonoBehaviour
{
    // nobody is asked about reminders before they know whether they like the game
    const int RemindFromLevel = 2;

    TMP_Text template;
    Action<int> onXP;
    Action onClosed;
    bool taken;
    Button takeButton, doubleButton;
    // where the buttons start: further right when the reminder is there
    float buttonsFrom, buttonsTo;

    // nothing on a player's very first day until the first fight has been taught
    public static bool Due => TutorialCoach.Done && DailyGift.Ready(DateTime.Now);

    public static DailyScreen Show(Canvas canvas, TMP_Text template, Action<int> onXP, Action onClosed)
    {
        RectTransform rect = UIKit.Screen(canvas, "Daily");
        DailyScreen screen = rect.gameObject.AddComponent<DailyScreen>();
        screen.template = template;
        screen.onXP = onXP;
        screen.onClosed = onClosed;
        screen.Build(rect);
        return screen;
    }

    void Update()
    {
        if (PauseMenu.BackPressed()) Close();
        // the first ad of the day is often still loading as this opens
        else if (!doubleButton.gameObject.activeSelf && DoubleReady) PlaceButtons();
    }

    static bool DoubleReady => Earning.RewardReady && DailyGift.WorthDoubling;

    void PlaceButtons()
    {
        bool offer = DoubleReady;
        float middle = Mathf.Lerp(buttonsFrom, buttonsTo, 0.5f);
        doubleButton.gameObject.SetActive(offer);
        UIKit.Stretch((RectTransform)takeButton.transform, new Vector2(buttonsFrom, 0f), new Vector2(offer ? middle - 0.008f : buttonsTo, 0.165f));
        UIKit.Stretch((RectTransform)doubleButton.transform, new Vector2(middle + 0.008f, 0f), new Vector2(buttonsTo, 0.165f));
    }

    void Build(RectTransform root)
    {
        int day = DailyGift.Taken;
        RectTransform body = UIKit.Header(root, template, "WELCOME BACK", Close, out TMP_Text status);
        status.text = "Voicemail " + Voicemails.Number(day) + " of " + Voicemails.All.Length;
        if (DailyGift.WelcomeBack(DateTime.Now))
            status.text = DailyGift.DaysAway(DateTime.Now) + " days away: +" + DailyGift.BackSupply + " SP and an " + Inventory.Get(DailyGift.BackItem).name;

        RectTransform mail = UIKit.Card(body, "Voicemail", new Vector2(0f, 0.52f), Vector2.one, UIStyle.PanelLight, UIStyle.Line);
        UIStyle.AddTick(mail, UIStyle.Blood);
        TMP_Text from = UIKit.Text(mail, template, "MIRA   <color=#B0A99D>before the outbreak, never played</color>", 26f, TextAlignmentOptions.MidlineLeft, new Vector2(0.04f, 0.74f), new Vector2(0.96f, 0.92f));
        from.color = UIStyle.Gold;
        UIKit.AutoSize(from, 16f);
        TMP_Text words = UIKit.Text(mail, template, "\"" + Voicemails.For(day) + "\"", 44f, TextAlignmentOptions.MidlineLeft, new Vector2(0.04f, 0.1f), new Vector2(0.96f, 0.72f));
        UIKit.AutoSize(words, 22f);

        RectTransform week = UIKit.Rect(body, "Week", new Vector2(0f, 0.2f), new Vector2(1f, 0.49f));
        for (int i = 0; i < DailyGift.Days; i++) BuildDay(week, i, day % DailyGift.Days);

        takeButton = UIStyle.NewButton(body, template, "TAKE IT", UIStyle.Gold, 38f, () => Take(false));
        UIStyle.Primary(takeButton, UIStyle.Gold);
        doubleButton = UIStyle.NewButton(body, template, Earning.RewardLabel("TAKE DOUBLE"), UIStyle.Toxic, 34f, () => Earning.Reward(() => Take(true), "daily_gift"));
        UIStyle.Primary(doubleButton, UIStyle.Toxic);
        bool remind = Reminder.Possible && GameProgress.UnlockedLevel >= RemindFromLevel;
        buttonsFrom = remind ? 0.36f : 0.2f;
        buttonsTo = remind ? 1f : 0.8f;
        PlaceButtons();
        if (!remind) return;
        TMP_Text label = null;
        Button reminder = UIStyle.NewButton(body, template, ReminderLabel, UIStyle.Steel, 25f, () => Reminder.Set(!Reminder.On, () =>
        {
            if (label != null) label.text = ReminderLabel;
        }));
        label = reminder.GetComponentInChildren<TMP_Text>();
        UIKit.Stretch((RectTransform)reminder.transform, Vector2.zero, new Vector2(0.34f, 0.165f));
    }

    static string ReminderLabel => Reminder.On ? "REMINDER ON\n<size=75%>One a day. Tap to stop</size>" : "REMIND ME TOMORROW\n<size=75%>One message a day</size>";

    void BuildDay(RectTransform week, int index, int today)
    {
        Gift gift = DailyGift.Week[index];
        bool isToday = index == today, gone = index < today;
        RectTransform card = UIKit.Card(week, "Day " + (index + 1), Vector2.zero, Vector2.one,
            isToday ? new Color(0.17f, 0.125f, 0.06f, 0.97f) : UIStyle.PanelLight, isToday ? UIStyle.Gold : UIStyle.Line);
        UIKit.PlaceInGrid(card, index, DailyGift.Days, 1, 1f, 12f);
        TMP_Text day = UIKit.Heading(card, template, gone ? "TAKEN" : isToday ? "TODAY" : "DAY " + (index + 1), 24f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.76f), new Vector2(0.96f, 0.96f));
        day.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(day, 14f);
        day.color = isToday ? UIStyle.Gold : UIStyle.Dim;
        UIKit.Picture(card, UIStyle.Icon(gift.icon), new Vector2(0.15f, 0.3f), new Vector2(0.85f, 0.76f), gone ? UIStyle.Track : isToday ? UIStyle.Gold : UIStyle.Bone);
        TMP_Text what = UIKit.Text(card, template, gift.label, 24f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.06f), new Vector2(0.96f, 0.28f));
        what.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.AutoSize(what, 13f);
        if (gone) what.color = UIStyle.Dim;
    }

    void Take(bool twice)
    {
        // an ad can outlive the screen it was opened from
        if (taken || this == null) return;
        taken = true;
        if (DailyGift.Take(DateTime.Now, out Gift gift, twice))
        {
            GameAudio.Play(GameAudio.PowerUp, 0.8f);
            if (gift.xp > 0) onXP?.Invoke(gift.xp);
        }
        Close();
    }

    void Close()
    {
        GameAudio.Play(GameAudio.DryFire, 0.6f, 1.2f);
        Action closed = onClosed;
        onClosed = null;
        Destroy(gameObject);
        closed?.Invoke();
    }
}
