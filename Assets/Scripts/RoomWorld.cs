using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// Turns the scanned room into the outbreak, creeping out from the player's feet (RotMap): cracked, bloody concrete over the real floor, ruined brick
// all round the room, from the wall distances RoomScan measures, and rusted metal over tables, each at
// its real size and place. Real furniture the phone can measure still shows in front.
public class RoomWorld : MonoBehaviour
{
    const float RefreshSeconds = 0.5f;
    const float WallHeight = 2.4f;
    const float MinTableArea = 0.12f;
    // the floor is drawn around the player and fades out, past the part that has been scanned
    const float FloorRadius = 5f;
    const float FloorSolidRadius = 3.2f;

    class Surface
    {
        public GameObject holder;
        public MeshFilter filter;
        public MeshRenderer renderer;
        public Vector2 size;
        public Vector3 center;
    }

    ARPlaneManager planes;
    Camera arCamera;
    GameObject floor;
    MeshFilter walls;
    int wallsVersion = -1;
    Transform root;
    Material wallMaterial;
    Material tableMaterial;
    readonly Dictionary<TrackableId, Surface> surfaces = new Dictionary<TrackableId, Surface>();
    readonly HashSet<TrackableId> seen = new HashSet<TrackableId>();
    readonly List<TrackableId> gone = new List<TrackableId>();
    float nextRefresh;
    bool visible;

    // the rot, and the texture every ruined surface reads it from
    readonly RotMap rot = new RotMap();
    Texture2D rotTexture;
    const float RotStep = 1f / 20f;
    float nextRot;
    static readonly int RotTex = Shader.PropertyToID("_RotTex"), RotNoiseTex = Shader.PropertyToID("_RotNoise");
    static readonly int RotScale = Shader.PropertyToID("_RotScale"), RotFloor = Shader.PropertyToID("_RotFloor");
    // the grade follows the rot slowly, so the light drains away instead of switching
    const float GradeSeconds = 2.5f;
    float grade;
    // how grown each thing on the walls is; it comes out of the wall once the rot is there
    readonly float[] grown = new float[PropSlots];
    readonly Vector3[] propScale = new Vector3[PropSlots];
    const float RotReached = 0.8f, GrowSeconds = 0.7f;

    public static RoomWorld Attach(Camera camera)
    {
        if (camera == null) return null;
        Shader shader = Resources.Load<Shader>("Shaders/RoomSkin");
        if (shader == null) return null;

        RoomWorld world = camera.gameObject.AddComponent<RoomWorld>();
        world.Setup(camera, shader);
        return world;
    }

    void Setup(Camera camera, Shader shader)
    {
        arCamera = camera;
        root = new GameObject("RoomWorld").transform;
        planes = FindAnyObjectByType<ARPlaneManager>();
        // the scenes only ask for level surfaces; walls ARCore can track help RoomScan
        if (planes != null) planes.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;

        wallMaterial = NewMaterial(shader, "Room/Wall", 0.2f);
        tableMaterial = NewMaterial(shader, "Room/Metal", 0.07f);

        GameObject wallRing = new GameObject("RuinedWalls");
        wallRing.transform.SetParent(root, false);
        walls = wallRing.AddComponent<MeshFilter>();
        walls.mesh = new Mesh();
        SetUpRenderer(wallRing.AddComponent<MeshRenderer>(), wallMaterial);
        LoadProps();
        SetUpRot();

        floor = new GameObject("RuinedFloor");
        floor.transform.SetParent(root, false);
        floor.AddComponent<MeshFilter>().mesh = FloorMesh();
        SetUpRenderer(floor.AddComponent<MeshRenderer>(), NewMaterial(shader, "Room/Floor", 0.15f));
        SetVisible(false);
    }

    static Material NewMaterial(Shader shader, string texture, float bias)
    {
        Material material = new Material(shader) { mainTexture = Resources.Load<Texture2D>(texture) };
        Texture2D bumps = Resources.Load<Texture2D>(texture + "_normal");
        if (bumps != null) material.SetTexture("_BumpMap", bumps);
        material.SetFloat("_Bias", bias);
        return material;
    }

