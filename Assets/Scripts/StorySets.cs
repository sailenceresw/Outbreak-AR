using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Lamp = StoryStage.Lamp;
using Mark = StoryStage.Mark;

// The seven places the story happens in, built from boxes, cylinders and the game's own room textures.
// Everything of one material becomes one mesh, so a whole set draws in about ten calls.
public class StorySets
{
    readonly StoryStage stage;
    readonly Shader shader;
    readonly StoryScene scene;
    readonly List<Object> owned = new List<Object>();
    readonly Dictionary<Material, List<CombineInstance>> pieces = new Dictionary<Material, List<CombineInstance>>();
    static readonly Dictionary<PrimitiveType, Mesh> shapes = new Dictionary<PrimitiveType, Mesh>();

    public StorySets(StoryStage stage, Shader shader, StoryScene scene)
    {
        this.stage = stage;
        this.shader = shader;
        this.scene = scene;
    }

    // returns where the cast stands, in the order they're listed
    public Mark[] Build()
    {
        Mark[] marks;
        switch (scene.place)
        {
            case StoryPlace.RadioRoom: marks = RadioRoom(); break;
            case StoryPlace.ScienceLab: marks = ScienceLab(); break;
            case StoryPlace.Corridor: marks = Corridor(); break;
            case StoryPlace.Roof: marks = Roof(); break;
            case StoryPlace.LabB7: marks = LabB7(); break;
            case StoryPlace.Helicopter: marks = Helicopter(); break;
            default: marks = Street(); break;
        }
        Assemble();
        return marks;
    }

    // ---------- Street ----------

    Mark[] Street()
    {
        bool wild = scene.panic || scene.rush;
        // something big is burning at the far end when the town is running
        if (wild) stage.Atmosphere(new Color(0.17f, 0.062f, 0.025f), 0.022f, new Color(0.13f, 0.14f, 0.19f), new Color(0.07f, 0.045f, 0.035f));
        else stage.Atmosphere(new Color(0.035f, 0.05f, 0.075f), 0.035f, new Color(0.13f, 0.17f, 0.24f), new Color(0.05f, 0.045f, 0.05f));
        Material road = Painted("Floor", new Color(0.32f, 0.34f, 0.38f), 3f, 0.35f);
        Material brick = Painted("Wall", new Color(0.3f, 0.29f, 0.32f), 3.5f);
        Material dark = Plain(new Color(0.035f, 0.037f, 0.045f), 0.3f);
        Material rust = Painted("Metal", new Color(0.4f, 0.3f, 0.26f), 1.5f, 0.3f);
        Material lit = Glowing(new Color(1f, 0.7f, 0.35f), 1.1f);

        Box(road, new Vector3(0f, -0.05f, 18f), new Vector3(24f, 0.1f, 50f));
        for (int side = -1; side <= 1; side += 2)
        {
            Box(brick, new Vector3(side * 5f, 0.06f, 18f), new Vector3(3f, 0.12f, 50f));
            for (int i = 0; i < 6; i++)
            {
                float height = 7f + Hash(i, side) * 7f;
                float z = 2f + i * 7f;
                Box(brick, new Vector3(side * 9.2f, height * 0.5f, z), new Vector3(6f, height, 6.7f));
                for (int window = 0; window < 6; window++)
                {
                    // most of the street has gone dark
                    Material glass = Hash(i * 7 + window, side + 3) > 0.86f ? lit : dark;
                    Box(glass, new Vector3(side * 6.19f, 2f + window / 2 * 2.5f, z - 1.5f + window % 2 * 3f), new Vector3(0.06f, 1.4f, 1.1f));
                }
            }
            for (int i = 0; i < 3; i++)
            {
                Pole(dark, new Vector3(side * 3.8f, 2.6f, 5f + i * 11f), 0.06f, 5.2f);
                Box(dark, new Vector3(side * 3.2f, 5.2f, 5f + i * 11f), new Vector3(1.3f, 0.08f, 0.14f));
            }
        }
        Car(rust, dark, new Vector3(2.6f, 0f, 6.5f), 24f);
        Car(rust, dark, new Vector3(-2.7f, 0f, 12.5f), -12f);
        Box(Glowing(new Color(1f, 0.42f, 0.1f), 2.2f), new Vector3(-2.4f, 1.15f, 11.7f), new Vector3(0.9f, 0.25f, 0.6f), 20f);

        stage.Lamps(
            new Lamp { position = new Vector3(-2.4f, 1.9f, 11f), reach = 15f, color = new Color(3.2f, 1.35f, 0.4f), flicker = 2 },
            wild
                ? new Lamp { position = new Vector3(3.4f, 2.6f, 3.5f), reach = 12f, color = new Color(2.6f, 1.1f, 3f), flicker = 3 }
                : new Lamp { position = new Vector3(3f, 4.9f, 5f), reach = 11f, color = new Color(1.5f, 1.2f, 0.8f), flicker = 1 },
            new Lamp { position = new Vector3(-4f, 9f, 24f), reach = 30f, color = new Color(0.7f, 0.95f, 1.5f) },
            new Lamp { position = new Vector3(1.1f, 2.2f, -0.6f), reach = wild ? 10f : 7.5f, color = wild ? new Color(1.9f, 1.75f, 1.6f) : new Color(1.15f, 1.3f, 1.55f) });

        // when Dinesh comes, he comes alone
        if (wild) StreetPanic();
        else if (scene.cast.Length == 0)
        {
            stage.Corpse(ZombieType.Boss, new Vector3(0.35f, 0f, 5.2f), 172f, 1f, "Z_Walk_InPlace", true);
            stage.Corpse(ZombieType.Runner, new Vector3(-0.95f, 0f, 6.8f), 188f, 1f, "Z_Walk1_InPlace 0", true);
            stage.Corpse(ZombieType.Boss, new Vector3(-0.2f, 0f, 9.5f), 184f, 1.05f, "Z_Walk1_InPlace 0", true);
            stage.Corpse(ZombieType.Runner, new Vector3(1.3f, 0f, 10.5f), 176f, 1f, "Z_Walk_InPlace", true);
        }
        if (wild) stage.Wide(new Vector3(0.1f, 1.25f, 0.6f), new Vector3(-0.1f, 1.1f, 6f), new Vector3(0f, 0.02f, -0.08f), 1.6f);
        else stage.Wide(new Vector3(0.2f, 1.45f, -0.6f), new Vector3(0f, 1.05f, 6f), new Vector3(0f, 0.03f, -0.05f));
        return new[] { new Mark { position = new Vector3(0f, 0f, 4.6f), turn = 180f } };
    }

