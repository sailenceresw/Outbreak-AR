// Being bitten, seeing through the zombie's eyes, and meeting whoever turned.
public static class InfectionTests
{
    public static void TestTheBiteGivesAMinute()
    {
        var clock = new InfectionClock();
        Assert.True(!clock.Tick(100f), "nothing runs before a bite");
        clock.Bite();
        int turned = 0;
        float time = 0f;
        for (int i = 0; i < 5000; i++)
        {
            if (clock.Running) time += 1f / 60f;
            if (clock.Tick(1f / 60f)) turned++;
        }
        Assert.Equal(1, turned, "you turn exactly once");
        Assert.True(time > 59.5f && time < 60.5f, "after a minute, not " + time);
    }

    public static void TestTheAntidoteStopsIt()
    {
        var clock = new InfectionClock();
        clock.Bite();
        clock.Tick(59f);
        Assert.True(clock.Progress > 0.95f, "nearly gone");
        clock.Stop();
        Assert.True(!clock.Tick(10f) && clock.Progress == 0f, "cured means cured");
    }

    // how long the player lasts with this many taps a second; 99 when they last the whole scene
    static float Lasts(float tapsPerSecond, float scene, float closeness)
    {
        var hunger = new Hunger();
        float owed = 0f;
        for (float time = 0f; time < scene; time += 1f / 60f)
        {
            hunger.Tick(1f / 60f, time / scene, closeness);
            owed += tapsPerSecond / 60f;
            if (owed >= 1f) { hunger.HoldOn(); owed -= 1f; }
            if (hunger.Full) return time;
        }
        return 99f;
    }

    public static void TestDoingNothingEndsInAnAttack()
    {
        float quick = Lasts(0f, 21f, 0f);
        Assert.True(quick > 3f && quick < 12f, "hunger wins in a few seconds, not " + quick);
    }

    public static void TestHoldingOnIsWithinAnyonesReach()
    {
        Assert.Equal(99f, Lasts(4f, 21f, 0f), "four taps a second hold it back from where you stand");
        Assert.Equal(99f, Lasts(5f, 21f, 1f), "and five even right in front of them");
        Assert.True(Lasts(1f, 21f, 0f) < 99f, "one lazy tap a second does not");
    }

    public static void TestGivingInCannotBeTakenBack()
    {
        var hunger = new Hunger();
        hunger.GiveIn();
        hunger.HoldOn();
        Assert.True(hunger.Full, "too late");
    }

    public static void TestTheFallenAreRemembered()
    {
        FallenSelf.ClearOwn();
        FallenSelf.ClearFriend();
        Assert.True(!FallenSelf.TryOwn(out _) && !FallenSelf.TryFriend(out _), "nobody to begin with");
        FallenSelf.SaveOwn(new Fallen { name = "A|B", level = 7, gaveIn = true });
        Assert.True(FallenSelf.TryOwn(out Fallen own) && !FallenSelf.TryFriend(out _), "own and friend are kept apart");
        Assert.True(own.name == "A|B" && own.level == 7 && own.gaveIn, "all of it comes back: " + own.name);
        FallenSelf.ClearOwn();
        Assert.True(!FallenSelf.TryOwn(out _), "laid to rest");
    }

    public static void TestAFriendsZombieTravelsInTheMessage()
    {
        PlayerProfile.Name = "Ram Thapa";
        string message = ShareChallenge.Message(ShareChallenge.Mode.Campaign, 5, 1200, 9, false, true);
        PlayerProfile.Name = "Survivor";
        Assert.True(ShareChallenge.TryReadFallen(message, out Fallen friend), "the whole message can be pasted");
        Assert.Equal("Ram Thapa", friend.name, "with the name");
        Assert.Equal(5, friend.level, "and the level");
    }

    public static void TestPlainAndBrokenCodes()
    {
        string code = ShareChallenge.Encode(ShareChallenge.Mode.Campaign, 5, 1200);
        Assert.True(ShareChallenge.TryReadFallen(code.ToLowerInvariant(), out Fallen friend) && friend.name == "Your friend", "no name still works");
        Assert.True(ShareChallenge.TryReadFallen(code.Substring(4), out _), "so does leaving out OAR");
        Assert.True(ShareChallenge.TryReadFallen(code + "-<b>AVeryVeryLongNameIndeed", out friend) && friend.name.Length <= 16 && friend.name.IndexOf('<') < 0, "names are cleaned");
        foreach (string bad in new[] { null, "", "hello", "OAR-", "OAR-22222223-Ram" })
            Assert.True(!ShareChallenge.TryReadFallen(bad, out _), "not a code: " + bad);
    }
}
