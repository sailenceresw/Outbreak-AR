using UnityEngine;

// The story's people are drawn with their own shader and lit by lamps their set provides. When one of them stands
// in the player's real room there is no set, so this gives them plain room light.
public static class StoryLight
{
    public static void PlainRoom()
    {
        Shader.SetGlobalVector("_StoryFog", Vector4.zero);
        Shader.SetGlobalVector("_StorySky", new Vector4(0.85f, 0.85f, 0.85f, 1f));
        Shader.SetGlobalVector("_StoryGround", new Vector4(0.4f, 0.4f, 0.4f, 1f));
        Shader.SetGlobalVectorArray("_StoryLightPosition", new Vector4[4]);
        Shader.SetGlobalVectorArray("_StoryLightColor", new Vector4[4]);
        Shader.SetGlobalVectorArray("_StoryFeet", new Vector4[4]);
    }
}