    // the town empties past the camera with the dead at its heels; lanes keep clear of the two cars
    void StreetPanic()
    {
        if (scene.panic)
        {
            stage.Fleeing(0, "run_fast_01", new Vector3(-0.5f, 0f, 24f), new Vector3(-1.4f, 0f, -2.6f), 4.9f, 16.5f, true);
            stage.Fleeing(2, "run_fast_01", new Vector3(0.1f, 0f, 24f), new Vector3(1.15f, 0f, -2.6f), 5.2f, 15f, true);
            stage.Fleeing(1, "run_neutral_01", new Vector3(0.2f, 0f, 24f), new Vector3(-0.7f, 0f, -2.6f), 4.3f, 12.5f, true);
            // the ones behind them, already caught up with
            stage.Fleeing(3, "run_fast_01", new Vector3(0.6f, 0f, 24f), new Vector3(0.35f, 0f, -2.6f), 4.7f, 9.5f, true);
            stage.Fleeing(0, "run_neutral_01", new Vector3(-0.3f, 0f, 24f), new Vector3(-1.1f, 0f, -2.6f), 4.4f, 3.5f, true);
            // he won't make it
            stage.Fleeing(3, "run_injured", new Vector3(-1.1f, 0f, 9.4f), new Vector3(-2.3f, 0f, -2.6f), 2f, 0.6f, false);
        }
        else stage.Chaser(ZombieType.Boss, 1f, new Vector3(0.1f, 0f, 24f), new Vector3(0.95f, 0f, -2.6f), 3.6f, 13f);
        stage.Chaser(ZombieType.Runner, 1f, new Vector3(-0.7f, 0f, 24f), new Vector3(-1.2f, 0f, -2.6f), 4.2f, 8.2f);
        stage.Chaser(ZombieType.Runner, 1f, new Vector3(0.3f, 0f, 24f), new Vector3(0.8f, 0f, -2.6f), 4.5f, 5f);
        stage.Chaser(ZombieType.Boss, 1.05f, new Vector3(-0.1f, 0f, 24f), new Vector3(-0.8f, 0f, -2.6f), 3.8f, 3f);
        // from the ground, as if whoever filmed this had fallen
        stage.Cut(new Vector3(0.5f, 0.42f, 0.4f), new Vector3(-0.15f, 1.15f, 7f), new Vector3(0f, 0.02f, -0.06f));
    }

    void Car(Material body, Material glass, Vector3 at, float turn)
    {
        Quaternion spin = Quaternion.Euler(0f, turn, 0f);
        Box(body, at + new Vector3(0f, 0.62f, 0f), new Vector3(1.75f, 0.6f, 4.2f), turn);
        Box(glass, at + spin * new Vector3(0f, 1.15f, -0.2f), new Vector3(1.5f, 0.5f, 2.1f), turn);
        Box(body, at + spin * new Vector3(0f, 1.42f, -0.2f), new Vector3(1.5f, 0.06f, 2f), turn);
        for (int i = 0; i < 4; i++)
        {
            Vector3 wheel = new Vector3(i % 2 == 0 ? -0.85f : 0.85f, 0.32f, i < 2 ? -1.35f : 1.35f);
            Wheel(glass, at + spin * wheel, 0.32f, 0.2f, turn);
        }
    }

    // ---------- Dr Rai's radio room ----------

