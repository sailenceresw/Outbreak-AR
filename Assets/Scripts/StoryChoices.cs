using System.Collections.Generic;

public enum ChoiceId { Knock, Lila, Suraj, Halden, Dinesh, Blood }

public enum StoryEnding { EveryoneHome, Donor, Home, TheKnock, Property }

// A moment where the story waits for the player. The scene plays, two ways on are offered, and whichever is
// picked is answered at once and remembered for good.
public class StoryChoice
{
    public ChoiceId id;
    // asked once this level is cleared, counted from 0
    public int afterLevel;
    public string title;
    public StoryScene scene;
    public string first, firstNote;
    public string second, secondNote;
    // what happens straight away; null when the next scene is the answer
    public StoryScene firstAnswer, secondAnswer;
}

// The turns in the campaign: what is asked and when, what each answer changes in later scenes and fights, and
// which ending it all leads to. The main story's words stay in LevelCatalog. No Unity objects here, so the logic
// tests can walk every path.
public static class StoryChoices
{
    // ---------- What was chosen ----------

    static string Key(ChoiceId id) => "Choice_" + id;

    // 0 when it hasn't come up yet
    static int Picked(ChoiceId id) => UnityEngine.PlayerPrefs.GetInt(Key(id), 0);
    public static bool First(ChoiceId id) => Picked(id) == 1;
    public static bool Second(ChoiceId id) => Picked(id) == 2;
    public static bool Made(ChoiceId id) => Picked(id) != 0;

    // clearing the level again asks again, and the new answer counts
    public static void Make(ChoiceId id, bool first)
    {
        UnityEngine.PlayerPrefs.SetInt(Key(id), first ? 1 : 2);
        UnityEngine.PlayerPrefs.Save();
    }

    public static bool OpenedDoor => First(ChoiceId.Knock);
    public static bool ShutDoor => Second(ChoiceId.Knock);
    public static bool SavedLila => First(ChoiceId.Lila);
    public static bool ToldMira => First(ChoiceId.Suraj);
    public static bool SoldNotes => First(ChoiceId.Halden);
    public static bool StoodByAsha => Second(ChoiceId.Halden);
    public static bool ReachedDinesh => Second(ChoiceId.Dinesh);
    public static bool GaveBlood => First(ChoiceId.Blood);

    // ---------- The choices ----------

    static StoryChoice[] all;

