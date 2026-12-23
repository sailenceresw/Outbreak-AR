using System.IO;
using UnityEditor;
using UnityEngine;

// The last boss is Dinesh Karki, the chemistry teacher from the story, the trial's first volunteer.
// His story model (Microsoft Rocketbox, MIT licence) is copied to Resources/BossModels with a humanoid rig,
// so the zombies' Mixamo clips play on it, and dressed in pictures made from his own: dead grey skin,
// clouded eyes, bruised sockets, blood down his chin and over his lab coat.
// Unity.exe -batchmode -quit -projectPath . -executeMethod BossSetup.Build
// Pictures of the result go to Logs/BossPreview.
public class BossSetup : AssetPostprocessor
{
    const string Folder = "Assets/Resources/BossModels/";
    const string ModelPath = Folder + "Dinesh.fbx";
    const string StoryModel = "Assets/Resources/StoryCharacters/Dinesh.fbx";
    const string StoryTextures = "Assets/Resources/StoryCharacters/Textures/";
    const string Skin = "m152";

    bool IsBoss => assetPath.StartsWith(Folder);

    void OnPreprocessModel()
    {
        if (!IsBoss) return;
        ModelImporter importer = (ModelImporter)assetImporter;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = false;
        // the face's bones are kept for the eyes and jaw, but nothing here moves the face
        importer.importBlendShapes = false;
        importer.importCameras = importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
    }

    void OnPreprocessTexture()
    {
        if (!IsBoss) return;
        TextureImporter importer = (TextureImporter)assetImporter;
        importer.maxTextureSize = 1024;
        importer.alphaSource = TextureImporterAlphaSource.None;
    }

