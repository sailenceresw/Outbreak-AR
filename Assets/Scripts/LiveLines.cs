using System.Collections.Generic;

// What the others say about what the player has just done, as opposed to FightLines, which they say however the
// fight goes. No Unity types here, so the logic tests can check that nobody speaks from somewhere they aren't.
public enum Moment { Return, Hurt, Streak, LastOne, Quiet }

// something true of this player's story that a line is about
public enum Because { Anyone, OpenedDoor, ShutDoor, SavedLila, LostLila, ToldMira, LiedToMira, Ghost, Fighter }

public struct LiveLine
{
    public Moment moment;
    // the campaign levels it can be said on, counted from 0
    public int from, to;
    public Because because;
    public string speaker, line;

    public LiveLine(Moment moment, int from, int to, Because because, string speaker, string line)
    {
        this.moment = moment;
        this.from = from;
        this.to = to;
        this.because = because;
        this.speaker = speaker;
        this.line = line;
    }
}

public static class LiveLines
{
    const int Last = 23;

    // Kamala is in the next room until level 8. Suraj goes quiet behind his door on 11 and is back from 21.
    // Asha is on the channel from level 2.
    public static readonly LiveLine[] All =
    {
        // back after dying on this level
        new LiveLine(Moment.Return, 0, Last, Because.Anyone, "MIRA", "You went quiet. A whole minute. Don't ever do that again."),
        new LiveLine(Moment.Return, 1, Last, Because.Anyone, "ASHA", "Your signal stopped. Then it started again. I'm not going to ask how."),
        new LiveLine(Moment.Return, 1, 7, Because.OpenedDoor, "KAMALA", "There you are. I held your hand. You were very cold, and then you weren't."),
        new LiveLine(Moment.Return, 12, Last, Because.Anyone, "MIRA", "I counted while you were gone. I got to two hundred and six."),

        // nearly dead
        new LiveLine(Moment.Hurt, 0, Last, Because.Anyone, "MIRA", "I can hear you breathing. That's bad breathing. Back up!"),
        new LiveLine(Moment.Hurt, 1, Last, Because.Anyone, "ASHA", "Your pulse is on my screen. Slow it down. You still have time."),
        new LiveLine(Moment.Hurt, 1, 7, Because.OpenedDoor, "KAMALA", "Press on it, hard. It hurts because you're alive, dear."),
        new LiveLine(Moment.Hurt, 10, Last, Because.LiedToMira, "MIRA", "Tell me the truth this time. How bad is it?"),
        new LiveLine(Moment.Hurt, 10, Last, Because.ToldMira, "MIRA", "You always tell me the truth. So say it. Say you're coming home."),
        new LiveLine(Moment.Hurt, 2, Last, Because.Fighter, "ASHA", "You don't have to win every time. You have to be there afterwards."),

        // a long run of kills
        new LiveLine(Moment.Streak, 0, Last, Because.Anyone, "MIRA", "That's you doing that? You used to carry spiders outside in a cup."),
        new LiveLine(Moment.Streak, 4, 9, Because.Anyone, "SURAJ", "I'd like it on record that I was never rude to you."),
        new LiveLine(Moment.Streak, 20, Last, Because.Anyone, "SURAJ", "I was one of those, nearly. Thanks for your terrible aim that day."),
        new LiveLine(Moment.Streak, 6, Last, Because.SavedLila, "MIRA", "Lila's counting them for you. She says you owe her a new notebook."),
        new LiveLine(Moment.Streak, 1, Last, Because.Fighter, "ASHA", "You don't sound frightened any more. That frightens me."),
        new LiveLine(Moment.Streak, 13, Last, Because.Anyone, "ASHA", "Each of those had a chart. I know some of the names. Keep going."),

        // one left
        new LiveLine(Moment.LastOne, 0, Last, Because.Anyone, "MIRA", "It's gone quieter. Is that the last one? Please be the last one."),
        new LiveLine(Moment.LastOne, 1, Last, Because.Anyone, "ASHA", "One left. Take your time with it. They were somebody."),
        new LiveLine(Moment.LastOne, 6, Last, Because.LostLila, "MIRA", "One left. Lila would have said one. Out loud. She always said it out loud."),

        // nothing has happened for a while
        new LiveLine(Moment.Quiet, 0, Last, Because.Anyone, "MIRA", "Say something. Anything. I just want to know the line's open."),
        new LiveLine(Moment.Quiet, 1, Last, Because.Ghost, "ASHA", "I keep checking this line is open. You're so quiet."),
        new LiveLine(Moment.Quiet, 1, 7, Because.OpenedDoor, "KAMALA", "I've put the kettle on. No, sit. I like having something to do with my hands."),
        new LiveLine(Moment.Quiet, 1, 7, Because.ShutDoor, "MIRA", "Mrs Kamala's phone just rings. You'd tell me, wouldn't you?"),
        new LiveLine(Moment.Quiet, 9, 9, Because.Anyone, "SURAJ", "Is it cold where you are? It's really hot in here."),
        new LiveLine(Moment.Quiet, 12, Last, Because.Anyone, "MIRA", "They gave me soup. I saved you half. I know that's stupid."),
    };

    // The line for this moment, or -1. One about what this player did comes before one that anyone could hear, and
    // the ones already said come last. timesSaid holds how often each line has been said, in the order of All.
    public static int Pick(Moment moment, int level, System.Predicate<Because> isTrue, IList<int> timesSaid)
    {
        int best = -1, bestCost = int.MaxValue;
        for (int i = 0; i < All.Length; i++)
        {
            LiveLine line = All[i];
            if (line.moment != moment || level < line.from || level > line.to) continue;
            if (line.because != Because.Anyone && !isTrue(line.because)) continue;
            int cost = timesSaid[i] * 2 + (line.because == Because.Anyone ? 1 : 0);
            if (cost >= bestCost) continue;
            best = i;
            bestCost = cost;
        }
        return best;
    }

    // ---------- The two seconds ----------

    // The dead stop for a moment when they reach the player. The others notice, a little more each time, and never
    // quite say what it means: that waits for the end of the story.
    static readonly LiveLine[] Pauses =
    {
        new LiveLine(Moment.Quiet, 1, Last, Because.Anyone, "ASHA", "It stopped. Right in front of you, it just stopped. Did you see that?"),
        new LiveLine(Moment.Quiet, 6, Last, Because.Anyone, "ASHA", "There it is again. They don't do that for anyone else."),
        new LiveLine(Moment.Quiet, 12, Last, Because.Anyone, "MIRA", "The ones outside the camp never stop. Why do yours stop?"),
        new LiveLine(Moment.Quiet, 17, Last, Because.Anyone, "ASHA", "Next time one stops, look at its face. Tell me what you see."),
        new LiveLine(Moment.Quiet, 21, Last, Because.Anyone, "ASHA", "I've seen that face on a ward, when the morphine starts. It's relief."),
    };

    public static int PauseLines => Pauses.Length;

    // the next thing said about it, once the story has got that far
    public static bool Pause(int alreadySaid, int level, out LiveLine line)
    {
        line = default(LiveLine);
        if (alreadySaid < 0 || alreadySaid >= Pauses.Length || level < Pauses[alreadySaid].from) return false;
        line = Pauses[alreadySaid];
        return true;
    }
}
