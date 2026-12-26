using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// Measures how far the room's walls are in every direction around the player. ARCore only reports a
// wall as a plane when it has enough pattern to track, so plain painted walls are rarely found that
// way. The phone's depth estimate sees them anyway: a few rays a frame are cast into it, and every hit
// between knee and head height counts toward the wall in its direction. Walls ARCore did find are
// added as well.
public class RoomScan : MonoBehaviour
{
    public const int Bins = 72;
    public const float BinAngle = 360f / Bins;
    // a direction counts as known after this many hits
    const int MinSamples = 3;
    const int Keep = 16;
    const float CastSeconds = 0.1f;
    const int RaysPerCast = 6;
    const float LowestHit = 0.35f, HighestHit = 2.1f;
    const float NearestWall = 0.45f, FarthestWall = 7f;

    public static RoomScan Instance { get; private set; }

    // changes whenever a direction's distance does, so the walls are only rebuilt when needed
    public static int Version => Instance != null ? Instance.version : 0;
    public static Vector3 Centre => Instance != null ? Instance.centre : Vector3.zero;

    readonly float[,] samples = new float[Bins, Keep];
    readonly int[] count = new int[Bins];
    readonly int[] next = new int[Bins];
    readonly float[] distance = new float[Bins];
    // when each direction first seemed nearer than its wall: someone passing, until it stays
    readonly float[] nearerSince = new float[Bins];
    readonly float[] sorted = new float[Keep];
    static readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();

    Camera arCamera;
    ARRaycastManager raycasts;
    Vector3 centre;
    bool hasCentre;
    int version;
    readonly float[] moved = new float[Bins];
    // where the phone last measured something, for the rot to follow
    public static event System.Action<Vector3, Vector3> Seen;
    float nextLeaveCheck;
    int row;
    float nextCast, nextPlanes;

    public static RoomScan Attach(Camera camera)
    {
        if (camera == null) return null;
        RoomScan scan = camera.gameObject.AddComponent<RoomScan>();
        scan.arCamera = camera;
        Instance = scan;
        return scan;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        for (int i = 0; i < Bins; i++)
        {
            distance[i] = -1f;
            nearerSince[i] = WallGuard.NotWaiting;
        }
        // the raycast manager belongs beside the plane manager, on the XR origin
        ARPlaneManager planes = FindAnyObjectByType<ARPlaneManager>();
        if (planes == null) return;
        raycasts = planes.GetComponent<ARRaycastManager>();
        if (raycasts == null) raycasts = planes.gameObject.AddComponent<ARRaycastManager>();
    }

    // the distance to the wall in a direction, or -1 when it isn't known yet
    public static float Distance(int bin) => Instance != null ? Instance.distance[Wrap(bin)] : -1f;

    public static bool TryGetWallPoint(int bin, out Vector3 point)
    {
        float d = Distance(bin);
        point = Vector3.zero;
        if (d < 0f) return false;
        point = Instance.centre + Direction(bin) * d;
        point.y = ARWorld.FloorY;
        return true;
    }

    public static int Wrap(int bin) => (bin % Bins + Bins) % Bins;
    public static int BinOf(float yaw) => Mathf.FloorToInt(Mathf.Repeat(yaw, 360f) / BinAngle) % Bins;

    // the middle of a direction's slice, flat on the floor
    public static Vector3 Direction(int bin)
    {
        float yaw = (bin + 0.5f) * BinAngle * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
    }

    public static float KnownFraction()
    {
        if (Instance == null) return 0f;
        int known = 0;
        for (int i = 0; i < Bins; i++) if (Instance.distance[i] > 0f) known++;
        return (float)known / Bins;
    }

    // the screen pictures have no camera to measure with: they hand over a made-up room
    public void Preview(Vector3 middle, System.Func<int, float> distanceOf)
    {
        centre = middle;
        hasCentre = true;
        for (int i = 0; i < Bins; i++) distance[i] = distanceOf(i);
        version++;
    }