    public static StoryChoice[] All => all ?? (all = new[]
    {
        new StoryChoice
        {
            id = ChoiceId.Knock, afterLevel = 0, title = "Someone is knocking",
            scene = StoryScript.Custom(StoryPlace.Corridor, "knock",
                "KAMALA, from next door: \"Please. It's Kamala, from next door. Open up.\nThey got my husband. I can hear them on the stairs.\"\nHer left sleeve is wet. It could be rain.",
                true, false, StoryScript.Kamala),
            first = "OPEN THE DOOR", firstNote = "She might be bitten",
            second = "KEEP IT SHUT", secondNote = "She'll be out there alone",
            firstAnswer = StoryScript.Custom(StoryPlace.Corridor, "knock-open",
                "KAMALA: \"Thank you. I was a nurse for thirty years. Sit down, you're shaking.\"\nShe keeps her sleeve pulled down.",
                false, false, StoryScript.Kamala),
            secondAnswer = StoryScript.Custom(StoryPlace.Corridor, "knock-shut",
                "You hold your breath until the knocking stops.\n[silence]\nKAMALA: \"I can see your feet under the door.\"",
                true, false, StoryScript.Kamala),
        },
        new StoryChoice
        {
            id = ChoiceId.Lila, afterLevel = 5, title = "Three knocks, then two",
            scene = StoryScript.Custom(StoryPlace.Roof, "lila",
                "MIRA: \"Wait. Someone's banging on the gym door. Three knocks, then two.\nThat's our class knock. Lila's alive in there!\"\n" +
                "ASHA: \"I can turn your signal up and pull them off the gym.\nBut every one of them will come to you.\"",
                false, false, StoryScript.Mira),
            first = "SEND THEM TO ME", firstNote = "A much bigger wave next level",
            second = "KEEP THE KIDS MOVING", secondNote = "Lila is on her own",
            firstAnswer = StoryScript.Custom(StoryPlace.Roof, "lila-saved",
                "MIRA: \"She's out! She's carrying her brother on her back!\nThirteen. We're thirteen!\"",
                false, false, StoryScript.Mira),
            secondAnswer = StoryScript.Custom(StoryPlace.Roof, "lila-lost",
                "MIRA: \"The knocking stopped.\n[silence]\nI'm going to say it was the wind. Please let me say that.\"",
                true, false, StoryScript.Mira),
        },
        new StoryChoice
        {
            id = ChoiceId.Suraj, afterLevel = 9, title = "Under the bandage",
            scene = StoryScript.Custom(StoryPlace.Corridor, "suraj",
                "SURAJ: \"Don't tell Mira, but I looked under the bandage.\nIt isn't a scratch. I've got an hour, maybe.\nIf she asks, say I'll be fine. Please.\"",
                true, false, StoryScript.Suraj),
            first = "TELL MIRA THE TRUTH", firstNote = "You break your word to him",
            second = "KEEP HIS SECRET", secondNote = "You lie to your sister",
            firstAnswer = StoryScript.Custom(StoryPlace.Corridor, "suraj-told",
                "MIRA: \"Thank you for not lying to me.\nI'm going to sit by his door and sing. Badly. He hates it.\"",
                true, false, StoryScript.Mira),
            secondAnswer = StoryScript.Custom(StoryPlace.Corridor, "suraj-secret",
                "MIRA: \"You'd tell me if it was bad, wouldn't you?\"\nYou tell her he'll be fine.",
                true, false, StoryScript.Mira),
        },
        new StoryChoice
        {
            id = ChoiceId.Halden, afterLevel = 14, title = "A call from Halden",
            scene = StoryScript.Custom(StoryPlace.LabB7, "halden",
                "HALDEN: \"This is Halden Biotech. We know your street. We know which camp your sister is in.\n" +
                "Send us Dr Rai's notes, and a truck of ammunition is yours tonight.\"\nASHA: \"Your line went quiet. Who was that? What did they want?\"",
                false, false),
            first = "SEND THE NOTES", firstNote = "Ammo now. Halden gets the cure",
            second = "TELL ASHA", secondNote = "No truck. She won't forget it",
            firstAnswer = StoryScript.Custom(StoryPlace.LabB7, "halden-sold",
                "HALDEN: \"Sensible. The truck is outside.\nShe'll never know it was you.\"",
                false, false),
            secondAnswer = StoryScript.Custom(StoryPlace.RadioRoom, "halden-refused",
                "ASHA: \"You could have had anything you asked for. Thank you.\nI made a second antidote. It's yours. Keep it close.\"",
                false, false, StoryScript.Asha),
        },
        new StoryChoice
        {
            id = ChoiceId.Dinesh, afterLevel = 18, title = "He's knocking",
            scene = StoryScript.Custom(StoryPlace.Street, "dinesh",
                "He isn't breaking your door down. He's knocking.\nThree knocks, then two.\n" +
                "MIRA: \"That's the class knock. He taught it to us. He's still in there!\"\n" +
                "ASHA: \"Or it's only his hands remembering. I can't tell you which.\"",
                true, false, StoryScript.Dinesh),
            first = "PUT HIM TO REST", firstNote = "He asked for it on Day 14",
            second = "TRY TO REACH HIM", secondNote = "Wear him down, then hold your fire",
            firstAnswer = StoryScript.Custom(StoryPlace.RadioRoom, "dinesh-rest",
                "ASHA: \"Then make it quick. For both of you.\"",
                true, false, StoryScript.Asha),
            secondAnswer = StoryScript.Custom(StoryPlace.RadioRoom, "dinesh-reach",
                "MIRA: \"Say his name. Karki Sir. He always answers to it.\"",
                false, false, StoryScript.Mira),
        },
        // the twist: every strange thing so far was about the player
        new StoryChoice
        {
            id = ChoiceId.Blood, afterLevel = 23, title = "Trial Eight",
            scene = StoryScript.Custom(StoryPlace.RadioRoom, "blood",
                "ASHA: \"I said seven trials. I lied. There was an eighth.\n" +
                "A fever vaccine. We paid people to test it. You signed up to cover Mira's school fees.\n" +
                "Two hundred doses. Yours is the only one that worked.\"\n[silence]\n" +
                "It's why they walk past every other house. It's why the antidote brings you back.\n" +
                "ASHA: \"Dinesh's blood saved Suraj. Yours could save everyone. But I'd need nearly all of it.\"",
                true, false, StoryScript.Asha),
            first = "GIVE YOUR BLOOD", firstNote = "End it for everyone",
            second = "GO HOME TO MIRA", secondNote = "You've given enough",
        },
    });

