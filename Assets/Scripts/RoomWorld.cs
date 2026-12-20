using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// Turns the scanned room into the outbreak: cracked, bloody concrete over the real floor, ruined brick
// over the walls and rusted metal over tables, each at its real size and place. Real furniture the
// phone can measure still shows in front. The phone only finds large flat surfaces, so what it
// doesn't find stays as the camera sees it.
public class RoomWorld : MonoBehaviour
{
    const float RefreshSeconds = 0.5f;
    const float WallHeight = 2.4f;
    const float MinWallWidth = 0.6f;
    const float MinTableArea = 0.12f;
    // the floor is drawn around the player and fades out, past the part that has been scanned
    const float FloorRadius = 5f;
    const float FloorSolidRadius = 3.2f;

    enum Kind { Wall, Table }

    class Surface
    {
        public GameObject holder;
        public MeshFilter filter;
        public MeshRenderer renderer;
        public Kind kind;
        public Vector2 size;
        public Vector3 center;
    }

    ARPlaneManager planes;
    Camera arCamera;
    GameObject floor;
    Transform root;
    Material wallMaterial;
    Material tableMaterial;
    readonly Dictionary<TrackableId, Surface> surfaces = new Dictionary<TrackableId, Surface>();
    readonly HashSet<TrackableId> seen = new HashSet<TrackableId>();
    readonly List<TrackableId> gone = new List<TrackableId>();
    float nextRefresh;
    bool visible;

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
        // the scenes only ask for level surfaces; walls are needed here
        if (planes != null) planes.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;

        wallMaterial = NewMaterial(shader, "Room/Wall", 0.2f);
        tableMaterial = NewMaterial(shader, "Room/Metal", 0.07f);

        floor = new GameObject("RuinedFloor");
        floor.transform.SetParent(root, false);
        floor.AddComponent<MeshFilter>().mesh = FloorMesh();
        SetUpRenderer(floor.AddComponent<MeshRenderer>(), NewMaterial(shader, "Room/Floor", 0.15f));
        SetVisible(false);
    }

    static Material NewMaterial(Shader shader, string texture, float bias)
    {
        Material material = new Material(shader) { mainTexture = Resources.Load<Texture2D>(texture) };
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
        if (root != null) Destroy(root.gameObject);
    }

    void Update()
    {
        GameControllerScript game = GameControllerScript.Instance;
        bool show = GameSettings.RuinedRoom && game != null && game.Flow != null && game.State != GameControllerScript.GameState.Intro;
        if (show != visible) SetVisible(show);
        if (!visible) return;

        UpdateFloor();
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + RefreshSeconds;
        RefreshSurfaces();
    }

    void SetVisible(bool show)
    {
        visible = show;
        root.gameObject.SetActive(show);
        nextRefresh = 0f;
        if (PostFX.Instance != null) PostFX.Instance.SetRuined(show);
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
        return NewMesh(vertices, uvs, colors, triangles);
    }

    // ---------- Walls and tables ----------

    void RefreshSurfaces()
    {
        if (planes == null) return;
        seen.Clear();
        foreach (ARPlane plane in planes.trackables)
        {
            if (plane.subsumedBy != null || plane.trackingState != TrackingState.Tracking) continue;
            if (plane.alignment == PlaneAlignment.Vertical) UpdateSurface(plane, Kind.Wall);
            else if (IsTable(plane)) UpdateSurface(plane, Kind.Table);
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

    void UpdateSurface(ARPlane plane, Kind kind)
    {
        surfaces.TryGetValue(plane.trackableId, out Surface surface);
        if (surface != null && surface.kind == kind)
        {
            seen.Add(plane.trackableId);
            // rebuild only once the phone's idea of the surface has moved on
            if ((surface.size - plane.size).sqrMagnitude < 0.0025f && (surface.center - plane.center).sqrMagnitude < 0.0009f) return;
        }

        Mesh mesh = kind == Kind.Wall ? WallMesh(plane) : TableMesh(plane);
        if (mesh == null) return;

        if (surface == null)
        {
            surface = new Surface { holder = new GameObject(kind.ToString()) };
            surface.holder.transform.SetParent(root, false);
            surface.filter = surface.holder.AddComponent<MeshFilter>();
            surface.renderer = surface.holder.AddComponent<MeshRenderer>();
            surfaces[plane.trackableId] = surface;
        }
        else
        {
            Destroy(surface.filter.sharedMesh);
        }
        surface.kind = kind;
        surface.size = plane.size;
        surface.center = plane.center;
        surface.filter.sharedMesh = mesh;
        SetUpRenderer(surface.renderer, kind == Kind.Wall ? wallMaterial : tableMaterial);
        seen.Add(plane.trackableId);
    }

    // as wide as the phone has seen, but always from the floor up to ceiling height: the phone rarely
    // catches a whole plain wall
    static Mesh WallMesh(ARPlane plane)
    {
        if (!ARWorld.HasRealFloor || plane.boundary.Length < 3) return null;
        Vector3 normal = plane.normal;
        normal.y = 0f;
        if (normal.sqrMagnitude < 0.01f) return null;
        Vector3 along = Vector3.Cross(Vector3.up, normal.normalized);

        Vector3 center = plane.center;
        float left = float.MaxValue, right = float.MinValue, top = ARWorld.FloorY + WallHeight;
        foreach (Vector2 point in plane.boundary)
        {
            Vector3 world = plane.transform.TransformPoint(new Vector3(point.x, 0f, point.y));
            float offset = Vector3.Dot(world - center, along);
            left = Mathf.Min(left, offset);
            right = Mathf.Max(right, offset);
            top = Mathf.Max(top, world.y);
        }
        if (right - left < MinWallWidth) return null;

        const int columns = 10, rows = 8;
        Vector3[] vertices = new Vector3[(columns + 1) * (rows + 1)];
        Vector2[] uvs = new Vector2[vertices.Length];
        Color[] colors = new Color[vertices.Length];
        int[] triangles = new int[columns * rows * 6];
        for (int y = 0, i = 0; y <= rows; y++)
        {
            float height = Mathf.Lerp(ARWorld.FloorY, top, (float)y / rows);
            for (int x = 0; x <= columns; x++, i++)
            {
                float offset = Mathf.Lerp(left, right, (float)x / columns);
                Vector3 position = center + along * offset;
                position.y = height;
                vertices[i] = position;
                uvs[i] = new Vector2(offset, height - ARWorld.FloorY) / 1.4f;
                // soft at the sides and top, where the scan ran out
                bool edge = x == 0 || x == columns || y == rows;
                colors[i] = new Color(1f, 1f, 1f, edge ? 0f : 1f);
            }
        }
        for (int y = 0, t = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                int a = y * (columns + 1) + x;
                AddQuad(triangles, ref t, a, a + 1, a + columns + 1, a + columns + 2);
            }
        }
        return NewMesh(vertices, uvs, colors, triangles);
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
        return NewMesh(vertices, uvs, colors, triangles);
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

    static Mesh NewMesh(Vector3[] vertices, Vector2[] uvs, Color[] colors, int[] triangles)
    {
        Mesh mesh = new Mesh { vertices = vertices, uv = uvs, colors = colors, triangles = triangles };
        mesh.RecalculateBounds();
        return mesh;
    }
}
