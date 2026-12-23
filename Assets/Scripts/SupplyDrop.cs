using UnityEngine;

// The supply drops: a military ammo can and a first-aid case, modelled in Blender
// (Tools~/Blender/props.py) and kept in Resources/Pickups. They sit on the real floor, never in the air.
public static class SupplyDrop
{
    // a little bigger than life so they read from across a room, still the size of real boxes
    const float Scale = 1.35f;
    static readonly Color AmmoGlow = new Color(1f, 0.78f, 0.3f);
    static readonly Color MedGlow = new Color(0.45f, 1f, 0.55f);

    static GameObject ammoModel, medModel;
    static bool loaded;

    public static void Preload()
    {
        if (loaded) return;
        loaded = true;
        ammoModel = Resources.Load<GameObject>("Pickups/AmmoCan");
        medModel = Resources.Load<GameObject>("Pickups/MedKit");
    }

    // Finds a spot in front of the player over floor ARCore has really mapped, clear of furniture
    // and walls. Tries a dozen; if none passes it takes the first, so a drop still comes.
    public static Vector3 FindSpot(Transform camera, out Vector3 facing)
    {
        return FindSpot(camera.position, camera.forward, 1.3f, 2.4f, out facing);
    }

    // the same in any direction from the player, between two distances
    public static Vector3 FindSpot(Vector3 from, Vector3 forward, float near, float far, out Vector3 facing)
    {
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        forward.Normalize();

        Vector3 first = Vector3.zero, firstFacing = forward;
        for (int i = 0; i < 12; i++)
        {
            // start close to straight ahead and widen the search with each try
            float spread = 25f + i * 6f;
            Vector3 direction = Quaternion.Euler(0f, Random.Range(-spread, spread), 0f) * forward;
            Vector3 spot = from + direction * Random.Range(near, far);
            spot.y = ARWorld.FloorY;
            if (i == 0)
            {
                first = spot;
                firstFacing = direction;
            }
            if (!ARWorld.IsOverFloor(spot) || Blocked(spot)) continue;
            facing = direction;
            return spot;
        }
        facing = firstFacing;
        return first;
    }

    // something solid (a table or wall from the room scan) where the box would go
    static bool Blocked(Vector3 floor)
    {
        foreach (Collider hit in Physics.OverlapSphere(floor + Vector3.up * 0.3f, 0.22f))
        {
            if (hit.isTrigger || hit.GetComponentInParent<ZombieController>() != null) continue;
            return true;
        }
        return false;
    }

    // Builds the drop at a floor point. The prefab's script is copied over, so its tuning (how much
    // ammo or health) still comes from the scene; its old floating cube is not used.
    public static GameObject Spawn(GameObject prefab, bool ammo, Vector3 floor, Vector3 facing)
    {
        Preload();
        GameObject model = ammo ? ammoModel : medModel;
        if (model == null)
        {
            // the models are missing: fall back to the prefab, at least on the floor
            GameObject old = Object.Instantiate(prefab, floor, Quaternion.LookRotation(-facing));
            old.AddComponent<FloorSnap>().lift = Lift(old);
            return old;
        }

        GameObject root = new GameObject(ammo ? "Ammo Can" : "Med Kit");
        root.transform.position = floor;
        // turned a little off square, the way a box lands when it's dropped
        root.transform.rotation = Quaternion.LookRotation(-facing) * Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f);

        GameObject item = Object.Instantiate(model, root.transform);
        item.transform.localPosition = Vector3.zero;
        item.transform.localRotation = model.transform.localRotation;
        item.transform.localScale = model.transform.localScale * Scale;
        foreach (Collider old in item.GetComponentsInChildren<Collider>()) Object.Destroy(old);

        MaterialPropertyBlock surface = new MaterialPropertyBlock();
        surface.SetFloat("_Smoothness", ammo ? 0.25f : 0.4f);
        surface.SetFloat("_Metallic", ammo ? 0.35f : 0f);
        Bounds bounds = new Bounds(floor, Vector3.zero);
        bool first = true;
        foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>())
        {
            renderer.SetPropertyBlock(surface);
            if (first) bounds = renderer.bounds;
            else bounds.Encapsulate(renderer.bounds);
            first = false;
        }

        // the model's lowest point goes exactly on the floor, whatever its pivot
        item.transform.position += Vector3.up * (floor.y - bounds.min.y);
        bounds.center += Vector3.up * (floor.y - bounds.min.y);

        // a trigger a size up from the model, so shots find it easily and zombies walk through
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = root.transform.InverseTransformPoint(bounds.center);
        Vector3 size = root.transform.InverseTransformVector(bounds.size);
        box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * 1.4f;
        Rigidbody body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        GameFX.Aura(root.transform, ammo ? AmmoGlow : MedGlow);
        root.AddComponent<FloorSnap>();

        // carry the scene's tuning over; the box stays still on the floor instead of spinning
        if (ammo)
        {
            IncreaseAmmoScript tuning = prefab != null ? prefab.GetComponentInChildren<IncreaseAmmoScript>() : null;
            IncreaseAmmoScript script = root.AddComponent<IncreaseAmmoScript>();
            if (tuning != null)
            {
                script.ammoIncrease = tuning.ammoIncrease;
                script.collectDistance = tuning.collectDistance;
            }
            script.spinSpeed = 0f;
        }
        else
        {
            IncreaseHealthScript tuning = prefab != null ? prefab.GetComponentInChildren<IncreaseHealthScript>() : null;
            IncreaseHealthScript script = root.AddComponent<IncreaseHealthScript>();
            if (tuning != null)
            {
                script.healthIncrease = tuning.healthIncrease;
                script.collectDistance = tuning.collectDistance;
            }
            script.spinSpeed = 0f;
        }
        return root;
    }

    // how far an object's pivot sits above its lowest point
    static float Lift(GameObject obj)
    {
        float lowest = float.MaxValue;
        foreach (Renderer renderer in obj.GetComponentsInChildren<Renderer>()) lowest = Mathf.Min(lowest, renderer.bounds.min.y);
        return lowest == float.MaxValue ? 0f : obj.transform.position.y - lowest;
    }
}

// Keeps an object standing on the floor. The floor height can change after it lands: ARCore finds
// the real floor after a guess, or corrects it after tracking was lost, so it follows, dropping softly.
public class FloorSnap : MonoBehaviour
{
    // how far above the floor the pivot sits
    public float lift;

    void LateUpdate()
    {
        Vector3 position = transform.position;
        float target = ARWorld.FloorY + lift;
        if (Mathf.Abs(position.y - target) < 0.002f) return;
        position.y = Mathf.MoveTowards(position.y, target, 2.5f * Time.deltaTime);
        transform.position = position;
    }
}
