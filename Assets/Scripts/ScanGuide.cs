using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// The 360° room scan: a ring of twelve directions around the player. A direction lights up once the
// phone has looked that way, and turns green once ARCore has found floor or a wall there. An arrow
// points to the nearest direction still dark, and START shows how much of the room is mapped.
// It sits on the screen's own canvas (the scan prompt is scaled up, which would blow the ring up too)
// and shows and hides with the scan prompt.
public class ScanGuide : MonoBehaviour
{
    const int Sectors = 12;
    const float SectorAngle = 360f / Sectors;
    // how long the phone has to face a direction before it counts as looked at
    const float LookTime = 0.35f;

    static readonly Color Dark = new Color(1f, 1f, 1f, 0.16f);
    static readonly Color Looked = new Color(1f, 1f, 1f, 0.55f);
    static readonly Color Mapped = new Color(0.45f, 0.95f, 0.35f, 0.95f);

    readonly Image[] segments = new Image[Sectors];
    readonly float[] lookedFor = new float[Sectors];
    readonly bool[] mapped = new bool[Sectors];
    RectTransform arrow;
    RectTransform facingMark;
    TMP_Text status;
    TMP_Text startLabel;
    string startText;
    Camera arCamera;
    Vector3 centre;
    float startYaw;
    bool started;
    // a new player only has to glance around, and doesn't have to find START
    bool quick;
    float scannedFor;
    float nextPlaneCheck;
    GameObject prompt;
    RectTransform content;
    bool shown;

    public static ScanGuide Attach(GameObject scanPrompt, TMP_Text template)
    {
        if (scanPrompt == null || template == null) return null;
        Canvas canvas = template.canvas.rootCanvas;
        ScanGuide existing = canvas.GetComponentInChildren<ScanGuide>(true);
        if (existing != null) return existing;

        // an invisible holder that is always on, so it can notice the prompt opening and closing
        GameObject holder = new GameObject("Scan Guide", typeof(RectTransform));
        holder.transform.SetParent(canvas.transform, false);
        RectTransform holderRect = (RectTransform)holder.transform;
        holderRect.anchorMin = Vector2.zero;
        holderRect.anchorMax = Vector2.one;
        holderRect.offsetMin = holderRect.offsetMax = Vector2.zero;

        GameObject ring = new GameObject("Ring", typeof(RectTransform));
        ring.transform.SetParent(holder.transform, false);
        RectTransform rect = (RectTransform)ring.transform;
        // top centre of the screen, above the instructions and the START button
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -24f);
        rect.sizeDelta = new Vector2(190f, 190f);
        ring.SetActive(false);