    // a desk of radios, screens and one good lamp
    Mark[] RadioRoom()
    {
        stage.Atmosphere(new Color(0.03f, 0.035f, 0.04f), 0.02f, new Color(0.15f, 0.18f, 0.21f), new Color(0.07f, 0.06f, 0.05f));
        // the back wall ends up at z = 3
        Room(4.4f, 4.6f, 2.8f, new Color(0.42f, 0.46f, 0.48f), new Color(0.38f, 0.36f, 0.34f));
        Material metal = Painted("Metal", new Color(0.4f, 0.43f, 0.46f), 1.2f, 0.4f);
        Material dark = Plain(new Color(0.05f, 0.055f, 0.06f), 0.4f);
        Material paper = Plain(new Color(0.75f, 0.72f, 0.62f), 0f);
        Material green = Glowing(new Color(0.25f, 0.95f, 0.5f), 0.9f);
        Material amber = Glowing(new Color(1f, 0.6f, 0.18f), 1.6f);
        Material red = Glowing(new Color(1f, 0.12f, 0.08f), 2f);

        Box(metal, new Vector3(0f, 0.76f, 2.55f), new Vector3(3.2f, 0.06f, 0.8f));
        for (int side = -1; side <= 1; side += 2) Box(metal, new Vector3(side * 1.5f, 0.37f, 2.55f), new Vector3(0.08f, 0.74f, 0.7f));
        for (int i = 0; i < 3; i++)
        {
            float x = -1.1f + i * 1.1f;
            Box(dark, new Vector3(x, 1.06f, 2.68f), new Vector3(0.72f, 0.5f, 0.34f));
            if (i == 1)
            {
                Box(amber, new Vector3(x, 1.18f, 2.5f), new Vector3(0.5f, 0.1f, 0.02f));
                for (int knob = 0; knob < 4; knob++) Box(metal, new Vector3(x - 0.24f + knob * 0.16f, 0.95f, 2.49f), new Vector3(0.07f, 0.07f, 0.05f));
                Pole(metal, new Vector3(x + 0.3f, 1.75f, 2.7f), 0.012f, 1f);
            }
            else
            {
                Box(green, new Vector3(x, 1.08f, 2.5f), new Vector3(0.62f, 0.38f, 0.02f));
                for (int line = 0; line < 4; line++) Box(dark, new Vector3(x - 0.05f * line, 0.96f + line * 0.08f, 2.485f), new Vector3(0.42f - 0.06f * line, 0.022f, 0.01f));
            }
        }
        // a wall of pinned notes: she has been at this for days
        for (int i = 0; i < 11; i++)
        {
            Vector3 at = new Vector3(-1.45f + Hash(i, 1) * 2.9f, 1.62f + Hash(i, 2) * 0.75f, 2.93f + i * 0.004f);
            Box(paper, at, new Vector3(0.2f, 0.27f, 0.01f));
            if (i % 3 == 0) Box(red, at + new Vector3(0f, 0.1f, -0.01f), new Vector3(0.035f, 0.035f, 0.02f));
        }
        Shelf(metal, new Vector3(-1.95f, 0f, 1.2f), 90f);
        Shelf(metal, new Vector3(1.95f, 0f, 0.7f), -90f);
        Pole(dark, new Vector3(0f, 2.55f, 1.3f), 0.012f, 0.5f);
        Box(Glowing(new Color(1f, 0.85f, 0.6f), 2f), new Vector3(0f, 2.28f, 1.3f), new Vector3(0.34f, 0.05f, 0.34f));

        stage.Lamps(
            new Lamp { position = new Vector3(0.7f, 2.3f, 0.1f), reach = 5f, color = new Color(1.7f, 1.35f, 0.95f) },
            new Lamp { position = new Vector3(-1.1f, 1.2f, 2.1f), reach = 3.2f, color = new Color(0.3f, 1.3f, 0.65f), flicker = 1 },
            new Lamp { position = new Vector3(1.6f, 1.5f, 2.2f), reach = 3.4f, color = new Color(1.5f, 0.7f, 0.25f) },
            new Lamp { position = new Vector3(-1.4f, 1.7f, -1.2f), reach = 4.5f, color = new Color(0.45f, 0.6f, 0.8f) });
        stage.Wide(new Vector3(-0.35f, 1.5f, -1.5f), new Vector3(0.05f, 1.25f, 1.6f), new Vector3(0.03f, 0f, 0.05f));
        return new[]
        {
            new Mark { position = new Vector3(0.2f, 0f, 1.25f), turn = 178f },
            new Mark { position = new Vector3(-0.46f, 0f, 1.95f), turn = 164f },
        };
    }

    void Shelf(Material metal, Vector3 at, float turn)
    {
        Quaternion spin = Quaternion.Euler(0f, turn, 0f);
        Material[] boxes = new Material[4];
        for (int i = 0; i < boxes.Length; i++) boxes[i] = Plain(Color.HSVToRGB(0.08f + i * 0.14f, 0.3f, 0.24f + (i % 2) * 0.12f), 0.1f);
        for (int level = 0; level < 4; level++)
        {
            Box(metal, at + new Vector3(0f, 0.3f + level * 0.55f, 0f), new Vector3(1.4f, 0.035f, 0.36f), turn);
            for (int i = 0; i < 4; i++)
            {
                float size = 0.16f + Hash(level * 5 + i, (int)turn) * 0.16f;
                Box(boxes[(level + i) % 4], at + spin * new Vector3(-0.5f + i * 0.33f, 0.32f + level * 0.55f + size * 0.5f, 0f), new Vector3(0.24f, size, 0.26f), turn);
            }
        }
        for (int side = -1; side <= 1; side += 2) Box(metal, at + spin * new Vector3(side * 0.7f, 1.05f, 0f), new Vector3(0.035f, 2.1f, 0.36f), turn);
    }

    // ---------- Science lab ----------

