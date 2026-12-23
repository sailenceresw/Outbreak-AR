using UnityEngine;

// Particle effects and textures built at runtime from one shared particle material.
public static class GameFX
{
    static Material particleMaterial, solidMaterial;
    static Texture2D whiteTexture, ringTexture, arrowTexture, vignetteTexture, topShadeTexture;
    static Texture2D[] splatTextures;
    static Sprite whiteSprite, ringSprite, arrowSprite;

    static Material ParticleMaterial
    {
        get
        {
            if (particleMaterial == null) particleMaterial = Resources.Load<Material>("FX/FX_Particle");
            return particleMaterial;
        }
    }

    // a shape made with CreatePrimitive gets Unity's built-in default material, which has no shader in a
    // URP phone build and draws bright pink; this gives it a plain URP Lit one (colour it with _BaseColor)
    public static GameObject Solid(GameObject shape)
    {
        if (solidMaterial == null) solidMaterial = Resources.Load<Material>("FX/FX_Solid");
        Renderer renderer = shape.GetComponent<Renderer>();
        if (renderer != null && solidMaterial != null) renderer.sharedMaterial = solidMaterial;
        return shape;
    }

    static readonly System.Collections.Generic.Dictionary<string, GameObject> models = new System.Collections.Generic.Dictionary<string, GameObject>();

