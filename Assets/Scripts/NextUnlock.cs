// The next thing playing on will unlock: a gun the shop holds back, or a survivor level's reward.
public static class NextUnlock
{
    public static string Line()
    {
        int level = PlayerProfile.Level;
        int at = PlayerProfile.NextRewardLevel(level);
        string what = at > 0 ? PlayerProfile.RewardFor(at) : null;
        foreach (WeaponDefinition weapon in Arsenal.All)
        {
            if (weapon.requiredLevel <= level || Arsenal.Owns(weapon.id) || at > 0 && weapon.requiredLevel > at) continue;
            at = weapon.requiredLevel;
            what = weapon.name;
        }
        return what == null ? string.Empty : "Next unlock: " + what + "  (" + PlayerProfile.XPUntil(at).ToString("N0") + " XP to level " + at + ")";
    }
}