    // where the class is hiding: benches piled against the door, the moon through the blinds
    Mark[] ScienceLab()
    {
        stage.Atmosphere(new Color(0.03f, 0.045f, 0.06f), 0.025f, new Color(0.14f, 0.19f, 0.26f), new Color(0.06f, 0.06f, 0.07f));
        // the back wall ends up at z = 4.9
        Room(6.4f, 6.5f, 3f, new Color(0.45f, 0.52f, 0.52f), new Color(0.4f, 0.42f, 0.42f));
        Material wood = Painted("Floor", new Color(0.5f, 0.38f, 0.26f), 1.6f, 0.3f);
        Material metal = Painted("Metal", new Color(0.45f, 0.48f, 0.5f), 1.2f, 0.4f);
        Material board = Plain(new Color(0.05f, 0.13f, 0.1f), 0.1f);
        Material chalk = Plain(new Color(0.75f, 0.8f, 0.76f), 0f);
        Material moon = Glowing(new Color(0.42f, 0.6f, 0.95f), 0.9f);

        // blackboard with the last lesson still on it
        Box(wood, new Vector3(0.4f, 1.75f, 4.87f), new Vector3(3.3f, 1.35f, 0.04f));
        Box(board, new Vector3(0.4f, 1.75f, 4.84f), new Vector3(3.15f, 1.2f, 0.04f));
        for (int i = 0; i < 5; i++) Box(chalk, new Vector3(-0.5f + Hash(i, 5) * 0.5f, 2.15f - i * 0.18f, 4.815f), new Vector3(0.7f + Hash(i, 6) * 0.9f, 0.018f, 0.01f));

        for (int i = 0; i < 2; i++)
        {
            Vector3 at = new Vector3(1.75f, 0f, 1.6f + i * 1.7f);
            Box(wood, at + Vector3.up * 0.88f, new Vector3(2f, 0.07f, 0.75f));
            Box(metal, at + Vector3.up * 0.43f, new Vector3(1.8f, 0.86f, 0.6f));
            for (int bottle = 0; bottle < 4; bottle++)
            {
                Material liquid = Glowing(Color.HSVToRGB(0.12f + Hash(bottle, i) * 0.5f, 0.75f, 0.55f), 0.35f);
                Pole(liquid, at + new Vector3(-0.7f + bottle * 0.36f, 1.02f, 0.1f), 0.045f, 0.2f);
            }
        }
        // the door on the left, barricaded with whatever they could lift
        Box(metal, new Vector3(-3.1f, 1.1f, 2.4f), new Vector3(0.08f, 2.2f, 1.1f));
        Box(wood, new Vector3(-2.65f, 0.75f, 2.2f), new Vector3(0.09f, 1.5f, 1.9f), 8f);
        Box(wood, new Vector3(-2.35f, 0.42f, 2.7f), new Vector3(0.7f, 0.08f, 1.8f), -20f);
        Box(metal, new Vector3(-2.3f, 0.7f, 1.9f), new Vector3(0.5f, 0.5f, 0.5f), 30f);
        for (int i = 0; i < 7; i++) Box(moon, new Vector3(3.17f, 1.2f + i * 0.19f, 2.6f), new Vector3(0.03f, 0.11f, 2.4f));

        stage.Lamps(
            new Lamp { position = new Vector3(2.5f, 2.1f, 2.2f), reach = 7f, color = new Color(0.85f, 1.25f, 2f) },
            new Lamp { position = new Vector3(-0.2f, 1.5f, -0.9f), reach = 4.6f, color = new Color(1.25f, 1f, 0.75f) },
            new Lamp { position = new Vector3(-2.4f, 2.3f, 3.6f), reach = 4f, color = new Color(1.1f, 0.25f, 0.15f), flicker = 1 },
            new Lamp { position = new Vector3(0.5f, 2.7f, 4f), reach = 4.5f, color = new Color(0.4f, 0.55f, 0.6f) });
        if (scene.panic)
        {
            // one holds the door, two have stopped looking at it
            stage.Bystander(2, "knock_door", new Vector3(-1.95f, 0f, 2.75f), 262f);
            stage.Bystander(0, "crouch_idle", new Vector3(-1.05f, 0f, 3.9f), 150f);
            stage.Bystander(3, "idle_nervous_01", new Vector3(-0.15f, 0f, 3.8f), 205f);
        }
        stage.Wide(new Vector3(-0.1f, 1.35f, -1.7f), new Vector3(-0.15f, 1.2f, 2f), new Vector3(0.02f, 0f, 0.06f), scene.panic ? 0.7f : 0f);
        return new[]
        {
            new Mark { position = new Vector3(0.2f, 0f, 1.35f), turn = 184f },
            new Mark { position = new Vector3(-0.7f, 0f, 2.05f), turn = 165f },
        };
    }

    // ---------- School corridor ----------

    // lockers all the way down, and the dead at the far end
    Mark[] Corridor()
    {
        stage.Atmosphere(new Color(0.03f, 0.04f, 0.045f), 0.05f, new Color(0.13f, 0.16f, 0.18f), new Color(0.06f, 0.06f, 0.06f));
        Material floor = Painted("Floor", new Color(0.4f, 0.44f, 0.46f), 1.5f, 0.6f);
        Material wall = Painted("Wall", new Color(0.4f, 0.45f, 0.43f), 3f);
        Material locker = Painted("Metal", new Color(0.24f, 0.38f, 0.46f), 1.2f, 0.4f);
        Material dark = Plain(new Color(0.04f, 0.045f, 0.05f), 0.3f);
        Material tube = Glowing(new Color(0.8f, 0.95f, 1f), 1.8f);
        Material exit = Glowing(new Color(0.15f, 1f, 0.4f), 1.6f);
        Material paper = Plain(new Color(0.65f, 0.65f, 0.6f), 0f);

        Box(floor, new Vector3(0f, -0.05f, 7f), new Vector3(3.2f, 0.1f, 20f));
        Box(wall, new Vector3(0f, 2.85f, 7f), new Vector3(3.2f, 0.1f, 20f));
        for (int side = -1; side <= 1; side += 2)
        {
            Box(wall, new Vector3(side * 1.6f, 1.4f, 7f), new Vector3(0.1f, 2.8f, 20f));
            for (int i = 0; i < 22; i++)
            {
                // gaps where the classroom doors are
                if (i % 8 == 5 || i % 8 == 6) continue;
                float ajar = Hash(i, side) > 0.85f ? 0.12f : 0f;
                Box(locker, new Vector3(side * (1.38f - ajar), 0.95f, -1.2f + i * 0.52f), new Vector3(0.36f, 1.8f, 0.5f));
                Box(dark, new Vector3(side * (1.195f - ajar), 1.55f, -1.2f + i * 0.52f), new Vector3(0.02f, 0.18f, 0.28f));
            }
        }
        for (int i = 0; i < 4; i++) Box(i == 1 ? dark : tube, new Vector3(0f, 2.77f, 1.2f + i * 3.4f), new Vector3(0.22f, 0.05f, 1.2f));
        Box(exit, new Vector3(0f, 2.5f, 10.9f), new Vector3(0.7f, 0.2f, 0.05f));
        for (int i = 0; i < 14; i++) Box(paper, new Vector3(-1f + Hash(i, 8) * 2f, 0.004f, Hash(i, 9) * 8f), new Vector3(0.21f, 0.005f, 0.29f), Hash(i, 4) * 180f);
        // the far doors, shut on whatever else is out there
        Box(wall, new Vector3(0f, 1.4f, 11.4f), new Vector3(3.2f, 2.8f, 0.1f));
        for (int side = -1; side <= 1; side += 2) Box(locker, new Vector3(side * 0.48f, 1.1f, 11.32f), new Vector3(0.92f, 2.2f, 0.06f));
        // a locker tipped across the way
        Box(locker, new Vector3(0f, 0.45f, 8.9f), new Vector3(2.6f, 0.9f, 0.45f), 7f);
        stage.Corpse(ZombieType.Boss, new Vector3(0.45f, 0f, 9.6f), 182f, 1f, "Attack", false);
        stage.Corpse(ZombieType.Runner, new Vector3(-0.4f, 0f, 10.2f), 176f, 1f, "Z_Walk_InPlace", false);

        stage.Lamps(
            new Lamp { position = new Vector3(0.1f, 2.5f, 0f), reach = 5.5f, color = new Color(1.1f, 1.3f, 1.4f) },
            new Lamp { position = new Vector3(0f, 2.5f, 8.2f), reach = 6f, color = new Color(1.2f, 1.6f, 1.6f), flicker = 1 },
            // the fire alarm, when it's that kind of night
            scene.panic
                ? new Lamp { position = new Vector3(-1f, 2.4f, 4.6f), reach = 7f, color = new Color(3.4f, 0.4f, 0.25f), flicker = 4 }
                : new Lamp { position = new Vector3(0.9f, 1.3f, -1.6f), reach = 4f, color = new Color(0.9f, 0.65f, 0.45f) },
            new Lamp { position = new Vector3(0f, 2.2f, 10.7f), reach = 4f, color = new Color(0.2f, 1.6f, 0.6f) });
        if (scene.panic)
        {
            // the last of the class, past the others and away
            stage.Fleeing(0, "run_fast_01", new Vector3(-0.8f, 0f, 8.3f), new Vector3(-0.95f, 0f, -3f), 4.6f, 4.2f, false);
            stage.Fleeing(3, "run_fast_01", new Vector3(0.75f, 0f, 8.3f), new Vector3(0.95f, 0f, -3f), 4.8f, 3.2f, false);
            stage.Fleeing(1, "run_neutral_01", new Vector3(-0.6f, 0f, 8.3f), new Vector3(-0.98f, 0f, -3f), 3.9f, 0f, false);
            stage.Fleeing(2, "run_injured", new Vector3(0.7f, 0f, 8.3f), new Vector3(0.95f, 0f, -3f), 2.1f, 0f, false);
        }
        stage.Wide(new Vector3(0.25f, 1.45f, -1.9f), new Vector3(-0.05f, 1.2f, 3f), new Vector3(0f, 0f, 0.07f), scene.panic ? 1f : 0f);
        return new[]
        {
            new Mark { position = new Vector3(0.28f, 0f, 1.15f), turn = 186f },
            new Mark { position = new Vector3(-0.5f, 0f, 1.75f), turn = 166f },
        };
    }