    // a Blender model from Resources/FX/Models (Tools~/Blender/fx.py), or from another Resources folder when
    // the name has one ("ZombieGear/RiotVest"), under a plain parent with the model's middle at the parent's
    // origin, so it spins about its middle; null when the model is missing
    public static GameObject NewModel(string name)
    {
        if (!models.TryGetValue(name, out GameObject prefab))
        {
            prefab = Resources.Load<GameObject>(name.Contains("/") ? name : "FX/Models/" + name);
            models[name] = prefab;
        }
        if (prefab == null) return null;

        GameObject root = new GameObject(prefab.name);
        GameObject shape = Object.Instantiate(prefab, root.transform, false);
        foreach (Collider collider in shape.GetComponentsInChildren<Collider>()) Object.Destroy(collider);
        Bounds bounds = new Bounds();
        bool first = true;
        foreach (Renderer renderer in shape.GetComponentsInChildren<Renderer>())
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (first) bounds = renderer.bounds;
            else bounds.Encapsulate(renderer.bounds);
            first = false;
        }
        shape.transform.localPosition -= bounds.center;
        return root;
    }

    // ---------- Effects ----------

    public static void Blood(Vector3 position, Vector3 direction, bool headshot)
    {
        // droplets that arc out and fall, plus a short-lived red mist
        Burst(position, direction, new Color(0.5f, 0f, 0f, 1f), headshot ? 60 : 32,
            headshot ? 4f : 2.8f, headshot ? 0.07f : 0.05f, 0.9f, 1.4f, 60f);
        Burst(position, direction, new Color(0.4f, 0.02f, 0.02f, 0.55f), 10, 0.8f,
            headshot ? 0.32f : 0.22f, 0.5f, 0.1f, 120f);
    }

    // headshot kill: a heavy spray, dark chunks and a lingering mist
    public static void HeadBurst(Vector3 position, Vector3 direction)
    {
        Burst(position, direction + Vector3.up * 0.5f, new Color(0.55f, 0f, 0f, 1f), 140, 5.5f, 0.08f, 1.1f, 1.6f, 160f);
        Burst(position, Vector3.up, new Color(0.22f, 0.02f, 0.02f, 1f), 24, 3f, 0.12f, 1.2f, 2f, 140f);
        Burst(position, direction, new Color(0.45f, 0.02f, 0.02f, 0.6f), 14, 1.2f, 0.45f, 0.8f, 0.1f, 160f);
    }

    // procedural blood splats for the screen when the player is hit
    public static Texture2D SplatTexture(int variant)
    {
        if (splatTextures == null) splatTextures = new Texture2D[3];
        variant = Mathf.Abs(variant) % splatTextures.Length;
        if (splatTextures[variant] != null) return splatTextures[variant];

        System.Random random = new System.Random(17 + variant * 31);
        // a blob with uneven lobes, plus a few satellite droplets
        float[] lobes = new float[7];
        for (int i = 0; i < lobes.Length; i++) lobes[i] = (float)random.NextDouble() * 0.35f;
        Vector3[] drops = new Vector3[9];
        for (int i = 0; i < drops.Length; i++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float distance = 0.55f + (float)random.NextDouble() * 0.35f;
            drops[i] = new Vector3(Mathf.Cos(angle) * distance, Mathf.Sin(angle) * distance, 0.04f + (float)random.NextDouble() * 0.07f);
        }

        splatTextures[variant] = NewTexture(128, (x, y) =>
        {
            float u = (x - 63.5f) / 63.5f, v = (y - 63.5f) / 63.5f;
            float angle = Mathf.Atan2(v, u);
            float radius = 0.35f;
            for (int i = 0; i < lobes.Length; i++) radius += lobes[i] * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle * (i + 2) + i)), 3f);
            float distance = Mathf.Sqrt(u * u + v * v);
            float alpha = Mathf.Clamp01((radius - distance) * 25f);
            foreach (Vector3 drop in drops)
            {
                float dx = u - drop.x, dy = v - drop.y;
                alpha = Mathf.Max(alpha, Mathf.Clamp01((drop.z - Mathf.Sqrt(dx * dx + dy * dy)) * 40f));
            }
            return alpha;
        });
        return splatTextures[variant];
    }

    public static void MuzzleFlash(Vector3 position, Vector3 direction, bool big = false)
    {
        Burst(position, direction, new Color(1f, 0.8f, 0.3f, 1f), big ? 24 : 10, big ? 4.5f : 3f,
            big ? 0.09f : 0.05f, big ? 0.12f : 0.08f, 0f, big ? 40f : 25f);
    }

    // dirt kicked up when a zombie claws out of the ground
    public static void Dust(Vector3 position, float scale)
    {
        Burst(position, Vector3.up, new Color(0.35f, 0.3f, 0.25f, 0.8f), Mathf.RoundToInt(30 * scale),
            1.2f * scale, 0.25f * scale, 1.3f, 0.3f, 160f);
    }

    public static void Sparkle(Vector3 position, Color color)
    {
        KeepSmall(Burst(position, Vector3.up, color, 25, 1.8f, 0.05f, 0.6f, -0.2f, 180f));
    }

    // glows and sparkles often sit on the floor right by the phone; a speck that passes a few
    // centimetres from the lens would otherwise fill a big patch of the screen as a flat disc
    static ParticleSystem KeepSmall(ParticleSystem system)
    {
        system.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.025f;
        return system;
    }

    public static void Shockwave(Vector3 position, Color color)
    {
        Burst(position, Vector3.up, color, 120, 6f, 0.12f, 0.8f, 0f, 180f);
    }

    // grenade blast: fireball, sparks, lingering smoke and a ring along the floor
    public static void Explosion(Vector3 position)
    {
        Burst(position + Vector3.up * 0.15f, Vector3.up, new Color(1f, 0.55f, 0.15f, 1f), 45, 3.2f, 0.4f, 0.45f, -0.2f, 180f);
        Burst(position + Vector3.up * 0.1f, Vector3.up, new Color(1f, 0.9f, 0.5f, 1f), 70, 7.5f, 0.045f, 0.8f, 1.2f, 160f);
        Burst(position + Vector3.up * 0.2f, Vector3.up, new Color(0.22f, 0.2f, 0.18f, 0.7f), 30, 1.1f, 0.7f, 1.8f, -0.15f, 120f);
        Shockwave(position + Vector3.up * 0.05f, new Color(1f, 0.6f, 0.2f, 0.8f));
        FlashLight(position + Vector3.up * 0.5f, new Color(1f, 0.6f, 0.25f), 8f, 6f, 0.35f);
    }

    // brief point light so muzzle flashes and blasts light up the zombies around them
    public static void FlashLight(Vector3 position, Color color, float intensity, float range, float duration)
    {
        GameObject holder = new GameObject("FX Flash");
        holder.transform.position = position;
        Light light = holder.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        holder.AddComponent<FadeLight>().duration = duration;
    }

    // a dark blood mark that sticks to a zombie's body where it was shot
    public static void Wound(Transform bone, Vector3 point, Vector3 shotDirection)
    {
        ParticleSystem system = CreateSystem("FX Wound", point - shotDirection.normalized * 0.02f, -shotDirection,
            new Color(0.32f, 0f, 0f, 0.95f), 0f, 0.08f, 1000f, 0f, 0f);
        system.transform.SetParent(bone, true);

        ParticleSystem.MainModule main = system.main;
        main.loop = false;
        main.duration = 0.1f;
        main.maxParticles = 3;
        main.startLifetime = 1000f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
        // follow the body as it animates
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.03f;

        // no fade: the wound stays until the corpse is gone
        ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
        fade.enabled = false;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)3) });
        system.Play();
    }

    // brass casing flicked out of the right side of the gun
    public static void ShellCasing(Vector3 position, Vector3 right, Vector3 up, bool shotgun)
    {
        // a fired brass casing or a red shotgun shell, modelled in Blender; a plain cylinder if it's missing
        GameObject casing = NewModel(shotgun ? "ShotgunShell" : "Casing");
        bool model = casing != null;
        if (!model)
        {
            casing = Solid(GameObject.CreatePrimitive(PrimitiveType.Cylinder));
            Object.Destroy(casing.GetComponent<Collider>());
            casing.transform.localScale = shotgun ? new Vector3(0.02f, 0.03f, 0.02f) : new Vector3(0.009f, 0.012f, 0.009f);
        }
        casing.name = "FX Casing";
        casing.transform.position = position;
        casing.transform.rotation = Random.rotation;

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        if (!model) block.SetColor("_BaseColor", shotgun ? new Color(0.7f, 0.12f, 0.1f) : new Color(0.85f, 0.65f, 0.25f));
        // brass shines; the shell is mostly plastic
        block.SetFloat("_Metallic", shotgun ? 0.25f : 0.9f);
        block.SetFloat("_Smoothness", shotgun ? 0.45f : 0.7f);
        foreach (Renderer renderer in casing.GetComponentsInChildren<Renderer>())
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.SetPropertyBlock(block);
        }

        Rigidbody body = casing.AddComponent<Rigidbody>();
        body.mass = 0.01f;
        body.linearVelocity = right * Random.Range(1.2f, 1.8f) + up * Random.Range(0.8f, 1.3f);
        body.angularVelocity = Random.insideUnitSphere * 25f;
        Object.Destroy(casing, 1.2f);
    }

    // dark stain that spreads on the floor under a fallen zombie, then fades
    public static void BloodPool(Vector3 floorPosition, float scale)
    {
        const float lifetime = 7f;
        ParticleSystem system = CreateSystem("FX BloodPool", floorPosition + Vector3.up * 0.01f, Vector3.up,
            new Color(0.28f, 0f, 0f, 0.85f), 0f, 0.9f * scale, lifetime, 0f, 0f);

        ParticleSystem.MainModule main = system.main;
        main.loop = false;
        main.duration = 0.1f;
        main.maxParticles = 1;
        main.startLifetime = lifetime;
        main.startSpeed = 0f;
        main.startSize = Random.Range(0.75f, 1f) * scale;
        // lie flat on the floor with a random spin
        main.startRotation3D = true;
        main.startRotationX = 90f * Mathf.Deg2Rad;
        main.startRotationY = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        main.startRotationZ = 0f;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)1) });

        ParticleSystem.SizeOverLifetimeModule grow = system.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.2f), new Keyframe(0.12f, 1f), new Keyframe(1f, 1.05f)));

        ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.alignment = ParticleSystemRenderSpace.World;

        system.Play();
        Object.Destroy(system.gameObject, lifetime + 0.5f);
    }

    public static ParticleSystem Burst(Vector3 position, Vector3 direction, Color color, int count,
        float speed, float size, float lifetime, float gravity, float spreadAngle)
    {
        ParticleSystem system = CreateSystem("FX Burst", position, direction, color, speed, size, lifetime, gravity, spreadAngle);
        ParticleSystem.MainModule main = system.main;
        main.loop = false;
        main.duration = 0.1f;
        main.maxParticles = Mathf.Max(count, 1);

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        system.Play();
        Object.Destroy(system.gameObject, lifetime + 0.5f);
        return system;
    }

    // looping glow that follows a power-up
    public static ParticleSystem Aura(Transform parent, Color color)
    {
        ParticleSystem system = CreateSystem("FX Aura", parent.position, Vector3.up, color, 0.3f, 0.08f, 0.8f, -0.1f, 180f);
        system.transform.SetParent(parent, true);

        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.duration = 1f;
        main.maxParticles = 60;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 30f;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.15f;

        KeepSmall(system);
        system.Play();
        return system;
    }

    static ParticleSystem CreateSystem(string name, Vector3 position, Vector3 direction, Color color,
        float speed, float size, float lifetime, float gravity, float spreadAngle)
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetPositionAndRotation(position,
            direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : Quaternion.identity);

        ParticleSystem system = holder.AddComponent<ParticleSystem>();
        // a new particle system starts playing immediately, and duration can only change while stopped
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = Mathf.Clamp(spreadAngle * 0.5f, 0f, 90f);
        shape.radius = 0.02f;

        ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
        if (ParticleMaterial != null) renderer.sharedMaterial = ParticleMaterial;
        // no single speck bigger than a tenth of the screen, however close it drifts
        renderer.maxParticleSize = 0.1f;

        return system;
    }

    // ---------- Procedural UI art ----------

    public static Sprite WhiteSprite
    {
        get
        {
            if (whiteSprite == null)
            {
                whiteTexture = NewTexture(4, (x, y) => 1f);
                whiteSprite = ToSprite(whiteTexture);
            }
            return whiteSprite;
        }
    }

    public static Sprite RingSprite
    {
        get
        {
            if (ringSprite == null)
            {
                // thin ring with a gap at each compass point, like a sight
                ringTexture = NewTexture(64, (x, y) =>
                {
                    float dx = x - 31.5f, dy = y - 31.5f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = 1f - Mathf.Clamp01(Mathf.Abs(distance - 24f) - 1.5f);
                    bool gap = Mathf.Abs(dx) < 3f || Mathf.Abs(dy) < 3f;
                    float dot = 1f - Mathf.Clamp01(distance - 2.5f);
                    return Mathf.Max(gap ? 0f : ring, dot);
                });
                ringSprite = ToSprite(ringTexture);
            }
            return ringSprite;
        }
    }

    public static Sprite ArrowSprite
    {
        get
        {
            if (arrowSprite == null)
            {
                // upward pointing chevron
                arrowTexture = NewTexture(64, (x, y) =>
                {
                    float u = (x - 31.5f) / 32f;
                    float v = y / 63f;
                    float halfWidth = (1f - v) * 0.9f;
                    float inside = halfWidth - Mathf.Abs(u);
                    float notch = v - (0.35f - Mathf.Abs(u) * 0.35f);
                    return Mathf.Clamp01(inside * 40f) * Mathf.Clamp01(notch * 40f);
                });
                arrowSprite = ToSprite(arrowTexture);
            }
            return arrowSprite;
        }
    }

    public static Texture2D VignetteTexture
    {
        get
        {
            if (vignetteTexture == null)
            {
                vignetteTexture = NewTexture(128, (x, y) =>
                {
                    float dx = (x - 63.5f) / 63.5f, dy = (y - 63.5f) / 63.5f;
                    return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.35f, Mathf.Sqrt(dx * dx + dy * dy)));
                });
            }
            return vignetteTexture;
        }
    }

    // opaque at the top, clear at the bottom; sits behind the HUD so text stays readable over the camera
    public static Texture2D TopShadeTexture
    {
        get
        {
            if (topShadeTexture == null)
            {
                topShadeTexture = NewTexture(64, (x, y) => Mathf.SmoothStep(0f, 1f, y / 63f));
            }
            return topShadeTexture;
        }
    }

    static Texture2D NewTexture(int size, System.Func<int, int, float> alpha)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha(x, y));
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    static Sprite ToSprite(Texture2D texture)
    {
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
    }
}