    static void SetUpRenderer(MeshRenderer renderer, Material material)
    {
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    void OnDestroy()
    {
        RoomScan.Seen -= OnSeen;
        if (root != null) Destroy(root.gameObject);
        if (rotTexture != null) Destroy(rotTexture);
    }

    // ---------- Rot ----------

    void SetUpRot()
    {
        rotTexture = new Texture2D(RotMap.Size, RotMap.Size, TextureFormat.R8, false, true)
        {
            // the grid repeats as the player walks, and so does the texture
            wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "Rot",
        };
        Shader.SetGlobalTexture(RotTex, rotTexture);
        Shader.SetGlobalTexture(RotNoiseTex, RotNoise.Texture());
        Shader.SetGlobalFloat(RotScale, 1f / RotMap.Width);
        UploadRot();
        RoomScan.Seen += OnSeen;
    }

    void OnSeen(Vector3 from, Vector3 to)
    {
        if (visible) rot.See(from.x, from.z, to.x, to.z);
    }

    void UploadRot()
    {
        rotTexture.LoadRawTextureData(rot.Pixels);
        rotTexture.Apply(false);
    }

    void SpreadRot()
    {
        Vector3 player = arCamera.transform.position;
        Shader.SetGlobalFloat(RotFloor, ARWorld.FloorY);
        // it waits for the real floor: until then there is nothing for it to creep over
        if (ShowForPreview) rot.Fill();
        else if (Time.time < nextRot || !ARWorld.HasRealFloor) return;
        else rot.Tick(RotStep, player.x, player.z);
        nextRot = Time.time + RotStep;
        UploadRot();
        grade = Mathf.MoveTowards(grade, rot.Around(player.x, player.z), RotStep / GradeSeconds);
        if (PostFX.Instance != null) PostFX.Instance.SetRuined(grade);
    }

    // pipes, boards and vents push out of the wall where it has turned
    void GrowProps()
    {
        for (int slot = 0; slot < PropSlots; slot++)
        {
            Transform prop = props[slot];
            if (prop == null || !prop.gameObject.activeSelf || grown[slot] >= 1f) continue;
            if (grown[slot] <= 0f && rot.Value(prop.position.x, prop.position.z) < RotReached && !ShowForPreview) continue;
            grown[slot] = ShowForPreview ? 1f : Mathf.Min(grown[slot] + (Time.deltaTime / GrowSeconds), 1f);
            prop.localScale = propScale[slot] * Mathf.SmoothStep(0.001f, 1f, grown[slot]);
        }
    }

    // the screen pictures draw a fight without starting one
    public static bool ShowForPreview;

    void Update()
    {
        GameControllerScript game = GameControllerScript.Instance;
        bool show = GameSettings.DrawRuinedRoom && game != null && game.Flow != null
            && (game.State != GameControllerScript.GameState.Intro || ShowForPreview);
        if (show != visible) SetVisible(show);
        if (!visible) return;

        SpreadRot();
        GrowProps();
        UpdateFloor();
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + RefreshSeconds;
        RefreshSurfaces();
        if (RoomScan.Version != wallsVersion && ARWorld.HasRealFloor)
        {
            wallsVersion = RoomScan.Version;
            BuildWalls(walls.sharedMesh);
            PlaceProps();
        }
    }

    void SetVisible(bool show)
    {
        visible = show;
        root.gameObject.SetActive(show);
        nextRefresh = 0f;
        // each visit breaks out afresh
        rot.Clear();
        grade = 0f;
        for (int i = 0; i < PropSlots; i++) HideProp(i);
        if (PostFX.Instance != null) PostFX.Instance.SetRuined(0f);
    }

    // ---------- Floor ----------

    void UpdateFloor()
    {
        bool known = ARWorld.HasRealFloor;
        if (floor.activeSelf != known) floor.SetActive(known);
        if (!known) return;
        // it moves in whole texture steps, so the cracks stay put while the player walks
        Vector3 position = arCamera.transform.position;
        floor.transform.position = new Vector3(Snap(position.x), ARWorld.FloorY, Snap(position.z));
    }

    const float FloorTile = 1.6f;

    static float Snap(float value) => Mathf.Round(value / FloorTile) * FloorTile;

    // a disc in rings, so the fade and the depth comparison stay smooth across it
    static Mesh FloorMesh()
    {
        const int rings = 10, segments = 32;
        Vector3[] vertices = new Vector3[(rings + 1) * segments];
        Vector2[] uvs = new Vector2[vertices.Length];
        Color[] colors = new Color[vertices.Length];
        int[] triangles = new int[rings * segments * 6];
        for (int r = 0; r <= rings; r++)
        {
            float radius = FloorRadius * r / rings;
            for (int s = 0; s < segments; s++)
            {
                int i = r * segments + s;
                float angle = Mathf.PI * 2f * s / segments;
                vertices[i] = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                uvs[i] = new Vector2(vertices[i].x, vertices[i].z) / FloorTile;
                colors[i] = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FloorSolidRadius, FloorRadius, radius)));
            }
        }
        for (int r = 0, t = 0; r < rings; r++)
        {
            for (int s = 0; s < segments; s++)
            {
                int a = r * segments + s, b = r * segments + (s + 1) % segments;
                AddQuad(triangles, ref t, a, b, a + segments, b + segments);
            }
        }
        return NewMesh(vertices, uvs, colors, triangles, Vector3.up);
    }

    // ---------- Walls ----------

    const int WallRows = 6;
    // metres of wall one copy of the texture covers
    const float WallTile = 1.4f;

    static readonly float[] smoothed = new float[RoomScan.Bins];
    static readonly List<Vector3> wallVertices = new List<Vector3>();
    static readonly List<Vector3> wallNormals = new List<Vector3>();
    static readonly List<Vector2> wallUVs = new List<Vector2>();
    static readonly List<Color> wallColors = new List<Color>();
    static readonly List<int> wallTriangles = new List<int>();

    // one strip all round the room: each direction RoomScan knows becomes a stretch of wall at its
    // distance, joined to its neighbours, from the floor to ceiling height. It fades out at the top and
    // where the next direction isn't known yet.
    static void BuildWalls(Mesh mesh)
    {
        const int bins = RoomScan.Bins;
        for (int i = 0; i < bins; i++) smoothed[i] = Smoothed(i);
        wallVertices.Clear();
        wallNormals.Clear();
        wallUVs.Clear();
        wallColors.Clear();
        wallTriangles.Clear();

        Vector3 centre = RoomScan.Centre;
        float floorY = ARWorld.FloorY, top = floorY + WallHeight, run = 0f;
        for (int i = 0; i < bins; i++)
        {
            float here = smoothed[i];
            if (here < 0f) continue;
            float before = smoothed[RoomScan.Wrap(i - 1)], after = smoothed[RoomScan.Wrap(i + 1)];
            Vector3 start = centre + Edge(i) * (before > 0f ? (here + before) / 2f : here);
            Vector3 end = centre + Edge(i + 1) * (after > 0f ? (here + after) / 2f : here);
            start.y = end.y = 0f;
            Vector3 along = end - start;
            float width = along.magnitude;
            if (width < 0.001f) continue;
            Vector3 normal = Vector3.Cross(along, Vector3.up).normalized;
            Vector3 toCentre = centre - start;
            toCentre.y = 0f;
            if (Vector3.Dot(normal, toCentre) < 0f) normal = -normal;

            int first = wallVertices.Count;
            for (int y = 0; y <= WallRows; y++)
            {
                float height = Mathf.Lerp(floorY, top, (float)y / WallRows);
                for (int x = 0; x <= 1; x++)
                {
                    Vector3 position = x == 0 ? start : end;
                    position.y = height;
                    wallVertices.Add(position);
                    wallNormals.Add(normal);
                    wallUVs.Add(new Vector2(run + x * width, height - floorY) / WallTile);
                    bool open = y == WallRows || (x == 0 && before < 0f) || (x == 1 && after < 0f);
                    wallColors.Add(new Color(1f, 1f, 1f, open ? 0f : 1f));
                }
            }
            for (int y = 0; y < WallRows; y++)
            {
                int a = first + y * 2;
                wallTriangles.Add(a);
                wallTriangles.Add(a + 2);
                wallTriangles.Add(a + 1);
                wallTriangles.Add(a + 1);
                wallTriangles.Add(a + 2);
                wallTriangles.Add(a + 3);
            }
            run += width;
        }

        mesh.Clear();
        mesh.SetVertices(wallVertices);
        mesh.SetNormals(wallNormals);
        mesh.SetUVs(0, wallUVs);
        mesh.SetColors(wallColors);
        mesh.SetTriangles(wallTriangles, 0);
        mesh.RecalculateBounds();
        if (wallVertices.Count > 0) mesh.RecalculateTangents();
    }

    // one odd reading shouldn't make a dent: the middle of a direction and its two neighbours
    static float Smoothed(int bin)
    {
        float here = RoomScan.Distance(bin);
        if (here < 0f) return -1f;
        float a = RoomScan.Distance(bin - 1), b = RoomScan.Distance(bin + 1);
        if (a < 0f || b < 0f) return here;
        return Mathf.Max(Mathf.Min(a, b), Mathf.Min(Mathf.Max(a, b), here));
    }

    // the line between direction bin - 1 and bin
    static Vector3 Edge(int bin)
    {
        float yaw = bin * RoomScan.BinAngle * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
    }

    // ---------- Things on the walls ----------

    // made in Blender by Tools~/Blender/walls.py; each sits at its own height above the floor
    static readonly string[] PropNames = { "Pipes", "BoardedWindow", "Poster", "Vent" };
    static readonly float[] PropHeights = { 1.3f, 0.85f, 1.1f, 0.3f };
    // one slot every 45 degrees; two of the eight stay bare so the room doesn't look decorated
    const int PropSlots = 8;
    static readonly int[] SlotProp = { 0, 2, -1, 1, 3, -1, 0, -1 };
    // the models face -Y in Blender, which arrives in Unity facing this way round
    static readonly Quaternion PropFront = Quaternion.identity;
    const float PropInset = 0.03f;

    GameObject[] propModels;
    Material[] propMaterials;
    readonly Transform[] props = new Transform[PropSlots];

    void LoadProps()
    {
        Shader shader = Resources.Load<Shader>("Shaders/RoomProp");
        propModels = new GameObject[PropNames.Length];
        propMaterials = new Material[PropNames.Length];
        for (int i = 0; i < PropNames.Length; i++)
        {
            propModels[i] = Resources.Load<GameObject>("WallProps/" + PropNames[i]);
            if (propModels[i] == null || shader == null) continue;
            Renderer model = propModels[i].GetComponentInChildren<Renderer>();
            Texture texture = model != null && model.sharedMaterial != null ? model.sharedMaterial.mainTexture : null;
            propMaterials[i] = new Material(shader) { mainTexture = texture };
        }
    }

    void HideProp(int slot)
    {
        grown[slot] = 0f;
        if (props[slot] != null) props[slot].localScale = propScale[slot] * 0.001f;
    }

    // the middle the walls were last measured from: when it moves, the slots are other stretches of wall
    Vector3 propsCentre;

    void PlaceProps()
    {
        const int bins = RoomScan.Bins, step = bins / PropSlots;
        Vector3 centre = RoomScan.Centre;
        if ((centre - propsCentre).sqrMagnitude > 0.01f) for (int i = 0; i < PropSlots; i++) HideProp(i);
        propsCentre = centre;
        for (int slot = 0; slot < PropSlots; slot++)
        {
            int kind = SlotProp[slot];
            if (kind < 0 || propModels[kind] == null) continue;
            int bin = slot * step + step / 2;
            // only on a stretch of wall known on both sides, so it isn't hanging past the end of one
            float here = smoothed[bin], left = smoothed[RoomScan.Wrap(bin - 2)], right = smoothed[RoomScan.Wrap(bin + 2)];
            bool known = here > 0f && left > 0f && right > 0f;
            if (!known)
            {
                if (props[slot] != null) props[slot].gameObject.SetActive(false);
                continue;
            }

            Vector3 a = centre + RoomScan.Direction(bin - 2) * left, b = centre + RoomScan.Direction(bin + 2) * right;
            Vector3 along = b - a;
            along.y = 0f;
            Vector3 inward = Vector3.Cross(along, Vector3.up).normalized;
            Vector3 point = centre + RoomScan.Direction(bin) * here;
            Vector3 toCentre = centre - point;
            toCentre.y = 0f;
            if (Vector3.Dot(inward, toCentre) < 0f) inward = -inward;
            point.y = ARWorld.FloorY + PropHeights[kind];
            Quaternion facing = Quaternion.LookRotation(inward) * PropFront;

            if (props[slot] == null)
            {
                GameObject prop = Instantiate(propModels[kind], root);
                foreach (Renderer r in prop.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = propMaterials[kind];
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                props[slot] = prop.transform;
                propScale[slot] = prop.transform.localScale;
                HideProp(slot);
            }
            props[slot].gameObject.SetActive(true);
            // measured at its full size, then put back to however far it has grown
            Vector3 now = props[slot].localScale;
            props[slot].localScale = propScale[slot];
            // its back against the wall: half its depth out from it, and a little more
            point += inward * (PropInset + HalfDepth(props[slot], facing, inward));
            props[slot].SetPositionAndRotation(point, facing);
            props[slot].localScale = now;
        }
    }

    // how far a model reaches out from its middle in one direction, from its mesh's own box
    static float HalfDepth(Transform prop, Quaternion facing, Vector3 direction)
    {
        MeshFilter mesh = prop.GetComponentInChildren<MeshFilter>();
        if (mesh == null || mesh.sharedMesh == null) return 0.05f;
        Transform part = mesh.transform;
        Quaternion partRotation = facing * Quaternion.Inverse(prop.rotation) * part.rotation;
        Vector3 local = Quaternion.Inverse(partRotation) * direction;
        Vector3 extents = Vector3.Scale(mesh.sharedMesh.bounds.extents, part.lossyScale);
        Vector3 offset = Vector3.Scale(mesh.sharedMesh.bounds.center, part.lossyScale);
        return Mathf.Abs(local.x) * extents.x + Mathf.Abs(local.y) * extents.y + Mathf.Abs(local.z) * extents.z - Vector3.Dot(local, offset);
    }

    // ---------- Tables ----------

    void RefreshSurfaces()
    {
        if (planes == null) return;
        seen.Clear();
        foreach (ARPlane plane in planes.trackables)
        {
            if (plane.subsumedBy != null || plane.trackingState != TrackingState.Tracking) continue;
            if (IsTable(plane)) UpdateSurface(plane);
        }

        gone.Clear();
        foreach (TrackableId id in surfaces.Keys) if (!seen.Contains(id)) gone.Add(id);
        foreach (TrackableId id in gone)
        {
            Destroy(surfaces[id].filter.sharedMesh);
            Destroy(surfaces[id].holder);
            surfaces.Remove(id);
        }
    }

    static bool IsTable(ARPlane plane)
    {
        if (plane.alignment != PlaneAlignment.HorizontalUp || !ARWorld.HasRealFloor) return false;
        return plane.center.y - ARWorld.FloorY > 0.25f && plane.size.x * plane.size.y >= MinTableArea;
    }

    void UpdateSurface(ARPlane plane)
    {
        surfaces.TryGetValue(plane.trackableId, out Surface surface);
        if (surface != null)
        {
            seen.Add(plane.trackableId);
            // rebuild only once the phone's idea of the surface has moved on
            if ((surface.size - plane.size).sqrMagnitude < 0.0025f && (surface.center - plane.center).sqrMagnitude < 0.0009f) return;
        }

        Mesh mesh = TableMesh(plane);
        if (mesh == null) return;

        if (surface == null)
        {
            surface = new Surface { holder = new GameObject("Table") };
            surface.holder.transform.SetParent(root, false);
            surface.filter = surface.holder.AddComponent<MeshFilter>();
            surface.renderer = surface.holder.AddComponent<MeshRenderer>();
            surfaces[plane.trackableId] = surface;
        }
        else
        {
            Destroy(surface.filter.sharedMesh);
        }
        surface.size = plane.size;
        surface.center = plane.center;
        surface.filter.sharedMesh = mesh;
        SetUpRenderer(surface.renderer, tableMaterial);
        seen.Add(plane.trackableId);
    }

    // the exact outline the phone traced; plane outlines are always convex, so a fan fills them
    static Mesh TableMesh(ARPlane plane)
    {
        int count = plane.boundary.Length;
        if (count < 3) return null;
        Vector3[] vertices = new Vector3[count + 1];
        Vector2[] uvs = new Vector2[count + 1];
        Color[] colors = new Color[count + 1];
        int[] triangles = new int[count * 3];
        vertices[0] = plane.center;
        uvs[0] = plane.centerInPlaneSpace / 0.8f;
        colors[0] = Color.white;
        for (int i = 0; i < count; i++)
        {
            Vector2 point = plane.boundary[i];
            vertices[i + 1] = plane.transform.TransformPoint(new Vector3(point.x, 0f, point.y));
            uvs[i + 1] = point / 0.8f;
            colors[i + 1] = Color.white;
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = i + 1;
            triangles[i * 3 + 2] = (i + 1) % count + 1;
        }
        return NewMesh(vertices, uvs, colors, triangles, Vector3.up);
    }

    // ---------- Mesh helpers ----------

    static void AddQuad(int[] triangles, ref int t, int a, int b, int c, int d)
    {
        triangles[t++] = a;
        triangles[t++] = c;
        triangles[t++] = b;
        triangles[t++] = b;
        triangles[t++] = c;
        triangles[t++] = d;
    }

    // flat surfaces: one normal for all, and tangents for the bumps
    static Mesh NewMesh(Vector3[] vertices, Vector2[] uvs, Color[] colors, int[] triangles, Vector3 normal)
    {
        Vector3[] normals = new Vector3[vertices.Length];
        for (int i = 0; i < normals.Length; i++) normals[i] = normal;
        Mesh mesh = new Mesh { vertices = vertices, normals = normals, uv = uvs, colors = colors, triangles = triangles };
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }
}