    // ---------- School roof ----------

    // over the dark town; the kids' last stop before the helicopters
    Mark[] Roof()
    {
        if (scene.dawn) stage.Atmosphere(new Color(0.72f, 0.45f, 0.32f), 0.012f, new Color(0.42f, 0.38f, 0.42f), new Color(0.24f, 0.17f, 0.15f));
        else stage.Atmosphere(new Color(0.03f, 0.045f, 0.08f), 0.012f, new Color(0.12f, 0.17f, 0.27f), new Color(0.05f, 0.05f, 0.06f));
        Material gravel = Painted("Floor", new Color(0.42f, 0.43f, 0.45f), 2f);
        Material wall = Painted("Wall", new Color(0.42f, 0.42f, 0.45f), 2.5f);
        Material metal = Painted("Metal", new Color(0.48f, 0.5f, 0.52f), 1.4f, 0.4f);
        Material tower = Plain(scene.dawn ? new Color(0.2f, 0.15f, 0.17f) : new Color(0.04f, 0.05f, 0.075f), 0f);
        Material window = Glowing(new Color(1f, 0.72f, 0.4f), 0.9f);

        Box(gravel, new Vector3(0f, -0.05f, 3f), new Vector3(12f, 0.1f, 12f));
        Box(wall, new Vector3(0f, 0.45f, 6.6f), new Vector3(12f, 0.9f, 0.25f));
        Box(metal, new Vector3(0f, 0.93f, 6.6f), new Vector3(12f, 0.06f, 0.35f));
        // the stairwell they came up, its door wedged shut
        Box(wall, new Vector3(-3.4f, 1.3f, 4.4f), new Vector3(2.2f, 2.6f, 2.4f));
        Box(metal, new Vector3(-2.27f, 1.05f, 4.3f), new Vector3(0.06f, 2.05f, 0.95f));
        Box(metal, new Vector3(-2.1f, 0.6f, 4.2f), new Vector3(0.07f, 1.4f, 0.12f), 30f);
        Box(metal, new Vector3(2.5f, 0.5f, 4.7f), new Vector3(1.4f, 1f, 1f), 12f);
        Pole(metal, new Vector3(1.55f, 1.8f, 5.6f), 0.03f, 3.6f);
        Box(Glowing(new Color(1f, 0.1f, 0.07f), 2.5f), new Vector3(1.55f, 3.62f, 5.6f), new Vector3(0.09f, 0.09f, 0.09f));

        for (int i = 0; i < 26; i++)
        {
            float x = -30f + i * 2.4f + Hash(i, 2) * 1.5f;
            float z = 26f + Hash(i, 3) * 26f;
            float height = 7f + Hash(i, 5) * 13f;
            Box(tower, new Vector3(x, height * 0.5f - 9f, z), new Vector3(2.4f + Hash(i, 7) * 2f, height, 3f));
            if (Hash(i, 11) > 0.55f) Box(window, new Vector3(x - 0.4f, height - 10.5f - Hash(i, 6) * 3f, z - 1.55f), new Vector3(0.3f, 0.35f, 0.05f));
        }
        if (scene.dawn)
        {
            Ball(Glowing(new Color(1f, 0.78f, 0.45f), 4f), new Vector3(3.5f, 5.5f, 60f), 3f);
            stage.Lamps(
                new Lamp { position = new Vector3(4f, 4f, 7.5f), reach = 16f, color = new Color(2.6f, 1.6f, 0.95f) },
                new Lamp { position = new Vector3(-1.2f, 2.3f, -1.8f), reach = 7f, color = new Color(1.1f, 0.95f, 0.95f) },
                new Lamp { position = new Vector3(2f, 2f, -0.5f), reach = 5f, color = new Color(1f, 0.65f, 0.4f) },
                new Lamp { position = new Vector3(0f, 7f, 3f), reach = 12f, color = new Color(0.4f, 0.35f, 0.45f) });
        }
        else
        {
            Ball(Glowing(new Color(0.85f, 0.92f, 1f), 1.6f), new Vector3(-6.5f, 19f, 62f), 2.1f);
            stage.Lamps(
                new Lamp { position = new Vector3(-3.2f, 5f, 7f), reach = 15f, color = new Color(0.95f, 1.3f, 2.1f) },
                new Lamp { position = new Vector3(0.8f, 1.7f, -1.4f), reach = 5.5f, color = new Color(1.15f, 0.95f, 0.75f) },
                new Lamp { position = new Vector3(1.55f, 3.5f, 5.4f), reach = 5f, color = new Color(1.8f, 0.2f, 0.12f), flicker = 1 },
                new Lamp { position = new Vector3(-1.7f, 1.2f, 0f), reach = 4f, color = new Color(0.3f, 0.45f, 0.75f) });
        }
        if (scene.panic)
        {
            // they got out; the stairwell door still has to hold
            stage.Bystander(3, "knock_door", new Vector3(-1.72f, 0f, 4.35f), 268f);
            stage.Bystander(0, "crouch_idle", new Vector3(1.35f, 0f, 3.7f), 205f);
            stage.Fleeing(1, "run_neutral_01", new Vector3(-1.5f, 0f, 5.6f), new Vector3(3.4f, 0f, 2.6f), 3.4f, 0f, false);
        }
        stage.Wide(new Vector3(0f, 1.4f, -1.8f), new Vector3(0f, 1.42f, 3f), new Vector3(0.05f, 0.01f, 0.03f), scene.panic ? 0.6f : 0f);
        bool crowded = scene.cast.Length > 2;
        return new[]
        {
            new Mark { position = new Vector3(crowded ? 0.04f : 0.32f, 0f, 1.35f), turn = crowded ? 180f : 190f },
            new Mark { position = new Vector3(crowded ? -0.52f : -0.42f, 0f, crowded ? 1.95f : 1.6f), turn = 168f },
            new Mark { position = new Vector3(0.58f, 0f, 2.15f), turn = 194f },
        };
    }