        ScanGuide guide = holder.AddComponent<ScanGuide>();
        guide.noteTemplate = template;
        guide.prompt = scanPrompt;
        guide.content = rect;
        guide.Build(template);
        foreach (Button button in scanPrompt.GetComponentsInChildren<Button>(true))
        {
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null || !label.text.ToUpper().Contains("START")) continue;
            guide.startLabel = label;
            guide.startText = label.text;
        }
        return guide;
    }

    void Build(TMP_Text template)
    {
        // a dark disc behind it, so it reads over a bright room
        Image back = NewImage("Back", UIStyle.Circle, new Color(0.03f, 0.04f, 0.03f, 0.6f), 1.08f);
        back.raycastTarget = false;

        // twelve slices of a disc, each a little short of 30° so there's a gap between them
        for (int i = 0; i < Sectors; i++)
        {
            Image slice = NewImage("Direction " + i, UIStyle.Circle, Dark, 1f);
            slice.type = Image.Type.Filled;
            slice.fillMethod = Image.FillMethod.Radial360;
            slice.fillOrigin = (int)Image.Origin360.Top;
            slice.fillClockwise = true;
            slice.fillAmount = (SectorAngle - 4f) / 360f;
            // sector i is centred on i * 30° clockwise from straight ahead
            slice.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(i * SectorAngle - SectorAngle / 2f + 2f));
            segments[i] = slice;
        }
        // the hole that makes the disc a ring
        NewImage("Hole", UIStyle.Circle, new Color(0.03f, 0.04f, 0.03f, 0.92f), 0.62f);

        // where the phone faces now: a small notch that turns with you
        Image notch = NewImage("Facing", GameFX.WhiteSprite, UIStyle.Gold, 1f);
        facingMark = notch.rectTransform;
        facingMark.anchorMin = facingMark.anchorMax = new Vector2(0.5f, 0.5f);
        facingMark.pivot = new Vector2(0.5f, -3.6f);
        facingMark.sizeDelta = new Vector2(8f, 22f);
        facingMark.anchoredPosition = Vector2.zero;

        // which way to turn next, outside the ring
        Image pointer = NewImage("Turn", UIStyle.Icon("Arrow") != null ? UIStyle.Icon("Arrow") : UIStyle.Circle, UIStyle.Toxic, 1f);
        arrow = pointer.rectTransform;
        arrow.anchorMin = arrow.anchorMax = new Vector2(0.5f, 0.5f);
        arrow.sizeDelta = new Vector2(34f, 34f);

        if (template != null)
        {
            status = Instantiate(template, content, false);
            foreach (Transform child in status.transform) Destroy(child.gameObject);
            status.gameObject.SetActive(true);
            status.name = "Scan Status";
            RectTransform rect = status.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(110f, 80f);
            status.enableAutoSizing = false;
            status.fontSize = 34f;
            status.richText = true;
            status.alignment = TextAlignmentOptions.Center;
            status.color = Color.white;
            status.raycastTarget = false;
        }
    }

    Image NewImage(string name, Sprite sprite, Color color, float scale)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(content, false);
        RectTransform rect = (RectTransform)obj.transform;
        rect.anchorMin = new Vector2(0.5f - scale / 2f, 0.5f - scale / 2f);
        rect.anchorMax = new Vector2(0.5f + scale / 2f, 0.5f + scale / 2f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = obj.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    // every visit to the scan screen starts afresh, with the room ahead as "front"
    void Begin()
    {
        started = false;
        scannedFor = 0f;
        GameControllerScript game = GameControllerScript.Instance;
        quick = game != null && game.Flow.FirstTime;
        for (int i = 0; i < Sectors; i++)
        {
            lookedFor[i] = 0f;
            mapped[i] = false;
            segments[i].color = Dark;
        }
    }

    void End()
    {
        if (startLabel != null && startText != null) startLabel.text = startText;
    }

    TMP_Text noteTemplate;

    static float Yaw(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

    int SectorOf(float yaw) => Mathf.FloorToInt(Mathf.Repeat(yaw - startYaw + SectorAngle / 2f, 360f) / SectorAngle) % Sectors;

    void Update()
    {
        bool show = prompt != null && prompt.activeInHierarchy;
        if (show != shown)
        {
            shown = show;
            content.gameObject.SetActive(show);
            if (show)
            {
                Begin();
                SafetyNote.ShowOnce(noteTemplate);
            }
            else End();
        }
        // nothing counts, and nothing starts by itself, while the player reads about their own safety
        if (!show || SafetyNote.IsOpen) return;

        if (arCamera == null) arCamera = Camera.main;
        if (arCamera == null) return;

        Vector3 forward = arCamera.transform.forward;
        forward.y = 0f;
        bool level = forward.sqrMagnitude > 0.05f;
        if (!started && level)
        {
            started = true;
            startYaw = Yaw(forward);
            centre = arCamera.transform.position;
        }
        if (!started) return;

        // looking: the phone held up (not at the ceiling or straight down) and facing one way a moment
        float yaw = Yaw(forward);
        int facing = SectorOf(yaw);
        if (level) lookedFor[facing] += Time.deltaTime;

        if (Time.time >= nextPlaneCheck)
        {
            nextPlaneCheck = Time.time + 0.5f;
            MarkPlanes();
        }

        int looked = 0, found = 0;
        for (int i = 0; i < Sectors; i++)
        {
            bool seen = lookedFor[i] >= LookTime;
            if (seen) looked++;
            if (seen && mapped[i]) found++;
            Color target = seen && mapped[i] ? Mapped : seen ? Looked : Dark;
            segments[i].color = Color.Lerp(segments[i].color, target, Time.deltaTime * 6f);
        }

        // the ring is drawn with straight ahead at the top; turning right moves the notch clockwise
        float relative = Mathf.DeltaAngle(startYaw, yaw);
        facingMark.localRotation = Quaternion.Euler(0f, 0f, -relative);

        // point at the nearest direction not yet looked at, left or right
        int target2 = -1;
        float best = float.MaxValue;
        for (int i = 0; i < Sectors; i++)
        {
            if (lookedFor[i] >= LookTime) continue;
            float turn = Mathf.DeltaAngle(relative, i * SectorAngle);
            if (Mathf.Abs(turn) < Mathf.Abs(best)) { best = turn; target2 = i; }
        }
        arrow.gameObject.SetActive(target2 >= 0);
        if (target2 >= 0)
        {
            bool right = best > 0f;
            arrow.anchoredPosition = new Vector2(right ? 128f : -128f, 0f);
            // the icon points down: a quarter turn either way points it right or left
            arrow.localRotation = Quaternion.Euler(0f, 0f, right ? 90f : -90f);
            float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.12f;
            arrow.localScale = Vector3.one * pulse;
        }

        int percent = Mathf.RoundToInt(100f * (looked + found) / (2f * Sectors));
        if (quick)
        {
            scannedFor += Time.deltaTime;
            percent = Mathf.RoundToInt(100f * QuickScan.Progress(ARWorld.HasRealFloor, looked));
            if (QuickScan.Ready(ARWorld.HasRealFloor, looked, scannedFor))
            {
                quick = false;
                GameControllerScript.Instance.OnStartButtonClicked();
                return;
            }
        }
        if (status != null)
        {
            status.text = percent >= 100 ? "<size=26>ROOM</size>\nREADY"
                : percent + "%\n<size=18>" + (target2 >= 0 ? (best > 0f ? "TURN RIGHT" : "TURN LEFT") : "MAPPING") + "</size>";
        }
        if (startLabel != null && startText != null)
        {
            startLabel.text = percent >= 100 ? startText : startText + "  " + percent + "%";
        }
    }

    // a direction is mapped when a floor or wall ARCore is tracking lies that way from where the scan began
    void MarkPlanes()
    {
        ARPlaneManager planes = ARWorld.PlaneManager;
        if (planes == null) return;
        foreach (ARPlane plane in planes.trackables)
        {
            if (plane.trackingState != TrackingState.Tracking) continue;
            Vector3 offset = plane.center - centre;
            offset.y = 0f;
            if (offset.sqrMagnitude < 0.09f)
            {
                // a floor patch right under the player: count each direction its edge reaches
                if (plane.alignment != PlaneAlignment.HorizontalUp) continue;
                foreach (Vector2 point in plane.boundary)
                {
                    Vector3 edge = plane.transform.TransformPoint(new Vector3(point.x, 0f, point.y)) - centre;
                    edge.y = 0f;
                    if (edge.sqrMagnitude > 0.25f) mapped[SectorOf(Yaw(edge))] = true;
                }
                continue;
            }
            mapped[SectorOf(Yaw(offset))] = true;
            // a big floor or wall reaches into the directions beside it as well
            float reach = Mathf.Max(plane.size.x, plane.size.y) / 2f;
            float spread = Mathf.Atan2(reach, offset.magnitude) * Mathf.Rad2Deg;
            for (float a = -spread; a <= spread; a += SectorAngle / 2f) mapped[SectorOf(Yaw(offset) + a)] = true;
        }
        MarkWalls();
    }

    // plain walls ARCore can't track as planes are still measured by depth: a side is mapped once two
    // of its directions have a wall
    readonly int[] wallHits = new int[Sectors];

    void MarkWalls()
    {
        System.Array.Clear(wallHits, 0, Sectors);
        for (int bin = 0; bin < RoomScan.Bins; bin++)
        {
            if (!RoomScan.TryGetWallPoint(bin, out Vector3 wall)) continue;
            Vector3 offset = wall - centre;
            offset.y = 0f;
            if (offset.sqrMagnitude < 0.04f) continue;
            int sector = SectorOf(Yaw(offset));
            if (++wallHits[sector] >= 2) mapped[sector] = true;
        }
    }
}