    public static StoryChoice AfterLevel(int level)
    {
        // whoever played the first night has already answered her knock
        if (level == 0 && UnityEngine.PlayerPrefs.GetInt("Night1_Done", 0) == 1) return null;
        foreach (StoryChoice choice in All) if (choice.afterLevel == level) return choice;
        return null;
    }

    // ---------- Scenes that change ----------

    // instead of the level's own opening; null keeps it
    public static StoryScene Opening(int level)
    {
        if (level != LevelCatalog.DineshLevel || !ReachedDinesh) return null;
        return StoryScript.Custom(StoryPlace.RadioRoom, "reach",
            "ASHA: \"You'll have to weaken him before he can hear you.\nWhen he stops fighting, you stop too. That's the hard part.\"",
            false, false, StoryScript.Asha, StoryScript.Mira);
    }

    // one more scene after the level's own closing; null when there's nothing to add
    public static StoryScene Aftermath(int level)
    {
        if (level == LevelCatalog.DineshLevel && ReachedDinesh)
        {
            return StoryScript.Custom(StoryPlace.LabB7, "spared",
                "DINESH: \"Forty... two.\"\nASHA: \"He's counting. The stairs to his lab, on Day 11. Forty-two steps.\nHe's in there. You were right, and I nearly had you kill him.\"",
                false, false, StoryScript.Dinesh, StoryScript.Asha);
        }
        if (level == 8 && OpenedDoor)
        {
            return StoryScript.Custom(StoryPlace.Corridor, "kamala-gone",
                "There's a note on the kitchen table, in Kamala's handwriting.\n\"Bitten the first night. I didn't want you to lose sleep. Lock the door behind me.\"",
                true, false);
        }
        return null;
    }

    // ---------- Fights that change ----------

    // the level as these choices leave it; the catalog's own copy is never touched
    public static LevelDefinition Adjust(int level, LevelDefinition original)
    {
        LevelDefinition changed = original.Copy();
        if (level == 6 && SavedLila)
        {
            changed.zombieCount += 8;
            changed.maxAlive += 1;
        }
        // Lila's brother flies the camp's drones
        if (level == 12 && SavedLila) changed.bonusAmmo += 30;
        if ((level == 15 || level == 16) && SoldNotes) changed.bonusAmmo += 50;
        // and then Halden sends its own guards to tidy up
        if (level >= 16 && level <= 18 && SoldNotes)
        {
            changed.riotChance += 0.2f;
            changed.FitChances();
        }
        if (level == LevelCatalog.DineshLevel && ReachedDinesh) changed.bossGoal = "Wear Dinesh down, then hold your fire";
        return changed;
    }

    // why this fight is different, for the level's banner; null when it isn't
    public static string Note(int level)
    {
        if (level >= 1 && level <= 7 && OpenedDoor) return "Kamala patches you up after every level";
        if (level == 6 && SavedLila) return "You called them. All of them are coming";
        if (level == 12 && SavedLila) return "Lila's brother dropped you ammo by drone";
        if (level == 15 && SoldNotes) return "Halden's truck: extra ammo";
        if (level == 15 && StoodByAsha) return "Asha's second antidote: you can survive two bites a level";
        if (level == 16 && SoldNotes) return "Halden has sent its guards for you";
        return null;
    }

    public static float ExtraHealing(int level) => OpenedDoor && level <= 7 ? 20f : 0f;
    public static int BitesSurvived(int level) => StoodByAsha && level >= 15 ? 2 : 1;
    public static bool SparingBoss(int level) => level == LevelCatalog.DineshLevel && ReachedDinesh;