    [MenuItem("Tools/Outbreak/Set Up Final Boss")]
    public static void Build()
    {
        Directory.CreateDirectory(Folder + "Textures");
        Directory.CreateDirectory(Folder + "Materials");
        if (!File.Exists(ModelPath)) File.Copy(StoryModel, ModelPath);

        string body = Folder + "Textures/" + Skin + "_body_dead.png";
        string head = Folder + "Textures/" + Skin + "_head_dead.png";
        File.WriteAllBytes(body, Zombify(StoryTextures + Skin + "_body_color.png", false));
        File.WriteAllBytes(head, Zombify(StoryTextures + Skin + "_head_color.png", true));
        AssetDatabase.ImportAsset(body);
        AssetDatabase.ImportAsset(head);
        AssetDatabase.ImportAsset(ModelPath);

        Material bodyMaterial = Dress(Skin + "_body", body, StoryTextures + Skin + "_body_normal.png", false);
        Material headMaterial = Dress(Skin + "_head", head, StoryTextures + Skin + "_head_normal.png", false);
        Material hairMaterial = Dress(Skin + "_opacity", StoryTextures + Skin + "_opacity_color.png", null, true);

        ModelImporter model = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), Skin + "_body"), bodyMaterial);
        model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), Skin + "_head"), headMaterial);
        model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), Skin + "_opacity"), hairMaterial);
        model.SaveAndReimport();
        AssetDatabase.SaveAssets();

        Report();
        Preview();
        Debug.Log("BossSetup: done");
    }

    // URP Lit materials saved as assets, so the build keeps the shader variants they need
    static Material Dress(string name, string color, string normal, bool cards)
    {
        string path = Folder + "Materials/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(color));
        material.SetColor("_BaseColor", Color.white);
        Texture2D bump = normal != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(normal) : null;
        material.SetTexture("_BumpMap", bump);
        material.SetFloat("_BumpScale", 1f);
        if (bump != null) material.EnableKeyword("_NORMALMAP");
        else material.DisableKeyword("_NORMALMAP");
        material.SetFloat("_Metallic", 0f);
        // dead skin is a little damp; the coat and hair are dull
        material.SetFloat("_Smoothness", name.EndsWith("_head") ? 0.16f : cards ? 0f : 0.12f);
        // hair cards shine like plastic under reflections
        material.SetFloat("_SpecularHighlights", cards ? 0f : 1f);
        material.SetFloat("_EnvironmentReflections", cards ? 0f : 1f);
        if (cards)
        {
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }
        else
        {
            material.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }
        material.SetFloat("_AlphaClip", cards ? 1f : 0f);
        material.SetFloat("_Cutoff", 0.35f);
        material.SetFloat("_Cull", cards ? 0f : 2f);
        if (cards) material.EnableKeyword("_ALPHATEST_ON");
        else material.DisableKeyword("_ALPHATEST_ON");
        material.renderQueue = cards ? 2450 : -1;
        EditorUtility.SetDirty(material);
        return material;
    }

    // ---------- the pictures ----------

    static byte[] Zombify(string source, bool face)
    {
        Texture2D picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        picture.LoadImage(File.ReadAllBytes(source));
        int width = picture.width, height = picture.height;
        Color[] pixels = picture.GetPixels();
        // the picture's rows run bottom up; these work in top-down pixels, as the picture is drawn
        float scale = width / 1024f;
        System.Random random = new System.Random(face ? 14 : 9);
        Splat[] splats = face ? FaceBlood(random) : CoatBlood(random);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int index = (height - 1 - y) * width + x;
                Color c = pixels[index];
                float px = x / scale, py = y / scale;
                float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                if (lum < 0.02f) continue;

                if (face && Eye(px, py, ref c))
                {
                    pixels[index] = c;
                    continue;
                }

                bool skin = IsSkin(c);
                if (skin) c = DeadSkin(c, px, py);
                else if (!face) c = Grime(c, px, py);
                // hair: a touch duller, still his own dark brown to match the hair cards
                else c = Color.Lerp(c, new Color(lum, lum, lum), 0.12f) * 0.92f;

                if (face) c = Bruise(c, px, py, skin);
                c = Bleed(c, px, py, splats);
                c.a = 1f;
                pixels[index] = c;
            }
        }
        picture.SetPixels(pixels);
        picture.Apply();
        byte[] png = picture.EncodeToPNG();
        Object.DestroyImmediate(picture);
        return png;
    }

    static bool IsSkin(Color c)
    {
        float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
        return lum > 0.18f && c.r > c.g && c.g > c.b - 0.02f && c.r - c.b > 0.09f;
    }

    // grey-green, blotchy, with dark veins showing through
    static Color DeadSkin(Color c, float x, float y)
    {
        float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
        Color dead = new Color(0.8f, 0.84f, 0.7f) * (lum * 0.92f + 0.04f);
        c = Color.Lerp(dead, c, 0.14f);
        c *= 0.86f + 0.26f * Fbm(x / 38f, y / 38f, 3);
        float vein = Mathf.Abs(Fbm(x / 55f + 7f, y / 55f, 4) - 0.5f);
        float line = 1f - Mathf.Clamp01(vein / 0.014f);
        c = Color.Lerp(c, new Color(c.r * 0.7f, c.g * 0.62f, c.b * 0.78f), line * 0.32f);
        return c;
    }

    // a coat worn for days: yellowed, grubby, darker in the folds
    static Color Grime(Color c, float x, float y)
    {
        c *= new Color(0.88f, 0.86f, 0.77f);
        float dirt = Fbm(x / 70f, y / 70f, 4);
        c *= 0.78f + 0.3f * dirt;
        float stain = Mathf.Clamp01((Fbm(x / 120f + 3f, y / 120f, 3) - 0.58f) * 6f);
        return Color.Lerp(c, c * new Color(0.75f, 0.68f, 0.5f), stain * 0.6f);
    }

    // the face's eyes and their sockets, where they sit in Rocketbox's head picture
    static readonly Vector2[] Sockets = { new Vector2(440f, 293f), new Vector2(585f, 293f) };
    static readonly Vector2 EyeCentre = new Vector2(268f, 950f);

    static Color Bruise(Color c, float x, float y, bool skin)
    {
        foreach (Vector2 socket in Sockets)
        {
            float d = Vector2.Distance(new Vector2(x, (y - socket.y) * 1.5f + socket.y), socket);
            float dark = 1f - Mathf.SmoothStep(0f, 1f, d / 62f);
            if (dark > 0f) c = Color.Lerp(c, c * new Color(0.42f, 0.32f, 0.4f), dark * (skin ? 0.85f : 0.4f));
        }
        return c;
    }

    // clouded white pupils, bloodshot yellow whites
    static bool Eye(float x, float y, ref Color c)
    {
        float d = Vector2.Distance(new Vector2(x, y), EyeCentre);
        if (d > 75f) return false;
        if (d < 24f)
        {
            float ring = Mathf.SmoothStep(0f, 1f, (d - 14f) / 10f);
            c = Color.Lerp(new Color(0.86f, 0.88f, 0.84f), new Color(0.6f, 0.62f, 0.58f), ring * 0.6f);
        }
        else
        {
            c *= new Color(1f, 0.82f, 0.62f);
            float angle = Mathf.Atan2(y - EyeCentre.y, x - EyeCentre.x);
            float vein = Mathf.Abs(Noise(angle * 9f, d / 12f) - 0.5f);
            c = Color.Lerp(c, new Color(0.55f, 0.06f, 0.05f), (1f - Mathf.Clamp01(vein / 0.06f)) * Mathf.Clamp01((d - 24f) / 30f));
        }
        c.a = 1f;
        return true;
    }

    // ---------- blood ----------

    struct Splat
    {
        public Vector2 centre;
        public float radius;
        // how far down it has run, and how wide the run is
        public float drip, dripWidth;
        public float wet;
        // stretched along a slant, not round
        public float stretch, angle;
    }

    static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

    static Splat NewSplat(System.Random random, float x0, float x1, float y0, float y1, float r0, float r1, float dripChance)
    {
        Splat splat = new Splat
        {
            centre = new Vector2(Range(random, x0, x1), Range(random, y0, y1)),
            radius = Range(random, r0, r1),
            wet = Range(random, 0f, 0.55f),
            stretch = Range(random, 1f, 2.2f),
            angle = Range(random, 0f, Mathf.PI),
        };
        if (random.NextDouble() < dripChance)
        {
            splat.drip = Range(random, 40f, 190f);
            splat.dripWidth = splat.radius * Range(random, 0.15f, 0.35f);
        }
        return splat;
    }

    // the coat: the front where he fed, the cuffs, a spray across the back
    static Splat[] CoatBlood(System.Random random)
    {
        var list = new System.Collections.Generic.List<Splat>();
        // most of it down the chest, from the collar
        for (int i = 0; i < 9; i++) list.Add(NewSplat(random, 400f, 640f, 480f, 640f, 14f, 50f, 0.8f));
        for (int i = 0; i < 6; i++) list.Add(NewSplat(random, 340f, 700f, 640f, 900f, 8f, 30f, 0.5f));
        for (int i = 0; i < 4; i++) list.Add(NewSplat(random, 380f, 650f, 60f, 420f, 6f, 24f, 0.3f));
        // the cuffs, where his hands have been
        for (int i = 0; i < 4; i++) list.Add(NewSplat(random, 40f, 280f, 700f, 840f, 8f, 26f, 0.3f));
        for (int i = 0; i < 4; i++) list.Add(NewSplat(random, 750f, 990f, 700f, 840f, 8f, 26f, 0.3f));
        for (int i = 0; i < 3; i++) list.Add(NewSplat(random, 20f, 1000f, 20f, 420f, 4f, 12f, 0.2f));
        // the hands
        for (int i = 0; i < 6; i++) list.Add(NewSplat(random, 40f, 240f, 860f, 990f, 6f, 22f, 0f));
        for (int i = 0; i < 6; i++) list.Add(NewSplat(random, 790f, 990f, 860f, 990f, 6f, 22f, 0f));
        // a few tiny drops everywhere
        for (int i = 0; i < 30; i++) list.Add(NewSplat(random, 300f, 720f, 30f, 920f, 1.2f, 3.5f, 0f));
        return Spray(random, list);
    }

    // fine drops thrown out around each big splat
    static Splat[] Spray(System.Random random, System.Collections.Generic.List<Splat> list)
    {
        int count = list.Count;
        for (int i = 0; i < count; i++)
        {
            Splat big = list[i];
            if (big.radius < 14f) continue;
            int drops = random.Next(3, 9);
            for (int d = 0; d < drops; d++)
            {
                float angle = Range(random, 0f, Mathf.PI * 2f), reach = big.radius * Range(random, 1.3f, 2.6f);
                list.Add(new Splat
                {
                    centre = big.centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach,
                    radius = Range(random, 1.2f, 4.5f),
                    wet = big.wet,
                    stretch = 1f,
                });
            }
        }
        return list.ToArray();
    }

    // the mouth and chin, running down the neck
    static Splat[] FaceBlood(System.Random random)
    {
        var list = new System.Collections.Generic.List<Splat>();
        list.Add(new Splat { centre = new Vector2(512f, 418f), radius = 17f, drip = 120f, dripWidth = 7f, wet = 0.6f, stretch = 1.8f, angle = 0f });
        for (int i = 0; i < 7; i++) list.Add(NewSplat(random, 470f, 555f, 405f, 440f, 5f, 15f, 0.85f));
        for (int i = 0; i < 5; i++) list.Add(NewSplat(random, 380f, 650f, 180f, 380f, 2f, 7f, 0.3f));
        for (int i = 0; i < 6; i++) list.Add(NewSplat(random, 150f, 880f, 480f, 650f, 4f, 16f, 0.5f));
        return list.ToArray();
    }

    static Color Bleed(Color c, float x, float y, Splat[] splats)
    {
        float cover = 0f, wet = 0f;
        foreach (Splat s in splats)
        {
            float dx = x - s.centre.x, dy = y - s.centre.y;
            float reach = s.radius * 1.7f * Mathf.Max(s.stretch, 1f);
            float amount = 0f;
            if (dx * dx + dy * dy < reach * reach)
            {
                // ragged edge, on a splat stretched along its slant
                float cos = Mathf.Cos(s.angle), sin = Mathf.Sin(s.angle);
                float u = (dx * cos + dy * sin) / Mathf.Max(s.stretch, 1f), v = -dx * sin + dy * cos;
                float rough = Noise(x / (s.radius * 0.4f) + s.centre.x, y / (s.radius * 0.4f)) * 0.7f
                    + Noise(x / (s.radius * 0.12f + 1f), y / (s.radius * 0.12f + 1f) + s.centre.y) * 0.3f;
                float edge = s.radius * (0.55f + 0.9f * rough);
                float d = Mathf.Sqrt(u * u + v * v);
                amount = 1f - Mathf.SmoothStep(0f, 1f, (d - edge + 2f) / 4f);
            }
            if (s.drip > 0f && dy > 0f && dy < s.drip)
            {
                // a run that wanders a little and thins out at the end
                float along = dy / s.drip;
                float sway = (Noise(s.centre.x * 0.1f, dy / 40f) - 0.5f) * s.dripWidth * 2f;
                float width = s.dripWidth * (1f - along * 0.7f);
                float across = Mathf.Abs(dx - sway);
                amount = Mathf.Max(amount, 1f - Mathf.SmoothStep(0f, 1f, (across - width + 1.5f) / 3f));
            }
            if (amount > cover)
            {
                cover = amount;
                wet = s.wet;
            }
        }
        if (cover <= 0f) return c;
        // dried blood is brown-black, fresh is red; both darken what's under them
        Color blood = Color.Lerp(new Color(0.2f, 0.06f, 0.035f), new Color(0.4f, 0.03f, 0.025f), wet);
        blood *= 0.75f + 0.4f * Fbm(x / 9f, y / 9f, 2);
        Color under = c * blood * 2f;
        // soaked in unevenly: thinner where the cloth took less
        cover *= 0.7f + 0.3f * Noise(x / 14f + 5f, y / 14f);
        return Color.Lerp(c, Color.Lerp(blood, under, 0.35f), cover * 0.9f);
    }

    // ---------- noise ----------

    static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
        }
    }

    static float Noise(float x, float y)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float a = Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx);
        float b = Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx);
        return Mathf.Lerp(a, b, fy);
    }

    static float Fbm(float x, float y, int octaves)
    {
        float sum = 0f, weight = 0.5f, total = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Noise(x, y) * weight;
            total += weight;
            x *= 2.03f;
            y *= 2.03f;
            weight *= 0.5f;
        }
        return sum / total;
    }

    // ---------- checks ----------

    static void Report()
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        Animator animator = model != null ? model.GetComponentInChildren<Animator>() : null;
        Avatar avatar = animator != null ? animator.avatar : null;
        Debug.Log("BossSetup: avatar " + (avatar == null ? "missing" : "valid " + avatar.isValid + ", human " + avatar.isHuman));
        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        foreach (HumanBone bone in importer.humanDescription.human)
            Debug.Log("BossSetup: bone " + bone.humanName + " = " + bone.boneName);
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            string names = string.Empty;
            foreach (Material m in renderer.sharedMaterials) names += (m != null ? m.name : "none") + " ";
            Debug.Log("BossSetup: renderer " + renderer.name + " active " + renderer.gameObject.activeSelf + ": " + names);
        }
    }

    static void Preview()
    {
        string folder = "Logs/BossPreview";
        Directory.CreateDirectory(folder);
        foreach (string old in Directory.GetFiles(folder, "*.png")) File.Delete(old);

        // otherwise the first picture shows Unity's stand-in colour while a shader is still compiling
        bool async = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        RuntimeAnimatorController controller = Resources.Load<RuntimeAnimatorController>("ZombieMixamo");
        GameObject sun = new GameObject("Sun");
        Light light = sun.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;
        sun.transform.rotation = Quaternion.Euler(40f, 150f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.42f, 0.45f);

        // the first humanoid pose laid on after loading comes out wrong; take one to throw away
        Shot(prefab, controller, "Z_Walk1_InPlace 0", 0.2f, 180f, 3.2f, 1.0f, folder + "/warm-up.png");
        File.Delete(folder + "/warm-up.png");
        Shot(prefab, controller, "Z_Walk1_InPlace 0", 0.2f, 180f, 3.2f, 1.0f, folder + "/walk-front.png");
        Shot(prefab, controller, "Z_Walk1_InPlace 0", 0.6f, 135f, 3.2f, 1.0f, folder + "/walk-side.png");
        Shot(prefab, controller, "Z_Walk1_InPlace 0", 0.4f, 0f, 3.2f, 1.0f, folder + "/walk-back.png");
        Shot(prefab, controller, "Attack", 0.45f, 160f, 3.2f, 1.0f, folder + "/attack.png");
        Shot(prefab, controller, "Scream", 0.5f, 180f, 3.2f, 1.0f, folder + "/scream.png");
        Shot(prefab, controller, "Idle", 0.3f, 170f, 0.9f, -1f, folder + "/face.png");
        Shot(prefab, controller, "Z_Walk1_InPlace 0", 0.2f, 180f, 0.9f, -1f, folder + "/walk-face.png");
        Object.DestroyImmediate(sun);
        ShaderUtil.allowAsyncCompilation = async;
    }

    static AnimationClip ClipFor(RuntimeAnimatorController controller, string state)
    {
        if (!(controller is UnityEditor.Animations.AnimatorController editable)) return null;
        foreach (UnityEditor.Animations.ChildAnimatorState child in editable.layers[0].stateMachine.states)
            if (child.state.name == state) return child.state.motion as AnimationClip;
        return null;
    }

    static void Shot(GameObject prefab, RuntimeAnimatorController controller, string state, float time,
        float turn, float distance, float height, string file)
    {
        GameObject body = (GameObject)Object.Instantiate(prefab);
        body.transform.rotation = Quaternion.Euler(0f, turn, 0f);
        foreach (SkinnedMeshRenderer skinned in body.GetComponentsInChildren<SkinnedMeshRenderer>()) skinned.updateWhenOffscreen = true;
        Animator animator = body.GetComponentInChildren<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        // the animator does not run outside play mode: lay the state's clip on the bones directly
        AnimationClip clip = ClipFor(controller, state);
        if (clip == null) Debug.LogError("BossSetup: no state " + state);
        else clip.SampleAnimation(animator.gameObject, time * clip.length);
        // the game holds zombies in place; so does the picture
        body.transform.position = Vector3.zero;
        body.transform.rotation = Quaternion.Euler(0f, turn, 0f);
        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        if (hips != null) body.transform.position -= new Vector3(hips.position.x, 0f, hips.position.z);
        Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
        GameObject eye = new GameObject("Camera");
        Camera camera = eye.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.16f, 0.17f, 0.2f);
        camera.fieldOfView = 40f;
        // a height below zero means a close look at the face
        Vector3 target = height < 0f && head != null ? head.position : new Vector3(0f, height, 0f);
        camera.transform.position = target + new Vector3(0f, 0.05f, -distance);
        camera.transform.LookAt(target);
        RenderTexture texture = new RenderTexture(600, 800, 24) { antiAliasing = 2 };
        camera.targetTexture = texture;
        camera.Render();
        RenderTexture.active = texture;
        Texture2D picture = new Texture2D(600, 800, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0, 0, 600, 800), 0, 0);
        RenderTexture.active = null;
        File.WriteAllBytes(file, picture.EncodeToPNG());
        Object.DestroyImmediate(picture);
        camera.targetTexture = null;
        Object.DestroyImmediate(texture);
        Object.DestroyImmediate(eye);
        Object.DestroyImmediate(body);
    }
}
