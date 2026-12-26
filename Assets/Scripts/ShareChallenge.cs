using System;
using System.Text;
using UnityEngine;

// After a run, the player can send a friend a challenge: their score, how far they got and a short
// code. The code packs the score, the level or wave and the mode, with a checksum, so a later
// "enter a challenge code" screen can turn it back into a target to beat.
// Android opens the system share sheet (WhatsApp, Instagram, Messages...). Other platforms copy
// the message to the clipboard.
public static class ShareChallenge
{
    // where a friend gets the game; swap for the Play Store / App Store page once it's listed
    public const string GameLink = "https://github.com/sailenceresw/Outbreak-AR";

    public enum Mode { Campaign = 0, Endless = 1 }

    // no 0/O or 1/I, so a code read out loud or typed from a screenshot can't be misread
    const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    const int MaxScore = (1 << 22) - 1;   // about 4.2 million
    const int MaxStage = (1 << 7) - 1;    // level or wave up to 127

    public struct Challenge
    {
        public Mode mode;
        public int stage;
        public int score;
    }

    // e.g. "OAR-7KQ2M9XD"
    public static string Encode(Mode mode, int stage, int score)
    {
        uint packed = (uint)Mathf.Clamp(score, 0, MaxScore)
            | (uint)Mathf.Clamp(stage, 0, MaxStage) << 22
            | (uint)mode << 29;
        uint check = Checksum(packed);
        // 32 bits of data and 8 of checksum make 40 bits, exactly 8 characters of 5 bits
        ulong all = ((ulong)packed << 8) | check;
        var code = new StringBuilder("OAR-");
        for (int i = 7; i >= 0; i--) code.Append(Alphabet[(int)((all >> (i * 5)) & 31)]);
        return code.ToString();
    }

    // false for a mistyped or made-up code
    public static bool TryDecode(string code, out Challenge challenge)
    {
        challenge = default(Challenge);
        if (string.IsNullOrEmpty(code)) return false;
        string body = code.Trim().ToUpperInvariant().Replace(" ", string.Empty);
        if (body.StartsWith("OAR-")) body = body.Substring(4);
        if (body.Length != 8) return false;

        ulong all = 0;
        foreach (char c in body)
        {
            int value = Alphabet.IndexOf(c);
            if (value < 0) return false;
            all = (all << 5) | (uint)value;
        }
        uint packed = (uint)(all >> 8);
        if ((uint)(all & 0xFF) != Checksum(packed)) return false;

        int mode = (int)(packed >> 29);
        if (mode > (int)Mode.Endless) return false;
        challenge.mode = (Mode)mode;
        challenge.stage = (int)((packed >> 22) & MaxStage);
        challenge.score = (int)(packed & MaxScore);
        return true;
    }

    // The code with who turned on the end, so a friend can meet them: "OAR-7KQ2M9XD-Manish".
    // A player who never chose a name sends the plain code.
    public static string EncodeFallen(Mode mode, int stage, int score, string name)
    {
        string code = Encode(mode, stage, score);
        return HasName(name) ? code + "-" + name.Trim().Replace(' ', '_') : code;
    }

    // Finds a code in whatever the friend typed or pasted, the whole message included.
    public static bool TryReadFallen(string text, out Fallen fallen)
    {
        fallen = default(Fallen);
        if (string.IsNullOrEmpty(text)) return false;

        string code = text, name = string.Empty;
        int start = text.IndexOf("OAR-", StringComparison.OrdinalIgnoreCase);
        if (start >= 0 && text.Length >= start + CodeLength)
        {
            code = text.Substring(start, CodeLength);
            int end = start + CodeLength;
            if (end < text.Length && text[end] == '-')
            {
                int stop = ++end;
                while (stop < text.Length && !char.IsWhiteSpace(text[stop])) stop++;
                name = text.Substring(end, stop - end);
            }
        }
        if (!TryDecode(code, out Challenge challenge)) return false;

        // it goes on screen, so it's held to the same rules as the player's own
        name = name.Replace("<", string.Empty).Replace(">", string.Empty).Replace('_', ' ').Trim();
        if (name.Length > PlayerProfile.MaxNameLength) name = name.Substring(0, PlayerProfile.MaxNameLength);
        fallen.name = name.Length > 0 ? name : "Your friend";
        fallen.level = Mathf.Max(challenge.stage, 1);
        return true;
    }

    // "OAR-" and eight characters
    const int CodeLength = 12;

    static bool HasName(string name) => !string.IsNullOrEmpty(name) && name != "Survivor";

    static uint Checksum(uint value)
    {
        // FNV-1a over the four bytes, folded to 8 bits
        uint hash = 2166136261;
        for (int i = 0; i < 4; i++)
        {
            hash ^= (value >> (i * 8)) & 0xFF;
            hash *= 16777619;
        }
        return (hash ^ (hash >> 8) ^ (hash >> 16) ^ (hash >> 24)) & 0xFF;
    }

    public static string Message(Mode mode, int stage, int score, int kills, bool won, bool turned = false)
    {
        string name = PlayerProfile.Name;
        // the profile's default name reads oddly in a message, so fall back to "I"
        string who = HasName(name) ? name : "I";
        if (turned)
        {
            return who + " got bitten on level " + stage + " of Outbreak AR and turned. Now that zombie is looking for you. " +
                "In the game, open PROFILE, then FRIEND'S CODE, and put them to rest: " + EncodeFallen(mode, stage, score, name) + "\n" + GameLink;
        }
        string feat = mode == Mode.Endless
            ? who + " survived to wave " + stage + " in Outbreak AR"
            : won
                ? who + " beat the outbreak in Outbreak AR"
                : who + " made it to level " + stage + " in Outbreak AR";
        return feat + ": " + score.ToString("N0") + " points, " + kills + " zombies down, fought in a real room. " +
            "Think you can beat it? Challenge code " + Encode(mode, stage, score) + "\n" + GameLink;
    }

    // for the week's event, which everybody has at the same time
    public static string EventMessage(string fight, int score, int kills)
    {
        string who = HasName(PlayerProfile.Name) ? PlayerProfile.Name : "I";
        return who + " survived " + fight + " in Outbreak AR: " + score.ToString("N0") + " points, " + kills + " zombies down, fought in a real room. " +
            "It's this week's event. Can you beat that before Sunday night?\n" + GameLink;
    }

    // true when the system share sheet opened; false when the text went to the clipboard instead
    public static bool Send(string message)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var intentClass = new AndroidJavaClass("android.content.Intent"))
            using (var intent = new AndroidJavaObject("android.content.Intent"))
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND")).Dispose();
                intent.Call<AndroidJavaObject>("setType", "text/plain").Dispose();
                intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), message).Dispose();
                using (var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, "Challenge a friend"))
                {
                    activity.Call("startActivity", chooser);
                }
            }
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("ShareChallenge: share sheet failed, copying instead: " + e.Message);
        }
#endif
        GUIUtility.systemCopyBuffer = message;
        return false;
    }
}
