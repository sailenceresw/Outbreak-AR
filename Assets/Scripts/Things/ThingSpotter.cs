using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// Finds the real things around the player with the game's own model, so the outbreak can take them too. The model
// says what is where in the picture; the phone's depth says where that is in the room. LookPace decides when it may
// look, so a warm phone is left alone, and no picture is kept or sent anywhere.
public class ThingSpotter : MonoBehaviour
{
    public static ThingSpotter Instance { get; private set; }

    // a thing is certain: what it is, and points on it with the way each one faces
    public event System.Action<KnownThing, List<Pose>> Found;
    // someone real is in the room
    public event System.Action PersonSeen;

    public readonly ThingMemory Memory = new ThingMemory();

    readonly LookPace pace = new LookPace();
    readonly List<SpottedThing> spotted = new List<SpottedThing>();
    static readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();

    // rays through the middle part of a thing's box: its edges are mostly the room behind it
    const int RaysAcross = 4, RaysDown = 3;
    const float Middle = 0.65f;
    const int FewestHits = 4;
    const float Furthest = 6f;
    // someone lying in a picture on the wall is not in the room: a real person is tall in the view, twice running
    const float PersonTall = 0.35f, PersonAgain = 2f;
    float personAt = -100f;

    Camera view;
    ARCameraManager pictures;
    ARRaycastManager raycasts;
    Quaternion lastRotation;
    Vector3 lastPosition;
    float turnSpeed, walkSpeed;
    byte[] rgb;
    bool looking;

    // metres a second the player is moving, evened out
    public float WalkSpeed => walkSpeed;

    public static ThingSpotter Attach(Camera camera)
    {
        if (camera == null) return null;
        ThingSpotter spotter = camera.gameObject.AddComponent<ThingSpotter>();
        spotter.view = camera;
        spotter.pictures = camera.GetComponent<ARCameraManager>();
        spotter.lastRotation = camera.transform.rotation;
        spotter.lastPosition = camera.transform.position;
        Instance = spotter;
        return spotter;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (Time.deltaTime <= 0f) return;
        Transform eye = view.transform;
        float blend = Mathf.Clamp01(Time.deltaTime * 6f);
        turnSpeed = Mathf.Lerp(turnSpeed, Quaternion.Angle(lastRotation, eye.rotation) / Time.deltaTime, blend);
        walkSpeed = Mathf.Lerp(walkSpeed, Vector3.Distance(lastPosition, eye.position) / Time.deltaTime, blend);
        lastRotation = eye.rotation;
        lastPosition = eye.position;

        ISpotter spotter = KitServices.Spotter;
        if (spotter == null || looking || spotter.Busy || !Wanted() || !ARWorld.HasRealFloor) return;
        if (!pace.ShouldLook(Time.time, eye.eulerAngles.y, eye.position.x, eye.position.z, turnSpeed, walkSpeed, PhoneHeat.Level)) return;
        if (spotter.GetReady()) StartCoroutine(Look(spotter));
    }

    // while scanning and fighting; never behind a menu or a story scene, or on a phone that's already struggling
    static bool Wanted()
    {
        GameControllerScript game = GameControllerScript.Instance;
        if (game == null || PauseMenu.IsOpen || SafetyNote.IsOpen || !GameSettings.DrawRuinedRoom) return false;
        return game.State == GameControllerScript.GameState.Scanning || game.State == GameControllerScript.GameState.Playing;
    }

    IEnumerator Look(ISpotter spotter)
    {
        if (pictures == null || !pictures.TryAcquireLatestCpuImage(out XRCpuImage picture)) yield break;
        looking = true;
        var fit = new PictureFit(picture.width, picture.height, spotter.Width, spotter.Height);
        var request = new XRCpuImage.ConversionParams
        {
            inputRect = new RectInt(fit.left, fit.top, fit.width, fit.height),
            outputDimensions = new Vector2Int(Mathf.Min(spotter.Width, fit.width), Mathf.Min(spotter.Height, fit.height)),
            outputFormat = TextureFormat.RGB24,
            // the camera sees the room upside down when the phone is held the other way round
            transformation = Screen.orientation == ScreenOrientation.LandscapeRight
                ? XRCpuImage.Transformation.MirrorX | XRCpuImage.Transformation.MirrorY : XRCpuImage.Transformation.None,
        };
        XRCpuImage.AsyncConversion conversion = picture.ConvertAsync(request);
        picture.Dispose();
        while (!conversion.status.IsDone()) yield return null;

        bool usable = conversion.status == XRCpuImage.AsyncConversionStatus.Ready
            && request.outputDimensions.x == spotter.Width && request.outputDimensions.y == spotter.Height;
        if (usable)
        {
            var data = conversion.GetData<byte>();
            if (rgb == null || rgb.Length != data.Length) rgb = new byte[data.Length];
            data.CopyTo(rgb);
        }
        conversion.Dispose();
        looking = false;
        if (!usable) yield break;

        Vector3 from = view.transform.position;
        Quaternion facing = view.transform.rotation;
        spotter.Look(rgb, (boxes, scores) =>
        {
            // the answer comes a few frames later; if the view has moved on, its places are wrong
            if (this == null || Quaternion.Angle(facing, view.transform.rotation) > 6f || Vector3.Distance(from, view.transform.position) > 0.15f) return;
            ThingReader.Read(boxes, scores, spotted);
            foreach (SpottedThing thing in spotted) Place(thing, fit);
        });
    }

    void Place(SpottedThing thing, PictureFit fit)
    {
        if (thing.kind == ThingKind.Person)
        {
            if (thing.height < PersonTall) return;
            if (Time.time - personAt < PersonAgain) PersonSeen?.Invoke();
            personAt = Time.time;
            return;
        }
        if (raycasts == null && ARWorld.PlaneManager != null) raycasts = ARWorld.PlaneManager.GetComponent<ARRaycastManager>();
        if (raycasts == null) return;

        List<Pose> points = new List<Pose>();
        for (int i = 0; i < RaysAcross * RaysDown; i++)
        {
            float across = (((i % RaysAcross) + 0.5f) / RaysAcross) - 0.5f, down = (((i / RaysAcross) + 0.5f) / RaysDown) - 0.5f;
            fit.ToScreen(thing.x + (across * thing.width * Middle), thing.y + (down * thing.height * Middle), Screen.width, Screen.height,
                out float x, out float y);
            if (x < 0f || y < 0f || x > Screen.width || y > Screen.height) continue;
            if (raycasts.Raycast(new Vector2(x, y), hits, TrackableType.Depth | TrackableType.PlaneWithinPolygon)) points.Add(hits[0].pose);
        }
        if (points.Count < FewestHits) return;

        // the middle one by distance: a ray or two always slips past to the wall
        Vector3 eye = view.transform.position;
        points.Sort((a, b) => (a.position - eye).sqrMagnitude.CompareTo((b.position - eye).sqrMagnitude));
        Vector3 centre = points[points.Count / 2].position;
        float distance = Vector3.Distance(centre, eye);
        if (distance > Furthest) return;
        float half = distance * Mathf.Tan(Camera.VerticalToHorizontalFieldOfView(view.fieldOfView, view.aspect) * 0.5f * Mathf.Deg2Rad) * thing.width;
        points.RemoveAll(point => Vector3.Distance(point.position, centre) > Mathf.Max(half * 1.3f, 0.5f));

        KnownThing certain = Memory.See(thing.kind, centre.x, centre.y, centre.z, Mathf.Clamp(half, 0.2f, 2.5f));
        if (certain != null) Found?.Invoke(certain, points);
    }
}