    // ---------- Lab B7 ----------

    // under the school, where the trial ran
    Mark[] LabB7()
    {
        stage.Atmosphere(new Color(0.025f, 0.045f, 0.04f), 0.035f, new Color(0.12f, 0.18f, 0.17f), new Color(0.05f, 0.07f, 0.06f));
        Material panel = Painted("Metal", new Color(0.42f, 0.5f, 0.5f), 1.8f, 0.45f);
        Material floor = Painted("Floor", new Color(0.36f, 0.42f, 0.42f), 1.8f, 0.6f);
        Material dark = Plain(new Color(0.045f, 0.055f, 0.055f), 0.4f);
        Material steel = Painted("Metal", new Color(0.62f, 0.66f, 0.68f), 1f, 0.6f);
        Material sheet = Plain(new Color(0.6f, 0.64f, 0.62f), 0f);
        Material screen = Glowing(new Color(0.3f, 0.9f, 0.85f), 1f);
        Material strip = Glowing(new Color(0.75f, 1f, 0.92f), 1.8f);
        Material blood = Plain(new Color(0.16f, 0.015f, 0.012f), 0.8f);

        Box(floor, new Vector3(0f, -0.05f, 2f), new Vector3(6f, 0.1f, 9f));
        Box(panel, new Vector3(0f, 3.05f, 2f), new Vector3(6f, 0.1f, 9f));
        Box(panel, new Vector3(0f, 1.5f, 6f), new Vector3(6f, 3f, 0.1f));
        for (int side = -1; side <= 1; side += 2)
        {
            Box(panel, new Vector3(side * 3f, 1.5f, 2f), new Vector3(0.1f, 3f, 9f));
            Box(strip, new Vector3(side * 1.6f, 2.98f, 2.2f), new Vector3(0.12f, 0.04f, 5f));
            for (int i = 0; i < 4; i++) Box(dark, new Vector3(side * 2.93f, 1.5f, -0.6f + i * 1.8f), new Vector3(0.05f, 3f, 0.06f));
        }
        // the cell at the back: its door hangs open once whatever was inside has gone
        Box(dark, new Vector3(0f, 1.25f, 5.92f), new Vector3(2.2f, 2.5f, 0.06f));
        for (int i = 0; i < 9; i++)
        {
            bool doorway = i > 2 && i < 6 && !scene.monster;
            if (!doorway) Pole(steel, new Vector3(-1.2f + i * 0.3f, 1.25f, 4.75f), 0.025f, 2.5f);
        }
        Box(steel, new Vector3(0f, 2.52f, 4.75f), new Vector3(2.6f, 0.1f, 0.1f));
        // monitors and a drip stand
        Box(dark, new Vector3(-2.2f, 0.45f, 2.9f), new Vector3(1.1f, 0.9f, 0.7f), 25f);
        Box(screen, new Vector3(-2.06f, 1.2f, 2.72f), new Vector3(0.62f, 0.42f, 0.04f), 25f);
        Box(screen, new Vector3(2.92f, 1.6f, 2.6f), new Vector3(0.04f, 0.6f, 0.95f));
        Pole(steel, new Vector3(0.85f, 0.95f, 2.3f), 0.015f, 1.9f);
        Box(Glowing(new Color(0.85f, 0.3f, 0.25f), 0.5f), new Vector3(0.85f, 1.72f, 2.24f), new Vector3(0.14f, 0.22f, 0.05f));
        // an empty gurney
        Box(steel, new Vector3(2.05f, 0.72f, 3.3f), new Vector3(0.8f, 0.06f, 2f), -14f);
        Box(sheet, new Vector3(2.05f, 0.8f, 3.3f), new Vector3(0.72f, 0.1f, 1.9f), -14f);
        for (int i = 0; i < 4; i++) Pole(steel, new Vector3(1.75f + (i % 2) * 0.6f, 0.36f, i < 2 ? 2.6f : 4f), 0.02f, 0.72f);
        Box(blood, new Vector3(0.5f, 0.003f, 3.6f), new Vector3(0.7f, 0.004f, 1.6f), 32f);

        // Dinesh's chair stays in the room; empty, it's the last trace of him
        bool dineshHere = System.Array.IndexOf(scene.cast, StoryScript.Dinesh) >= 0;
        if (!scene.monster) Wheelchair(steel, dark, new Vector3(-0.18f, 0f, 1.35f), dineshHere ? 180f : 216f);
        if (scene.monster) stage.Corpse(ZombieType.Boss, new Vector3(0f, 0f, 5.3f), 180f, 1.3f, "Scream", false);

        stage.Lamps(
            new Lamp { position = new Vector3(0.9f, 2.7f, 0.2f), reach = 6f, color = new Color(1.2f, 1.55f, 1.45f) },
            new Lamp { position = new Vector3(0f, 2.2f, 4.2f), reach = 4.5f, color = scene.monster ? new Color(2.2f, 0.4f, 0.25f) : new Color(0.5f, 1.4f, 1.1f), flicker = 1 },
            new Lamp { position = new Vector3(-1.7f, 1.3f, 2f), reach = 3f, color = new Color(0.4f, 1.3f, 1.25f) },
            new Lamp { position = new Vector3(-1f, 1.6f, -1.4f), reach = 4.5f, color = new Color(0.75f, 0.7f, 0.65f) });
        if (scene.monster) stage.Wide(new Vector3(0.1f, 1.35f, 1f), new Vector3(0f, 1.35f, 5f), new Vector3(0f, 0f, 0.09f));
        else stage.Wide(new Vector3(0.15f, 1.35f, -1.5f), new Vector3(0f, scene.cast.Length > 0 ? 1.05f : 0.75f, 2f), new Vector3(0f, 0f, 0.07f));
        return new[]
        {
            new Mark { position = new Vector3(-0.18f, 0f, 1.35f), turn = 180f, pose = StoryPose.Sit },
            new Mark { position = new Vector3(0.48f, 0f, 2.2f), turn = 190f },
        };
    }

