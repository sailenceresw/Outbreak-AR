using System.Collections.Generic;
using UnityEngine;

// The outbreak on the real things ThingSpotter finds: stains that grow over the thing itself, each lying on the real
// surface where the phone measured it. Cars rust and smoke, screens crack, sofas and beds go black with blood. A car
// is only touched while the player stands still, because it stands where cars drive.
public class RotStains : MonoBehaviour
{
    const int Most = 72;
    const float GrowSeconds = 2.4f, StandingStill = 0.25f;

    class Stain
    {
        public Renderer renderer;
        public float start;
        public bool grown;
    }

    class Waiting
    {
        public KnownThing thing;
        public List<Pose> points;
    }

    readonly List<Stain> stains = new List<Stain>();
    readonly List<Waiting> waiting = new List<Waiting>();
    static readonly int Grow = Shader.PropertyToID("_Grow"), Dark = Shader.PropertyToID("_Dark"), Light = Shader.PropertyToID("_Light"),
        Cracks = Shader.PropertyToID("_Cracks"), Offset = Shader.PropertyToID("_Offset");
    MaterialPropertyBlock block;
    Material material;
    Mesh quad;
    Transform root;
    ThingSpotter spotter;

    public static void Attach(Camera camera, ThingSpotter spotter)
    {
        Shader shader = Resources.Load<Shader>("Shaders/RotStain");
        if (camera == null || spotter == null || shader == null) return;
        RotStains rot = camera.gameObject.AddComponent<RotStains>();
        rot.material = new Material(shader);
        rot.block = new MaterialPropertyBlock();
        rot.root = new GameObject("RotStains").transform;
        rot.quad = Quad();
        rot.spotter = spotter;
        spotter.Found += rot.OnFound;
    }

    void OnDestroy()
    {
        if (spotter != null) spotter.Found -= OnFound;
        if (root != null) Destroy(root.gameObject);
        if (material != null) Destroy(material);
        if (quad != null) Destroy(quad);
    }

    void OnFound(KnownThing thing, List<Pose> points)
    {
        if (thing.kind == ThingKind.Person) return;
        waiting.Add(new Waiting { thing = thing, points = points });
    }

    void Update()
    {
        for (int i = waiting.Count - 1; i >= 0; i--)
        {
            if (Things.IsOutdoors(waiting[i].thing.kind) && spotter.WalkSpeed > StandingStill) continue;
            Take(waiting[i]);
            waiting.RemoveAt(i);
        }
        foreach (Stain stain in stains)
        {
            if (stain.grown || Time.time < stain.start) continue;
            float grown = Mathf.Clamp01((Time.time - stain.start) / GrowSeconds);
            stain.renderer.GetPropertyBlock(block);
            block.SetFloat(Grow, grown);
            stain.renderer.SetPropertyBlock(block);
            stain.grown = grown >= 1f;
        }
    }

    void Take(Waiting found)
    {
        ThingKind kind = found.thing.kind;
        Look(kind, out Color dark, out Color light, out float cracks);
        Vector3 eye = transform.position, top = found.points[0].position;
        float size = Mathf.Clamp(found.thing.reach * (cracks > 0.5f ? 1.5f : 0.95f), 0.22f, 1.3f);
        // glass breaks in a place or two, not all over
        int count = cracks > 0.5f ? Mathf.Min(found.points.Count, 2) : found.points.Count;
        for (int i = 0; i < count && stains.Count < Most; i++)
        {
            Pose point = found.points[cracks > 0.5f ? (i + 1) * found.points.Count / 3 : i];
            if (point.position.y > top.y) top = point.position;
            // the way the surface faces, turned to the side the player can see
            Vector3 normal = point.up;
            if (Vector3.Dot(normal, eye - point.position) < 0f) normal = -normal;
            if (Vector3.Dot(normal, (eye - point.position).normalized) < 0.2f) normal = (eye - point.position).normalized;

            GameObject stain = new GameObject("Stain " + kind);
            stain.transform.SetParent(root, false);
            stain.transform.SetPositionAndRotation(point.position + (normal * 0.012f),
                Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            stain.transform.localScale = Vector3.one * (size * Random.Range(0.7f, 1.15f));
            stain.AddComponent<MeshFilter>().sharedMesh = quad;
            MeshRenderer renderer = stain.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            block.Clear();
            block.SetFloat(Grow, 0f);
            block.SetColor(Dark, dark);
            block.SetColor(Light, light);
            block.SetFloat(Cracks, cracks);
            block.SetVector(Offset, new Vector4(Random.value, Random.value, 0f, 0f));
            renderer.SetPropertyBlock(block);
            stains.Add(new Stain { renderer = renderer, start = Time.time + (i * 0.12f) });
        }

        GameAudio.PlayAt(cracks > 0.5f ? GameAudio.Impact : GameAudio.Spit, top, 0.6f, cracks > 0.5f ? 1.7f : 0.55f);
        if (kind == ThingKind.Vehicle) Smoke(top);
        else GameFX.Dust(new Vector3(found.thing.x, ARWorld.FloorY, found.thing.z), 0.8f);
    }

    static void Look(ThingKind kind, out Color dark, out Color light, out float cracks)
    {
        cracks = 0f;
        switch (kind)
        {
            case ThingKind.Vehicle:
            case ThingKind.Bike:
            case ThingKind.Fridge:
                // rust
                dark = new Color(0.12f, 0.045f, 0.02f);
                light = new Color(0.42f, 0.17f, 0.06f);
                break;
            case ThingKind.Screen:
                // broken glass
                dark = new Color(0.01f, 0.01f, 0.012f);
                light = new Color(0.75f, 0.8f, 0.85f);
                cracks = 1f;
                break;
            case ThingKind.Plant:
                // rotten leaves
                dark = new Color(0.05f, 0.045f, 0.015f);
                light = new Color(0.2f, 0.17f, 0.06f);
                break;
            default:
                // old blood and mould
                dark = new Color(0.06f, 0.008f, 0.01f);
                light = new Color(0.24f, 0.03f, 0.03f);
                break;
        }
    }

    // a thin, dark column over the bonnet
    void Smoke(Vector3 from)
    {
        ParticleSystem smoke = GameFX.Aura(root, new Color(0.05f, 0.05f, 0.05f, 0.5f));
        smoke.transform.position = from;
        ParticleSystem.MainModule main = smoke.main;
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
        main.maxParticles = 30;
        ParticleSystem.ShapeModule shape = smoke.shape;
        shape.angle = 8f;
        smoke.transform.rotation = Quaternion.LookRotation(Vector3.up);
    }

    static Mesh Quad()
    {
        Mesh mesh = new Mesh
        {
            vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
            triangles = new[] { 0, 2, 1, 1, 2, 3 },
        };
        mesh.RecalculateBounds();
        return mesh;
    }
}
