using System;
using UnityEngine;

// One message a day, and only for players who asked for it: a voicemail is waiting,
// or the week's event is starting or ending. It is set for tomorrow each
// time the game opens, so someone who stops playing hears from it once and then never again.
public static class Reminder
{
    const string Key = "Reminder_On";
    // early evening, when people are home with a floor to play on
    const int Hour = 18, Minute = 30;

    public static bool Possible => KitServices.Reminders != null;
    public static bool On => PlayerPrefs.GetInt(Key, 0) == 1;

    public static void Set(bool on, Action done)
    {
        if (!Possible) return;
        if (!on)
        {
            Save(false);
            KitServices.Reminders.Clear();
            done();
            return;
        }
        KitServices.Reminders.Ask(agreed =>
        {
            Save(agreed);
            Renew();
            done();
        });
    }

    static void Save(bool on)
    {
        PlayerPrefs.SetInt(Key, on ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void Renew()
    {
        if (!Possible || !On) return;
        DateTime when = DateTime.Today.AddDays(1).AddHours(Hour).AddMinutes(Minute);
        // still one message: the event's on the days it starts or ends, Mira's on the others
        if (WeeklyEvents.Message(when, out string title, out string text)) KitServices.Reminders.Schedule(title, text, when);
        else KitServices.Reminders.Schedule("1 new voicemail", "From Mira, before it all started.", when);
    }
}