    void Wheelchair(Material steel, Material seat, Vector3 at, float turn)
    {
        Quaternion spin = Quaternion.Euler(0f, turn, 0f);
        Box(seat, at + new Vector3(0f, 0.44f, 0f), new Vector3(0.46f, 0.05f, 0.44f), turn);
        Box(seat, at + spin * new Vector3(0f, 0.72f, -0.23f), new Vector3(0.46f, 0.48f, 0.04f), turn);
        for (int side = -1; side <= 1; side += 2)
        {
            Wheel(seat, at + spin * new Vector3(side * 0.29f, 0.3f, -0.12f), 0.3f, 0.03f, turn);
            Wheel(steel, at + spin * new Vector3(side * 0.31f, 0.3f, -0.12f), 0.24f, 0.012f, turn);
            Wheel(seat, at + spin * new Vector3(side * 0.24f, 0.09f, 0.34f), 0.09f, 0.03f, turn);
            Box(steel, at + spin * new Vector3(side * 0.25f, 0.66f, 0f), new Vector3(0.05f, 0.03f, 0.36f), turn);
            Box(steel, at + spin * new Vector3(side * 0.12f, 0.12f, 0.48f), new Vector3(0.16f, 0.02f, 0.18f), turn);
        }
    }

    // ---------- Helicopter ----------

    // the cabin, its door open on the town at sunrise
    Mark[] Helicopter()
    {
        stage.Atmosphere(new Color(0.78f, 0.5f, 0.36f), 0.006f, new Color(0.34f, 0.32f, 0.36f), new Color(0.16f, 0.12f, 0.11f));
        Material hull = Painted("Metal", new Color(0.3f, 0.34f, 0.3f), 1.4f, 0.35f);
        Material dark = Plain(new Color(0.07f, 0.075f, 0.075f), 0.3f);
        Material webbing = Plain(new Color(0.55f, 0.2f, 0.1f), 0f);
        Material town = Plain(new Color(0.24f, 0.17f, 0.17f), 0f);

        Box(hull, new Vector3(0f, -0.05f, 0f), new Vector3(2.6f, 0.1f, 4f));
        Box(hull, new Vector3(0f, 2.05f, 0f), new Vector3(2.6f, 0.1f, 4f));
        for (int side = -1; side <= 1; side += 2) Box(hull, new Vector3(side * 1.3f, 1f, 0f), new Vector3(0.08f, 2f, 4f));
        // the open door behind her, with its frame
        Box(hull, new Vector3(-1.05f, 1f, 1.9f), new Vector3(0.5f, 2.1f, 0.1f));
        Box(hull, new Vector3(1.1f, 1f, 1.9f), new Vector3(0.45f, 2.1f, 0.1f));
        Box(hull, new Vector3(0f, 0.12f, 1.9f), new Vector3(2.2f, 0.3f, 0.1f));
        Box(hull, new Vector3(0f, 1.95f, 1.9f), new Vector3(2.2f, 0.25f, 0.1f));
        Box(dark, new Vector3(0.05f, 0.42f, 1.42f), new Vector3(2.1f, 0.06f, 0.5f));
        for (int i = 0; i < 5; i++) Box(webbing, new Vector3(-0.85f + i * 0.44f, 0.2f, 1.42f), new Vector3(0.05f, 0.42f, 0.4f));
        for (int i = 0; i < 4; i++) Box(webbing, new Vector3(1.24f, 1.2f, -0.6f + i * 0.5f), new Vector3(0.03f, 1.2f, 0.04f));

        for (int i = 0; i < 60; i++)
        {
            float height = 2f + Hash(i, 5) * 6f;
            Box(town, new Vector3(-34f + Hash(i, 1) * 68f, height * 0.5f - 22f, 24f + Hash(i, 2) * 50f), new Vector3(3f, height, 3f), Hash(i, 3) * 90f);
        }
        Box(town, new Vector3(0f, -22f, 50f), new Vector3(140f, 0.2f, 70f));
        Ball(Glowing(new Color(1f, 0.82f, 0.5f), 4f), new Vector3(-7f, 4f, 70f), 3.4f);

        stage.Lamps(
            new Lamp { position = new Vector3(-1.2f, 1.7f, 3.4f), reach = 9f, color = new Color(3f, 1.7f, 0.9f) },
            new Lamp { position = new Vector3(0.5f, 1.6f, -0.7f), reach = 4f, color = new Color(1.05f, 0.95f, 0.95f) },
            new Lamp { position = new Vector3(1f, 1.8f, 0.9f), reach = 2.5f, color = new Color(1.3f, 0.25f, 0.15f) },
            new Lamp { position = new Vector3(-0.9f, 0.9f, -0.2f), reach = 3.5f, color = new Color(0.55f, 0.5f, 0.6f) });
        stage.Wide(new Vector3(0.1f, 1.25f, -1.1f), new Vector3(-0.05f, 1.02f, 2f), new Vector3(0f, 0f, 0.05f), 1f);
        return new[] { new Mark { position = new Vector3(0.15f, 0f, 1.42f), turn = 184f, pose = StoryPose.Sit } };
    }

