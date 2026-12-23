// The radio lines and story items of each campaign level's fight. FightStory plays them; kept apart
// from it, with no Unity types, so the logic tests can check every level has them.
public struct RadioBeat
{
    // how far through the level, 0 to 1
    public float at;
    public string speaker;
    public string line;
    // a story item this beat puts on the floor (a model in Resources/StoryItems), or null
    public string item;
    // what's said once the item is picked up
    public string foundSpeaker, foundLine;

    public RadioBeat(float at, string speaker, string line)
    {
        this.at = at;
        this.speaker = speaker;
        this.line = line;
        item = foundSpeaker = foundLine = null;
    }

    public RadioBeat(float at, string speaker, string line, string item, string foundSpeaker, string foundLine)
    {
        this.at = at;
        this.speaker = speaker;
        this.line = line;
        this.item = item;
        this.foundSpeaker = foundSpeaker;
        this.foundLine = foundLine;
    }
}

public static class FightLines
{
    // the very first thing said in the game's first fight
    public const string FirstCall = "It's Mira. You're home, right? Something's in there with you. Aim for the head!";

    // one list per campaign level, in level order
    public static readonly RadioBeat[][] Levels =
    {
        // 1 First Contact
        new[]
        {
            new RadioBeat(0.15f, "BROADCAST", "...repeat: Halden trial patients are not sick. Do not approach them."),
            new RadioBeat(0.5f, "MIRA", "Are you OK? I heard screaming in your street. Call me back!"),
            new RadioBeat(0.85f, "BROADCAST", "If someone you love has a fever, lock the door. Do not open it."),
        },
        // 2 They're Fast Now
        new[]
        {
            new RadioBeat(0.2f, "MIRA", "The teachers locked the school gates. Nobody is coming for us."),
            new RadioBeat(0.55f, "ASHA", "Whoever is on this channel: aim for the head. The body keeps going."),
            new RadioBeat(0.85f, "MIRA", "Jun's pushing desks against the door. I can hear them on the other side."),
        },
        // 3 Hold the Line
        new[]
        {
            new RadioBeat(0.2f, "ASHA", "Signal at thirty percent. Keep the phone steady. Don't let them reach you."),
            new RadioBeat(0.5f, "ASHA", "Sixty. They're drawn to the transmission. I'm sorry, I should have told you."),
            new RadioBeat(0.8f, "ASHA", "Almost locked on. Hold on. Ten more seconds of you staying alive."),
        },
        // 4 The Brute
        new[]
        {
            new RadioBeat(0.15f, "ASHA", "That's Ramesh, Halden security. He used to bring me tea."),
            new RadioBeat(0.4f, "ASHA", "His keycard fell off! Grab it, it's the only way into Lab B7.", "Keycard",
                "ASHA", "Got it. B7 access. Now finish him. Please."),
            new RadioBeat(0.8f, "ASHA", "He's slowing down. Keep hitting him!"),
        },
        // 5 The Loudest Room
        new[]
        {
            new RadioBeat(0.2f, "MIRA", "It's working! The corridor is emptying. They're all heading your way."),
            new RadioBeat(0.55f, "SURAJ", "Hi! I'm Suraj. Mira says you never miss. Don't start now, OK?"),
            new RadioBeat(0.85f, "MIRA", "We're on the stairs. Keep making noise!"),
        },
        // 6 Roll Call
        new[]
        {
            new RadioBeat(0.2f, "MIRA", "Second floor. Twelve of us. Lila is counting everyone out loud."),
            new RadioBeat(0.5f, "MIRA", "Lila heard her brother calling from the gym. She ran back. Lila!"),
            new RadioBeat(0.8f, "MIRA", "Third floor. Eleven. We're still eleven. Keep going."),
        },
        // 7 Karki Sir
        new[]
        {
            new RadioBeat(0.2f, "ASHA", "Dinesh had a wasting disease. The trial was meant to give him his legs back."),
            new RadioBeat(0.55f, "MIRA", "His lab door is open. His wheelchair is in there. Empty."),
            new RadioBeat(0.85f, "ASHA", "It gave him his legs back. It took everything else."),
        },
        // 8 The Stairwell
        new[]
        {
            new RadioBeat(0.15f, "MIRA", "Something is tearing off the stair rails. It's so big."),
            new RadioBeat(0.5f, "ASHA", "It turned! It's coming for your signal. Kids, go up, now!"),
            new RadioBeat(0.85f, "MIRA", "We're on the roof. We're safe. Please be safe too."),
        },
        // 9 Lights Out
        new[]
        {
            new RadioBeat(0.2f, "ASHA", "No power anywhere. Your phone is the brightest thing on the block."),
            new RadioBeat(0.5f, "SURAJ", "It's a tiny scratch. I slipped on the stairs. Honestly, I'm fine."),
            new RadioBeat(0.85f, "MIRA", "Suraj is burning up. Asha, what does that mean? Asha?"),
        },
        // 10 Green Rain
        new[]
        {
            new RadioBeat(0.2f, "ASHA", "The green ones spit. Don't let it touch your skin."),
            new RadioBeat(0.45f, "ASHA", "One of them dropped a Halden specimen case! Pick it up, I need that strain.", "AcidSample",
                "ASHA", "That's the acid strain. Keep it sealed. You've saved me a week of work."),
            new RadioBeat(0.8f, "MIRA", "Suraj stopped laughing. He's just sitting by the door now."),
        },
        // 11 Suraj
        new[]
        {
            new RadioBeat(0.2f, "SURAJ", "I'm holding the door. Mira, go. I mean it. Go!"),
            new RadioBeat(0.55f, "MIRA", "He's not answering. I can still hear him singing behind the door."),
            new RadioBeat(0.85f, "SURAJ", "Hey. Keep shooting. That's an order. From me."),
        },
        // 12 First Light
        new[]
        {
            new RadioBeat(0.2f, "ASHA", "The helicopters are in the air. Ninety seconds. Ninety."),
            new RadioBeat(0.5f, "MIRA", "I can hear the rotors! Everyone get down, hold the rail!"),
            new RadioBeat(0.8f, "ASHA", "Twenty seconds to sunrise. Don't stop now!"),
        },
        // 13 Siege
        new[]
        {
            new RadioBeat(0.2f, "ASHA", "I've got your street on a drone. Don't try to count them."),
            new RadioBeat(0.55f, "MIRA", "I'm at the army camp. I'm safe. Why does that feel worse?"),
            new RadioBeat(0.85f, "ASHA", "Suraj's blood is holding the fever back. Six hours so far."),
        },
        // 14 Day Nine
        new[]
        {
            new RadioBeat(0.15f, "DINESH", "Day 11. I climbed the stairs to my lab. Forty-two steps. I counted them twice."),
            new RadioBeat(0.4f, "ASHA", "There's a page of his diary on your floor! One of them carried it. Pick it up.", "Diary",
                "DINESH", "Day 13. I bit my tongue and felt nothing. Asha says it's the drug. I don't think so."),
            new RadioBeat(0.85f, "ASHA", "I read his notes every night. I kept telling myself he was fine."),
        },
        // 15 It's Learning
        new[]
        {
            new RadioBeat(0.2f, "ASHA", "Two brutes in one wave. Last week there were none."),
            new RadioBeat(0.55f, "ASHA", "It changes faster in big groups. Your signal makes the biggest group in the city."),
            new RadioBeat(0.85f, "MIRA", "Asha, you said this was safe. You promised!"),
        },
        // 16 The Warden
        new[]
        {
            new RadioBeat(0.15f, "ASHA", "The warden guarded Lab B7's door. He's the size of a car now."),
            new RadioBeat(0.5f, "ASHA", "He's slowing. Whatever you're doing, do more of it."),
            new RadioBeat(0.85f, "ASHA", "Dinesh's tracker just moved. Finish this. Fast."),
        },
        // 17 Everything Comes
        new[]
        {
            new RadioBeat(0.2f, "ASHA", "The crowd behind him is twelve streets long. He's walking at the front."),
            new RadioBeat(0.55f, "MIRA", "I'm on the radio now. I'm not hanging up. Ever."),
            new RadioBeat(0.85f, "MIRA", "You taught me to count when I'm scared. One. Two. Three..."),
        },
        // 18 Don't Look Down
        new[]
        {
            new RadioBeat(0.2f, "MIRA", "Remember the bike? You let go and didn't tell me. I didn't fall."),
            new RadioBeat(0.5f, "ASHA", "Dinesh is five streets away. Four."),
            new RadioBeat(0.8f, "MIRA", "Don't look down. Don't look down."),
        },
        // 19 Last Supplies
        new[]
        {
            new RadioBeat(0.2f, "ASHA", "The army dropped crates near you. Look for the green ammo cans."),
            new RadioBeat(0.55f, "MIRA", "If anything happens, I'm keeping your bike. Just so you know."),
            new RadioBeat(0.85f, "ASHA", "He's on your street. He's stopped. He's looking at your window."),
        },
        // 20 Patient Zero
        new[]
        {
            new RadioBeat(0.15f, "ASHA", "Dinesh, if any part of you is still in there: I'm so sorry."),
            new RadioBeat(0.5f, "MIRA", "Karki Sir, you gave us biscuits. You laughed at Suraj's jokes. Please stop."),
            new RadioBeat(0.85f, "ASHA", "He's weakening. Let him go. Let him rest."),
        },
        // 21 Trial Two
        new[]
        {
            new RadioBeat(0.2f, "ASHA", "See the vests? Body shots just bounce. Go for the cracked visors."),
            new RadioBeat(0.55f, "SURAJ", "Grenades work too. I'm not saying throw them all. I'm saying throw most of them."),
            new RadioBeat(0.85f, "ASHA", "Their vests break if you keep at it. Don't run out of patience before they run out of vest."),
        },
        // 22 Swollen
        new[]
        {
            new RadioBeat(0.2f, "ASHA", "The swollen ones burst when they die. Shoot them before they reach you."),
            new RadioBeat(0.5f, "SURAJ", "Pro tip: wait until one's standing in a crowd. Then pop it."),
            new RadioBeat(0.85f, "ASHA", "Almost there. Keep your distance. Keep breathing."),
        },
        // 23 The Choir
        new[]
        {
            new RadioBeat(0.2f, "MIRA", "Hear that? That high one. Find it before it finishes."),
            new RadioBeat(0.5f, "SURAJ", "Asha's notes say they sang in a choir. That's the worst thing I've ever read."),
            new RadioBeat(0.85f, "MIRA", "It's going quiet. I think you're winning. Don't stop."),
        },
        // 24 The Commander
        new[]
        {
            new RadioBeat(0.15f, "ASHA", "His vest is three times as thick. Head, or grenades. Nothing else will do."),
            new RadioBeat(0.5f, "SURAJ", "He used to give speeches about bravery. Let's see him be brave now."),
            new RadioBeat(0.85f, "ASHA", "His armour's gone. Finish it. Then we all go home."),
        },
    };

    public static RadioBeat[] ForLevel(int index) => index >= 0 && index < Levels.Length ? Levels[index] : null;

    public static string ItemName(string key)
    {
        switch (key)
        {
            case "Keycard": return "Halden keycard";
            case "AcidSample": return "Acid specimen";
            case "Diary": return "Dinesh's diary";
            default: return key;
        }
    }
}