    // someone the player knew, walking in as one of them
    public static bool Visitor(int level, out Fallen who, out string line)
    {
        who = new Fallen { name = "Kamala", level = 1 };
        line = null;
        // people from the player's street, whatever they chose
        if (level == 4 && Made(ChoiceId.Knock))
        {
            who.name = "Hari";
            line = OpenedDoor ? "Kamala's husband. He's still in his slippers." : "Kamala's husband. She told you they got him.";
        }
        if (level == 6 && Made(ChoiceId.Lila))
        {
            who.name = "Raju";
            line = "He drove the school bus. He always waited for Mira.";
        }
        if (level == 13 && Made(ChoiceId.Suraj))
        {
            who.name = "Nima";
            line = "Asha's lab assistant. She's still wearing her badge.";
        }
        if (level == 2 && ShutDoor) line = "She only wanted to be let in.";
        else if (level == 9 && OpenedDoor) line = "She left so she wouldn't hurt you. She came back anyway.";
        return line != null;
    }

    // what's said over someone the player knew, once they're down
    public static bool Farewell(string name, out string speaker, out string line)
    {
        speaker = "MIRA";
        line = null;
        switch (name)
        {
            case "Hari":
                speaker = OpenedDoor ? "KAMALA" : "MIRA";
                line = OpenedDoor ? "Thank you. He hated being a bother to anyone. Leave him the slippers." : "That was Mr Hari. He fixed my bike once and wouldn't take money.";
                break;
            case "Raju": line = "He never once drove off without me. Not once, and I was always late."; break;
            case "Kamala": line = "She used to say goodnight through the wall. Say it back. Please."; break;
            case "Nima":
                speaker = "ASHA";
                line = "She labelled every dose. All two hundred. She'd have known the number by heart.";
                break;
        }
        return line != null;
    }

    // the level's radio lines with what these choices add, still in order
    public static RadioBeat[] Beats(int level, RadioBeat[] original)
    {
        if (original == null) return null;
        List<RadioBeat> beats = new List<RadioBeat>(original);
        if (SparingBoss(level))
        {
            // what Asha and Mira say while the player means to kill him would be wrong now
            beats.Clear();
            beats.Add(new RadioBeat(0.15f, "MIRA", "Karki Sir! It's Mira! You gave us biscuits. You're not a monster!"));
            beats.Add(new RadioBeat(0.5f, "ASHA", "He hesitated. Did you see it? He heard her. Keep going."));
            beats.Add(new RadioBeat(0.75f, "ASHA", "Slowly now. Be ready to stop."));
            return beats.ToArray();
        }

        if (level == 1 && OpenedDoor) beats.Add(new RadioBeat(0.38f, "KAMALA", "Breathe in. Out. My patients always shot better when they breathed."));
        if (level == 1 && ShutDoor) beats.Add(new RadioBeat(0.38f, "MIRA", "Is Mrs Kamala OK? She always gave me sweets. Did you check on her?"));
        if (level == 4 && OpenedDoor) beats.Add(new RadioBeat(0.38f, "KAMALA", "It's only a burn, dear, from the kettle. Watch your window, not my arm."));
        if (level == 6 && SavedLila) beats.Add(new RadioBeat(0.38f, "MIRA", "Lila says thank you. She says it every five minutes."));
        if (level == 8) beats.Add(new RadioBeat(0.35f, "ASHA", "Strange. They walked past six lit houses to get to yours."));
        if (level == 10 && ToldMira) beats.Add(new RadioBeat(0.38f, "MIRA", "I'm singing to him through the door. He just told me to stop. He's still him."));
        if (level == 10 && Second(ChoiceId.Suraj)) beats.Add(new RadioBeat(0.38f, "MIRA", "You said he'd be fine. You said it. Why did you say it?"));
        if (level == 16 && SoldNotes) beats.Add(new RadioBeat(0.38f, "ASHA", "Those are Halden's men. How did they know about my notes? Only you had them."));
        if (level == 17 && SavedLila) beats.Add(new RadioBeat(0.35f, "MIRA", "Lila's here. She's holding my other hand. We're all listening to you."));
        if (level == 21) beats.Add(new RadioBeat(0.35f, "ASHA", "You've been bitten and come back. Nobody comes back. Never mind. Keep firing."));
        beats.Sort((a, b) => a.at.CompareTo(b.at));
        return beats.ToArray();
    }

