using UnityEngine;

// The 3D model held for each gun. The pistol, sniper and crossbow are made for this game in
// Blender (Tools~/Blender); the others are low-poly CC0 models (Quaternius Ultimate Gun Pack), re-materialled as
// metal, polymer and wood. All are in Resources/Weapons.
// Shared by the game and the editor's first-person preview, so the preview shows exactly what plays.
public static class WeaponModels
{
    // the pack's models point their muzzle along -X with +Z up
    static readonly Vector3 ModelForward = Vector3.left;
    static readonly Vector3 ModelUp = Vector3.forward;

    struct HeldPose
    {
        public string resource;
        // overall length in the hand, in metres
        public float length;
        // where along the gun (0 = stock end, 1 = muzzle) the hand holds it; this point sits at the pistol's spot
        public float grip;
        // nudged from the pistol's spot so long guns sit lower and further right
        public Vector3 offset;
        // made in Blender (Tools~/Blender): already muzzle +Z, up +Y, so keep its own rotation
        public bool blender;
    }

    static HeldPose PoseFor(WeaponId id)
    {
        switch (id)
        {
            case WeaponId.Pistol:
                return new HeldPose { resource = "Weapons/Pistol", length = 0.207f, grip = 0.36f, offset = new Vector3(0f, -0.015f, 0f), blender = true };
            case WeaponId.Revolver:
                return new HeldPose { resource = "Weapons/Revolver", length = 0.28f, grip = 0.22f, offset = new Vector3(0f, -0.005f, 0f) };
            case WeaponId.Shotgun:
                return new HeldPose { resource = "Weapons/Shotgun", length = 0.75f, grip = 0.62f, offset = new Vector3(-0.01f, -0.035f, 0.24f) };
            case WeaponId.SMG:
                return new HeldPose { resource = "Weapons/SMG", length = 0.45f, grip = 0.45f, offset = new Vector3(0.02f, -0.02f, 0.05f) };
            case WeaponId.Rifle:
                return new HeldPose { resource = "Weapons/Rifle", length = 0.7f, grip = 0.6f, offset = new Vector3(0f, -0.045f, 0.24f) };
            case WeaponId.DMR:
                return new HeldPose { resource = "Weapons/Rifle", length = 0.74f, grip = 0.6f, offset = new Vector3(0f, -0.045f, 0.24f) };
            case WeaponId.AutoShotgun:
                return new HeldPose { resource = "Weapons/Shotgun", length = 0.75f, grip = 0.62f, offset = new Vector3(-0.01f, -0.035f, 0.24f) };
            case WeaponId.Sniper:
                return new HeldPose { resource = "Weapons/Sniper", length = 0.86f, grip = 0.58f, offset = new Vector3(0f, -0.05f, 0.26f), blender = true };
            case WeaponId.Crossbow:
                return new HeldPose { resource = "Weapons/Crossbow", length = 0.66f, grip = 0.5f, offset = new Vector3(0f, -0.05f, 0.2f), blender = true };
            default:
                return default;
        }
    }

    // true for guns that replace the scene's pistol model
    public static bool HasOwnModel(WeaponId id) => !string.IsNullOrEmpty(PoseFor(id).resource);

    // made in Blender, which also draws its shop picture
    public static bool FromBlender(WeaponId id) => PoseFor(id).blender;

    // the gun's model, parented to the gun transform (so recoil and sway move it); null for the pistol.
    // muzzleLocal is where shots and flashes start, in the gun transform's space.
    public static GameObject Create(WeaponId id, Transform gun, out Vector3 muzzleLocal)
    {
        muzzleLocal = new Vector3(0f, 0f, 0.25f);
        HeldPose pose = PoseFor(id);
        if (string.IsNullOrEmpty(pose.resource)) return null;
        GameObject prefab = Resources.Load<GameObject>(pose.resource);
        if (prefab == null) return null;

        GameObject holder = new GameObject(id + " Model");
        holder.transform.SetParent(gun, false);
        holder.layer = gun.gameObject.layer;

        GameObject model = Object.Instantiate(prefab, holder.transform, false);
        model.transform.localRotation = pose.blender ? prefab.transform.localRotation
            : Quaternion.Inverse(Quaternion.LookRotation(ModelForward, ModelUp));
        model.transform.localPosition = Vector3.zero;
        model.transform.localScale = Vector3.one;
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gun.gameObject.layer;
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // measure in the holder's space: +Z is now the muzzle direction
        Bounds bounds = LocalBounds(model, holder.transform);
        float scale = pose.length / Mathf.Max(bounds.size.z, 0.0001f);
        model.transform.localScale = Vector3.one * scale;
        bounds = LocalBounds(model, holder.transform);

        // put the grip point (and the middle of the gun's height) at the holder's origin
        Vector3 gripPoint = new Vector3(bounds.center.x, bounds.center.y, Mathf.Lerp(bounds.min.z, bounds.max.z, pose.grip));
        model.transform.localPosition = -gripPoint;
        holder.transform.localPosition = pose.offset;

        Material detailMaterial = null;
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.sharedMaterial == null) continue;
            detailMaterial = renderer.sharedMaterial;
            break;
        }

        if (id == WeaponId.DMR)
        {
            AddDetail(holder.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.07f, 0.28f),
                new Vector3(0.025f, 0.14f, 0.025f), Quaternion.Euler(90f, 0f, 0f), detailMaterial, gun.gameObject.layer);
        }
        else if (id == WeaponId.AutoShotgun)
        {
            AddDetail(holder.transform, PrimitiveType.Cylinder, new Vector3(0f, -0.1f, 0.36f),
                new Vector3(0.085f, 0.06f, 0.085f), Quaternion.identity, detailMaterial, gun.gameObject.layer);
        }

        muzzleLocal = pose.offset + new Vector3(0f, 0f, bounds.max.z - gripPoint.z);
        return holder;
    }

    static void AddDetail(Transform parent, PrimitiveType shape, Vector3 position, Vector3 scale,
        Quaternion rotation, Material material, int layer)
    {
        if (material == null) return;

        GameObject detail = GameObject.CreatePrimitive(shape);
        detail.name = "Weapon Detail";
        detail.transform.SetParent(parent, false);
        detail.transform.localPosition = position;
        detail.transform.localRotation = rotation;
        detail.transform.localScale = scale;
        detail.layer = layer;
        Collider collider = detail.GetComponent<Collider>();
        if (collider != null) Object.Destroy(collider);
        MeshRenderer renderer = detail.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Bounds LocalBounds(GameObject model, Transform space)
    {
        bool any = false;
        Bounds bounds = new Bounds();
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds mesh = filter.sharedMesh.bounds;
            Matrix4x4 toSpace = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mesh.center + Vector3.Scale(mesh.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 point = toSpace.MultiplyPoint3x4(corner);
                if (!any) { bounds = new Bounds(point, Vector3.zero); any = true; }
                else bounds.Encapsulate(point);
            }
        }
        return bounds;
    }
}
