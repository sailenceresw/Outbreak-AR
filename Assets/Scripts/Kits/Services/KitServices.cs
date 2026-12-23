using System;

// What the game needs from the phone's notifications and from a crash and play report service, and nothing about
// which ones they are. Like the money kits, the adapters beside this folder sign themselves in when their packages
// are installed; without them both stay null and the game hides what would need them.
public interface IReminders
{
    // the phone asks the player; true when they agreed
    void Ask(Action<bool> answered);
    // one message, replacing any still waiting
    void Schedule(string title, string text, DateTime when);
    void Clear();
}

public interface IReports
{
    // only ever called once the player has said yes; false stops it again
    void Allow(bool allowed);
    // details: a name and its value, then the next name and its value
    void Event(string name, object[] details);
}

public static class KitServices
{
    public static IReminders Reminders;
    public static IReports Reports;
}
