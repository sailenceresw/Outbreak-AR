// Surviving the first night: what gives a person away, and what always works.
public static class StalkerTests
{
    const float Frame = 1f / 60f;

    static Senses Person(float distance, float speed, bool facing = true, bool crouched = false, bool covered = false)
    {
        return new Senses { distance = distance, speed = speed, facing = facing, crouched = crouched, covered = covered };
    }

    // seconds until it hunts, or 999
    static float UntilHunted(Senses senses, float limit = 60f)
    {
        var mind = new StalkerMind();
        for (float time = 0f; time < limit; time += Frame)
        {
            mind.Tick(Frame, senses);
            if (mind.Mood == Mood.Hunt) return time;
        }
        return 999f;
    }

    public static void TestHoldingStillAlwaysWorks()
    {
        foreach (float distance in new[] { 1.2f, 2f, 3.5f })
            Assert.Equal(999f, UntilHunted(Person(distance, 0.04f, true, true)), "low and still, " + distance + " m away, in plain sight");
        Assert.Equal(999f, UntilHunted(Person(1.2f, 0.04f, false)), "standing still behind it");
    }

    public static void TestMovingGivesYouAway()
    {
        float walk = UntilHunted(Person(2f, 0.8f)), creep = UntilHunted(Person(2f, 0.25f, false, true));
        Assert.True(walk < 3f, "walking about in front of it: " + walk);
        Assert.True(creep > walk * 3f, "creeping low behind it buys time: " + creep);
        Assert.True(UntilHunted(Person(1.5f, 0.5f)) < UntilHunted(Person(3.5f, 0.5f)), "nearer is worse");
    }

    static StalkerMind Hunting()
    {
        var mind = new StalkerMind();
        while (mind.Mood != Mood.Hunt) mind.Tick(Frame, Person(2f, 1f));
        return mind;
    }

    public static void TestAHuntCanBeEscaped()
    {
        var mind = Hunting();
        for (float time = 0f; time < 4f && mind.Mood == Mood.Hunt; time += Frame) mind.Tick(Frame, Person(2f, 0.05f, true, true));
        Assert.Equal(Mood.Search, mind.Mood, "get low and hold still, and it loses you");

        mind = Hunting();
        for (float time = 0f; time < 4f; time += Frame) mind.Tick(Frame, Person(2f, 0.6f));
        Assert.Equal(Mood.Hunt, mind.Mood, "running about doesn't shake it off");
    }

    static Mood Reached(StalkerMind mind, float speed)
    {
        mind.Tick(Frame, Person(0.8f, speed));
        Assert.Equal(Mood.Relief, mind.Mood, "it stops when it reaches you");
        for (float time = 0f; time < StalkerMind.ReliefSeconds + 0.1f; time += Frame) mind.Tick(Frame, Person(0.8f, speed));
        return mind.Mood;
    }

    public static void TestTheTwoSeconds()
    {
        Assert.Equal(Mood.Attack, Reached(Hunting(), 0.5f), "struggle, and it bites");
        var mind = Hunting();
        Assert.Equal(Mood.Lured, Reached(mind, 0.04f), "hold still, and it lets go");
        Assert.True(!mind.MercyLeft, "once");
        while (mind.Mood != Mood.Hunt) mind.Tick(Frame, Person(2f, 1f));
        Assert.Equal(Mood.Attack, Reached(mind, 0.04f), "not twice");
    }

    public static void TestItFollowsSound()
    {
        var mind = new StalkerMind();
        mind.Hear();
        Assert.Equal(Mood.Lured, mind.Mood, "a glass breaks and it goes to look");
        mind.Tick(Frame, Person(3f, 0.04f));
        Assert.Equal(Mood.Lured, mind.Mood, "and keeps going");
        mind = Hunting();
        mind.Hear();
        Assert.Equal(Mood.Hunt, mind.Mood, "but not once it has you");
    }

    public static void TestARingingPhoneGivesYouAway()
    {
        var mind = new StalkerMind();
        mind.Alarm();
        Assert.Equal(Mood.Hunt, mind.Mood, "left ringing, it knows where you are");
        mind = Hunting();
        mind.Tick(Frame, Person(0.8f, 0.04f));
        Assert.Equal(Mood.Relief, mind.Mood, "in its arms");
        mind.Alarm();
        Assert.Equal(Mood.Relief, mind.Mood, "the two seconds aren't cut short");
    }

    public static void TestInstinctIsReadFromWhatYouDid()
    {
        Assert.Equal(Nature.Protector, Instinct.Read(0.9f, true, 0), "opening the door says more than hiding");
        Assert.Equal(Nature.Ghost, Instinct.Read(0.2f, false, 0), "never hunted");
        Assert.Equal(Nature.Ghost, Instinct.Read(0.8f, false, 2), "hunted, but still");
        Assert.Equal(Nature.Fighter, Instinct.Read(0.2f, false, 2), "couldn't hold still");
    }
}