    // ---------- Building ----------

    // floor, ceiling, back and side walls; the camera stands where the fourth wall would be.
    // The back wall is at z = depth - 1.6.
    void Room(float width, float depth, float height, Color wallColor, Color floorColor)
    {
        Material wall = Painted("Wall", wallColor, 2.6f);
        Material floor = Painted("Floor", floorColor, 2f, 0.3f);
        float back = depth - 1.6f;
        float middle = back - depth * 0.5f - 0.5f;
        float length = depth + 1f;
        Box(floor, new Vector3(0f, -0.05f, middle), new Vector3(width, 0.1f, length));
        Box(wall, new Vector3(0f, height + 0.05f, middle), new Vector3(width, 0.1f, length));
        Box(wall, new Vector3(0f, height * 0.5f, back + 0.05f), new Vector3(width, height, 0.1f));
        for (int side = -1; side <= 1; side += 2)
            Box(wall, new Vector3(side * (width * 0.5f + 0.05f), height * 0.5f, middle), new Vector3(0.1f, height, length));
    }

    // the same number every time for the same place in a set
    static float Hash(int a, int b)
    {
        float value = Mathf.Sin(a * 12.9898f + b * 78.233f) * 437.585453f;
        return value - Mathf.Floor(value);
    }

    // one of the room textures laid on in metres
    Material Painted(string texture, Color color, float metresPerTile, float shine = 0.1f)
    {
        Material material = Plain(color, shine);
        material.SetTexture("_BaseMap", Resources.Load<Texture2D>("Room/" + texture));
        material.SetFloat("_Planar", 1f);
        material.SetFloat("_Tile", metresPerTile);
        return material;
    }

    Material Glowing(Color color, float glow)
    {
        Material material = Plain(color, 0f);
        material.SetFloat("_Glow", glow);
        return material;
    }

    Material Plain(Color color, float shine)
    {
        Material material = new Material(shader);
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Shine", shine);
        owned.Add(material);
        return material;
    }

    static Mesh Shape(PrimitiveType type)
    {
        if (!shapes.TryGetValue(type, out Mesh mesh) || mesh == null)
        {
            GameObject sample = GameObject.CreatePrimitive(type);
            shapes[type] = mesh = sample.GetComponent<MeshFilter>().sharedMesh;
            Discard(sample);
        }
        return mesh;
    }

    void Add(PrimitiveType type, Material material, Vector3 centre, Quaternion turn, Vector3 size)
    {
        if (!pieces.TryGetValue(material, out List<CombineInstance> list)) pieces[material] = list = new List<CombineInstance>();
        list.Add(new CombineInstance { mesh = Shape(type), transform = Matrix4x4.TRS(centre, turn, size) });
    }

    void Box(Material material, Vector3 centre, Vector3 size, float turn = 0f)
    {
        Add(PrimitiveType.Cube, material, centre, Quaternion.Euler(0f, turn, 0f), size);
    }

    void Pole(Material material, Vector3 centre, float radius, float height)
    {
        Add(PrimitiveType.Cylinder, material, centre, Quaternion.identity, new Vector3(radius * 2f, height * 0.5f, radius * 2f));
    }

    void Wheel(Material material, Vector3 centre, float radius, float width, float turn)
    {
        Add(PrimitiveType.Cylinder, material, centre, Quaternion.Euler(0f, turn, 90f), new Vector3(radius * 2f, width * 0.5f, radius * 2f));
    }

    void Ball(Material material, Vector3 centre, float radius)
    {
        Add(PrimitiveType.Sphere, material, centre, Quaternion.identity, Vector3.one * (radius * 2f));
    }

    void Assemble()
    {
        foreach (KeyValuePair<Material, List<CombineInstance>> group in pieces)
        {
            GameObject part = new GameObject("Set");
            part.transform.SetParent(stage.transform, false);
            Mesh mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(group.Value.ToArray(), true, true);
            owned.Add(mesh);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = group.Key;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        pieces.Clear();
    }

    public void Dispose()
    {
        foreach (Object thing in owned) if (thing != null) Discard(thing);
        owned.Clear();
    }

    static void Discard(Object thing)
    {
        if (Application.isPlaying) Object.Destroy(thing);
        else Object.DestroyImmediate(thing);
    }
}