    // ---------- Endings ----------

    public const int EndingCount = 5;

    public static StoryEnding Resolve()
    {
        if (GaveBlood)
        {
            if (SoldNotes) return StoryEnding.Property;
            return ReachedDinesh ? StoryEnding.EveryoneHome : StoryEnding.Donor;
        }
        // a lie waits at home; the truth is let in
        return Second(ChoiceId.Suraj) ? StoryEnding.TheKnock : StoryEnding.Home;
    }

    public static string Name(StoryEnding ending)
    {
        switch (ending)
        {
            case StoryEnding.EveryoneHome: return "Everyone Home";
            case StoryEnding.Donor: return "The Donor";
            case StoryEnding.Home: return "Tea for Two";
            case StoryEnding.TheKnock: return "Three Knocks, Then Two";
            default: return "Property of Halden";
        }
    }

    // a nudge towards an ending not found yet, without giving it away
    public static string Hint(StoryEnding ending)
    {
        switch (ending)
        {
            case StoryEnding.EveryoneHome: return "Someone you were told to kill could help";
            case StoryEnding.Donor: return "Give everything";
            case StoryEnding.Home: return "Be honest, and go home";
            case StoryEnding.TheKnock: return "Lies come home with you";
            default: return "Someone else owns the cure";
        }
    }

    public static StoryScene Scene(StoryEnding ending, string player)
    {
        switch (ending)
        {
            case StoryEnding.EveryoneHome:
                return StoryScript.Custom(StoryPlace.Roof, "end-everyone",
                    "ASHA: \"Dinesh carries the fever. You carry the answer. With both of you, I only need a little.\"\n" +
                    "MIRA: \"So nobody has to die? Nobody?\"\nSURAJ: \"I'd like it written down that I was very brave.\"\n" +
                    "Behind them, someone climbs the last stair to the roof, counting under his breath.\nForty-two.",
                    false, true, StoryScript.Mira, StoryScript.Suraj, StoryScript.Asha);
            case StoryEnding.Donor:
                return StoryScript.Custom(StoryPlace.Roof, "end-donor",
                    "MIRA: \"They're giving out the doses. The queue goes all the way down our street.\"\n" +
                    "SURAJ: \"They wrote the name on your door. " + player + ". Everybody touches it on the way past.\"\n" +
                    "MIRA: \"I rode your bike today. I didn't look down.\"",
                    true, true, StoryScript.Mira, StoryScript.Suraj);
            case StoryEnding.Home:
                return StoryScript.Custom(StoryPlace.Corridor, "end-home",
                    "MIRA: \"You came back. You always say you will, and then you actually do.\"\n" +
                    "There is no cure yet. There is tea, and your sister, and a good lock on the door.\n" +
                    "Some nights they still stand in the street, looking up at your window.",
                    false, false, StoryScript.Mira);
            case StoryEnding.TheKnock:
                return StoryScript.Custom(StoryPlace.Corridor, "end-knock",
                    "The fever was only sleeping in you. It wakes on the walk home.\nYou find the right door. You knock. Three knocks, then two.\n" +
                    (ShutDoor
                        ? "MIRA: \"You told me he'd be fine. You told me everything would be fine.\nI can see your feet under the door.\""
                        : "MIRA: \"You lied to me. But you opened the door for Kamala, and you were scared too.\nCome in. Slowly.\""),
                    true, false, StoryScript.Mira);
            default:
                return StoryScript.Custom(StoryPlace.LabB7, "end-property",
                    "HALDEN: \"The cure is nine thousand a dose. Demand is excellent.\"\n" +
                    "MIRA: \"They won't let me see you. They showed me a paper. It says you belong to them.\"\n" +
                    "The lights in Lab B7 never go off. You count the steps in the corridor. Forty-two.",
                    true, false);
        }
    }

