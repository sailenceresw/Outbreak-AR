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
        Debug.Log("StoryPreview: done");
    }

    static void Render(StoryScene scene, string path)
    {
        StoryStage stage = StoryStage.Create(scene);
        RenderTexture target = new RenderTexture(Width, Height, 24) { antiAliasing = 2 };
        stage.View.targetTexture = target;
        for (int i = 0; i < scene.lines.Count; i++)
        {
            if (Resources.Load<AudioClip>("StoryVoices/" + scene.lines[i].voice) == null)
                Debug.LogError("StoryPreview: no recording for " + scene.lines[i].voice + ": " + scene.lines[i].text);
            bool here = stage.Frame(StoryScript.CharacterFor(scene.lines[i].speaker));
            foreach (StoryActor actor in stage.GetComponentsInChildren<StoryActor>()) actor.Pose(1.5f + i * 2f);
            stage.Reframe();
            RenderTexture.active = target;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = null;
            stage.View.Render();
            RenderTexture.active = target;
            Texture2D picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            File.WriteAllBytes(path + (i + 1) + ".png", picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
        }
        RenderTexture.active = null;
        stage.View.targetTexture = null;
        Object.DestroyImmediate(stage.gameObject);
        Object.DestroyImmediate(target);
    }
}
