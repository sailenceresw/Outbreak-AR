using UnityEngine;

// Someone who turned and is still walking around: the player's own last self, or a friend's from their code.
// Each waits here until it has been met and put down in a fight.
public struct Fallen
{
    public string name;
    // the level they fell on, counted from 1
    public int level;
    // they attacked someone at the end; it made them stronger
    public bool gaveIn;
}

public static class FallenSelf
{
    const string OwnKey = "Fallen_Own", FriendKey = "Fallen_Friend";

    public static void SaveOwn(Fallen fallen) => Save(OwnKey, fallen);
    public static void SaveFriend(Fallen fallen) => Save(FriendKey, fallen);
    public static bool TryOwn(out Fallen fallen) => TryLoad(OwnKey, out fallen);
    public static bool TryFriend(out Fallen fallen) => TryLoad(FriendKey, out fallen);
    public static void ClearOwn() => Clear(OwnKey);
    public static void ClearFriend() => Clear(FriendKey);

    static void Save(string key, Fallen fallen)
    {
        // the name goes last, so a "|" in it does no harm
        PlayerPrefs.SetString(key, fallen.level + "|" + (fallen.gaveIn ? "1" : "0") + "|" + fallen.name);
        PlayerPrefs.Save();
    }

    static bool TryLoad(string key, out Fallen fallen)
    {
        fallen = default(Fallen);
        string[] parts = PlayerPrefs.GetString(key, string.Empty).Split(new[] { '|' }, 3);
        if (parts.Length < 3 || !int.TryParse(parts[0], out int level)) return false;
        fallen.level = level;
        fallen.gaveIn = parts[1] == "1";
        fallen.name = parts[2];
        return true;
    }

    static void Clear(string key)
    {
        PlayerPrefs.SetString(key, string.Empty);
        PlayerPrefs.Save();
    }
}
