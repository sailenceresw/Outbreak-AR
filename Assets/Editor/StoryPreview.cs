using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Renders the story scenes to pictures without a phone, to check sets, casting and framing.
// Unity.exe -batchmode -quit -projectPath . -executeMethod StoryPreview.RenderAll
// Pictures go to Logs/StoryPreview, one per line of every scene.
public static class StoryPreview
{
    const int Width = 900, Height = 405;

    [MenuItem("Tools/Outbreak/Preview Story Scenes")]
    public static void RenderAll()
    {
        string folder = "Logs/StoryPreview";
        Directory.CreateDirectory(folder);
        for (int level = 0; level < StoryScript.Count; level++)
        {
            Render(StoryScript.Opening(level), folder + "/" + (level + 1).ToString("00") + "a");
            StoryScene closing = StoryScript.Closing(level);
            if (closing != null) Render(closing, folder + "/" + (level + 1).ToString("00") + "b");
        }
        Render(StoryScript.Ending(), folder + "/21");
        foreach (StoryChoice choice in StoryChoices.All)
        {
            Render(choice.scene, folder + "/choice-" + choice.id);
            if (choice.firstAnswer != null) Render(choice.firstAnswer, folder + "/choice-" + choice.id + "-first");
            if (choice.secondAnswer != null) Render(choice.secondAnswer, folder + "/choice-" + choice.id + "-second");
        }
        for (int i = 0; i < StoryChoices.EndingCount; i++)
        {
            StoryScene asked = StoryChoices.Unanswered((StoryEnding)i);
            if (asked != null) Render(asked, folder + "/asked-" + (StoryEnding)i);
            Render(StoryChoices.Scene((StoryEnding)i, "You"), folder + "/ending-" + (StoryEnding)i);
        }
        Debug.Log("StoryPreview: done");
    }

    static void Render(StoryScene scene, string path)
    {
        if (scene.Sound != null && Resources.Load<AudioClip>("StorySounds/" + scene.Sound) == null)
            Debug.LogError("StoryPreview: no sound " + scene.Sound);
        for (int i = 0; i < scene.lines.Count; i++)
        {
            if (!scene.lines[i].silence && Resources.Load<AudioClip>("StoryVoices/" + scene.lines[i].voice) == null)
                Debug.LogError("StoryPreview: no recording for " + scene.lines[i].voice + ": " + scene.lines[i].text);
            Shoot(scene, i, i == 0 ? 0.7f : 1.7f + i * 3f, path + (i + 1) + ".png");
            // people on the run need a second look
            if (i == 0 && (scene.panic || scene.rush)) Shoot(scene, i, 1.7f, path + "1-later.png");
        }
    }

    // Films one line, this many seconds into the scene. Every picture gets a stage of its own: bodies are
    // only fitted to their bones once a frame, and all of this happens in one.
    static void Shoot(StoryScene scene, int line, float time, string file)
    {
        StoryStage stage = StoryStage.Create(scene);
        RenderTexture target = new RenderTexture(Width, Height, 24) { antiAliasing = 2 };
        stage.View.targetTexture = target;
        for (int i = 0; i <= line; i++)
        {
            if (scene.lines[i].silence) stage.Hold(i > 0 ? StoryScript.CharacterFor(scene.lines[i - 1].speaker) : null);
            else stage.Frame(StoryScript.CharacterFor(scene.lines[i].speaker));
        }
        foreach (StoryActor actor in stage.GetComponentsInChildren<StoryActor>()) actor.Pose(time);
        stage.Reframe();
        RenderTexture.active = target;
        GL.Clear(true, true, Color.black);
        RenderTexture.active = null;
        stage.View.Render();
        RenderTexture.active = target;
        Texture2D picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        File.WriteAllBytes(file, picture.EncodeToPNG());
        Object.DestroyImmediate(picture);
        RenderTexture.active = null;
        stage.View.targetTexture = null;
        Object.DestroyImmediate(stage.gameObject);
        Object.DestroyImmediate(target);
    }
}
