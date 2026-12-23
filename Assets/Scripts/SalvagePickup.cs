using UnityEngine;

// A piece of salvage left where a zombie fell: scrap, cloth, chemicals or wire, modelled in Blender
// (Tools~/Blender/salvage.py) and kept in Resources/Salvage. Shoot it or walk over it to keep it.
public class SalvagePickup : MonoBehaviour
{
    // a little bigger than life, so it reads on the floor from across a room
    const float Scale = 1.6f;
    static readonly Color Glow = new Color(1f, 0.82f, 0.45f);

    public SalvageType type;
    public float collectDistance = 0.9f;
    public float lifetime = 20f;

    static GameObject[] models;
    Camera mainCamera;
    Renderer[] renderers;
    Vector3 basePosition;
    float spawnTime;
    bool collected;

    public static void Preload()
    {
        if (models != null) return;
        models = new GameObject[Salvage.Types.Length];
        foreach (SalvageType type in Salvage.Types) models[(int)type] = Resources.Load<GameObject>("Salvage/" + type);
    }

    public static SalvagePickup Spawn(SalvageType type, Vector3 floor)
    {
        Preload();
        GameObject model = models[(int)type];
        GameObject item = model != null ? Instantiate(model) : GameFX.Solid(GameObject.CreatePrimitive(PrimitiveType.Cube));
        item.name = "Salvage " + type;
        item.transform.position = floor;
        item.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        item.transform.localScale = model != null ? model.transform.localScale * Scale : Vector3.one * 0.15f;

        // one baked picture per item; how much it shines depends on what it's made of
        MaterialPropertyBlock surface = new MaterialPropertyBlock();
        surface.SetFloat("_Smoothness", type == SalvageType.Cloth ? 0.05f : type == SalvageType.Scrap ? 0.3f : 0.5f);
        surface.SetFloat("_Metallic", type == SalvageType.Wire ? 0.5f : type == SalvageType.Scrap ? 0.3f : 0f);
        foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>())
        {
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.SetPropertyBlock(surface);
        }

        // a box a size up from the model, as a trigger, so shots find it easily and zombies walk through
        Bounds bounds = new Bounds(floor, Vector3.zero);
        bool first = true;
        foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>())
        {
            if (first) bounds = renderer.bounds;
            else bounds.Encapsulate(renderer.bounds);
            first = false;
        }
        foreach (Collider old in item.GetComponentsInChildren<Collider>()) Destroy(old);
        BoxCollider box = item.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = item.transform.InverseTransformPoint(bounds.center);
        Vector3 size = item.transform.InverseTransformVector(bounds.size);
        box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * 1.5f;

        GameFX.Aura(item.transform, Glow);

        SalvagePickup pickup = item.AddComponent<SalvagePickup>();
        pickup.type = type;
        return pickup;
    }

    void Start()
    {
        mainCamera = Camera.main;
        renderers = GetComponentsInChildren<Renderer>();
        basePosition = transform.position;
        spawnTime = Time.time;
    }

    void Update()
    {
        float age = Time.time - spawnTime;
        // the floor can be found or corrected after it lands: stay on it
        basePosition.y = Mathf.MoveTowards(basePosition.y, ARWorld.FloorY, 2.5f * Time.deltaTime);
        // a slow turn and a small hop, so it catches the eye
        transform.position = basePosition + Vector3.up * (0.04f + Mathf.Abs(Mathf.Sin(age * 2.2f)) * 0.05f);
        transform.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);

        if (age > lifetime - 3f)
        {
            bool shown = Mathf.Repeat(age * 6f, 1f) > 0.3f;
            foreach (Renderer r in renderers) if (r != null) r.enabled = shown;
        }
        if (age > lifetime)
        {
            Destroy(gameObject);
            return;
        }

        if (mainCamera == null) return;
        Vector3 offset = mainCamera.transform.position - transform.position;
        offset.y = 0f;
        if (offset.magnitude <= collectDistance) Collect();
    }

    public void Collect()
    {
        GameControllerScript game = GameControllerScript.Instance;
        if (collected || game == null || !game.IsPlaying) return;

        collected = true;
        GameFX.Sparkle(transform.position + Vector3.up * 0.1f, Glow);
        game.CollectSalvage(type);
        Destroy(gameObject);
    }
}
