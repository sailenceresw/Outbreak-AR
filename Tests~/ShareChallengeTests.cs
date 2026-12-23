// Challenge codes have to survive being typed in by a friend, and reject typos.
public static class ShareChallengeTests
{
    public static void TestCodeRoundTrips()
    {
        foreach (var mode in new[] { ShareChallenge.Mode.Campaign, ShareChallenge.Mode.Endless })
        foreach (int stage in new[] { 0, 1, 23, 127 })
        foreach (int score in new[] { 0, 1, 15750, 4194303 })
        {
            string code = ShareChallenge.Encode(mode, stage, score);
            Assert.True(ShareChallenge.TryDecode(code, out ShareChallenge.Challenge c), "valid code rejected: " + code);
            Assert.Equal(mode, c.mode, code + " mode");
            Assert.Equal(stage, c.stage, code + " stage");
            Assert.Equal(score, c.score, code + " score");
        }
    }

    public static void TestCodeIsReadable()
    {
        string code = ShareChallenge.Encode(ShareChallenge.Mode.Endless, 23, 15750);
        Assert.True(code.StartsWith("OAR-") && code.Length == 12, "code shape: " + code);
        foreach (char c in "01IO")
            Assert.True(code.Substring(4).IndexOf(c) < 0, "code uses the easily misread character " + c);
    }

    public static void TestTypedVariantsStillWork()
    {
        string code = ShareChallenge.Encode(ShareChallenge.Mode.Campaign, 5, 1200);
        string typed = " " + code.Substring(4).ToLowerInvariant().Insert(4, " ") + " ";
        Assert.True(ShareChallenge.TryDecode(typed, out _), "lower case, spaces and no prefix should still decode: " + typed);
    }

    public static void TestTyposAreRejected()
    {
        string code = ShareChallenge.Encode(ShareChallenge.Mode.Campaign, 5, 1200);
        int rejected = 0, total = 0;
        const string alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        for (int i = 4; i < code.Length; i++)
        foreach (char swap in alphabet)
        {
            if (swap == code[i]) continue;
            total++;
            string typo = code.Substring(0, i) + swap + code.Substring(i + 1);
            if (!ShareChallenge.TryDecode(typo, out _)) rejected++;
        }
        // an 8-bit checksum lets about 1 in 256 random typos through
        Assert.True(rejected >= total * 0.97, "only " + rejected + " of " + total + " single-character typos rejected");
        Assert.True(!ShareChallenge.TryDecode("", out _) && !ShareChallenge.TryDecode("OAR-123", out _), "short codes rejected");
    }

    public static void TestScoreIsCappedNotWrapped()
    {
        string code = ShareChallenge.Encode(ShareChallenge.Mode.Campaign, 999, int.MaxValue);
        ShareChallenge.TryDecode(code, out ShareChallenge.Challenge c);
        Assert.Equal(127, c.stage, "stage caps at 127");
        Assert.Equal(4194303, c.score, "score caps at the 22-bit maximum");
    }
}

// ShareChallenge reads the player's name for the message
public static class PlayerProfile
{
    public static string Name = "Survivor";
    public const int MaxNameLength = 16;
    // the shop's level check and purse, so Arsenal compiles
    public static int Level = 1;
    public static bool Spend(int amount)
    {
        if (amount > SupplyPoints) return false;
        SupplyPoints -= amount;
        return true;
    }
    public static int SupplyPoints;
    public static void AddSupply(int amount) => SupplyPoints += amount;
    public static string DateKey(System.DateTime date) => date.ToString("yyyyMMdd");
}