    // Played before the ending when the player doesn't come home. Nobody says so: someone asks, and the
    // people who know go quiet. Null for the endings where there is nothing to ask.
    public static StoryScene Unanswered(StoryEnding ending)
    {
        switch (ending)
        {
            case StoryEnding.Donor:
                return StoryScript.Custom(StoryPlace.RadioRoom, "asked-donor",
                    "MIRA: \"It worked! The whole street is shouting! Which room? I want to be the one who says it.\"\n" +
                    "ASHA: \"Mira. Come and sit with me a minute.\"\n" +
                    "MIRA: \"I don't want to sit. Which room?\"\n[silence]\n" +
                    "She finds the last door by herself. Three knocks, then two.\n[silence]\n" +
                    "MIRA: \"That's our knock. You always answer our knock.\"",
                    true, false, StoryScript.Mira, StoryScript.Asha);
            case StoryEnding.Property:
                return StoryScript.Custom(StoryPlace.Corridor, "asked-property",
                    "MIRA: \"They said one night. One night of tests, then a van home.\"\n" +
                    "SURAJ: \"Maybe the road's shut. Half the roads are shut.\"\n" +
                    "MIRA: \"It's been nine nights. I still put out two cups. Why hasn't anyone called?\"\n[silence]\n" +
                    "Someone knocks. Only once.\nIt's a man with a paper for her to read.",
                    true, false, StoryScript.Mira, StoryScript.Suraj);
            default:
                return null;
        }
    }

    static string FoundKey(StoryEnding ending) => "Ending_" + ending;
    public static bool Found(StoryEnding ending) => UnityEngine.PlayerPrefs.GetInt(FoundKey(ending), 0) == 1;

    public static void MarkFound(StoryEnding ending)
    {
        UnityEngine.PlayerPrefs.SetInt(FoundKey(ending), 1);
        UnityEngine.PlayerPrefs.Save();
    }

    public static int FoundCount
    {
        get
        {
            int found = 0;
            for (int i = 0; i < EndingCount; i++) if (Found((StoryEnding)i)) found++;
            return found;
        }
    }

    // ---------- People ----------

    public struct Person
    {
        public string name, state;
        // something the player did shows here
        public bool changed;
    }

    // who they are to the player right now, from how far the story has got and what was chosen
    public static Person[] People(string player, int unlocked)
    {
        return new[]
        {
            Someone(player, Made(ChoiceId.Blood), Made(ChoiceId.Blood)
                ? "Trial Eight. The only dose that worked." : "At home when it started. No training. One little sister."),
            Someone("Mira", Made(ChoiceId.Suraj), ToldMira
                ? "Your sister. Trusts you, because you told her the truth." : Second(ChoiceId.Suraj)
                ? "Your sister. Knows you lied about Suraj." : "Your little sister. Stuck at school, waiting for you."),
            Someone("Kamala", Made(ChoiceId.Knock), !Made(ChoiceId.Knock) ? "Lives next door. Gives Mira sweets."
                : ShutDoor ? "She knocked. You didn't open."
                : unlocked > 8 ? "Bitten the first night. She looked after you anyway." : "Retired nurse. Safe in your kitchen."),
            Someone("Lila", Made(ChoiceId.Lila), !Made(ChoiceId.Lila) ? "In Mira's class. Counts everyone out loud."
                : SavedLila ? "Alive, and so is her brother. You called the dead to you." : "Went back for her brother. The knocking stopped."),
            Someone("Suraj", unlocked > LevelCatalog.DineshLevel, unlocked > LevelCatalog.DineshLevel ? "First person ever cured. Still joking."
                : unlocked > 10 ? "Locked himself in to keep the others safe." : unlocked > 4 ? "Mira's friend. Thinks you're cool." : "Someone you haven't met yet."),
            Someone("Asha", Made(ChoiceId.Halden), SoldNotes ? "Ran the trial. Wonders who sold her notes."
                : StoodByAsha ? "Ran the trial. Would trust you with her life." : "The voice on the radio. She isn't telling you everything."),
            Someone("Dinesh", Made(ChoiceId.Dinesh) && unlocked > LevelCatalog.DineshLevel, unlocked <= 6 ? "Someone you haven't met yet."
                : unlocked <= LevelCatalog.DineshLevel || !Made(ChoiceId.Dinesh) ? "Mira's teacher. The first patient."
                : ReachedDinesh ? "Learning to talk again. Counts stairs." : "At rest, as he asked."),
        };
    }

    static Person Someone(string name, bool changed, string state) => new Person { name = name, changed = changed, state = state };
}