    void Update()
    {
        if (arCamera == null) return;
        if (!hasCentre)
        {
            centre = arCamera.transform.position;
            hasCentre = true;
        }

        float now = Time.unscaledTime;
        if (raycasts != null && raycasts.enabled && now >= nextCast)
        {
            nextCast = now + CastSeconds;
            CastRow();
        }
        if (now >= nextLeaveCheck)
        {
            nextLeaveCheck = now + 0.5f;
            FollowPlayer();
        }
        if (now >= nextPlanes)
        {
            nextPlanes = now + 0.5f;
            AddPlaneWalls();
        }
    }

    // out of this room and into the next: the walls are kept, but measured from where the player is now
    void FollowPlayer()
    {
        Vector3 walked = arCamera.transform.position - centre;
        if (!WallRing.HasLeft(distance, walked.x, walked.z)) return;
        WallRing.Move(distance, walked.x, walked.z, moved);
        centre = arCamera.transform.position;
        for (int i = 0; i < Bins; i++)
        {
            distance[i] = moved[i];
            nearerSince[i] = WallGuard.NotWaiting;
            // what's known counts as a few readings, so fresh ones soon correct it
            count[i] = next[i] = moved[i] > 0f ? MinSamples : 0;
            for (int s = 0; s < count[i]; s++) samples[i, s] = moved[i];
        }
        version++;
    }

    // a row of rays across the screen, at three heights in turn, each a little to the side of the last
    void CastRow()
    {
        float y = Screen.height * (0.35f + 0.15f * (row % 3));
        float shift = ((row * 7) % 10) / 10f;
        row++;
        for (int i = 0; i < RaysPerCast; i++)
        {
            float x = Screen.width * (i + shift) / RaysPerCast;
            if (!raycasts.Raycast(new Vector2(x, y), hits, TrackableType.Depth | TrackableType.FeaturePoint)) continue;
            ARWorld.OfferDepth(hits[0].pose.position);
            Seen?.Invoke(arCamera.transform.position, hits[0].pose.position);
            AddPoint(hits[0].pose.position, 1);
        }
    }

    // walls ARCore did track are more certain than single depth hits
    void AddPlaneWalls()
    {
        ARPlaneManager planes = ARWorld.PlaneManager;
        if (planes == null) return;
        foreach (ARPlane plane in planes.trackables)
        {
            if (plane.alignment != PlaneAlignment.Vertical || plane.trackingState != TrackingState.Tracking) continue;
            if (plane.subsumedBy != null) continue;
            Vector3 normal = plane.normal;
            normal.y = 0f;
            if (normal.sqrMagnitude < 0.01f) continue;
            Vector3 along = Vector3.Cross(Vector3.up, normal.normalized);
            float half = plane.size.x / 2f;
            for (float offset = -half; offset <= half; offset += 0.15f)
            {
                Vector3 point = plane.center + along * offset;
                point.y = ARWorld.FloorY + 1f;
                AddPoint(point, 2);
            }
        }
    }

    void AddPoint(Vector3 point, int weight)
    {
        float height = point.y - ARWorld.FloorY;
        if (height < LowestHit || height > HighestHit) return;
        Vector3 offset = point - centre;
        offset.y = 0f;
        float d = offset.magnitude;
        if (d < NearestWall || d > FarthestWall) return;

        int bin = BinOf(Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg);
        for (int w = 0; w < weight; w++)
        {
            samples[bin, next[bin]] = d;
            next[bin] = (next[bin] + 1) % Keep;
            if (count[bin] < Keep) count[bin]++;
        }
        UpdateDistance(bin);
    }

    // the far side of what was hit: a chair in front of the wall is hit sometimes, the wall most of the time
    void UpdateDistance(int bin)
    {
        int n = count[bin];
        if (n < MinSamples) return;
        for (int i = 0; i < n; i++) sorted[i] = samples[bin, i];
        System.Array.Sort(sorted, 0, n);
        float d = sorted[Mathf.Min(n - 1, Mathf.FloorToInt(n * 0.7f))];
        if (!WallGuard.Believe(distance[bin], d, Time.unscaledTime, ref nearerSince[bin])) return;
        if (Mathf.Abs(d - distance[bin]) < 0.05f) return;
        distance[bin] = d;
        version++;
    }
}
