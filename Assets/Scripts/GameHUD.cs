using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Combat HUD built at runtime on the scene's existing canvas.
public class GameHUD : MonoBehaviour
{
    const int MaxThreatArrows = 8;
    const int MaxDamageNumbers = 16;

    // the mini-map in the top left corner: ahead is up, and its edge is this many metres away
    public const float MapSize = 190f;
    public static readonly Vector2 MapCentre = new Vector2(ScreenLayout.SideMargin + MapSize * 0.5f, -20f - MapSize * 0.5f);
    const float MapRange = 8f;
    const int MaxMapDots = 16;
    // the guns, over the health bar at the bottom
    public const float GunBoxBottom = 66f, GunBoxHeight = 76f;
    const float DamageNumberLife = 0.9f;

    static readonly Color HealthHigh = new Color(0.58f, 0.8f, 0.3f, 1f);
    static readonly Color HealthLow = new Color(0.95f, 0.2f, 0.12f, 1f);
    static readonly Color AimOnTarget = new Color(1f, 0.25f, 0.2f, 1f);
    static readonly Color XPBarColor = UIStyle.XP;

    const int MaxScreenSplats = 6;
    const float ScreenSplatLife = 3.2f;

    class ScreenSplat
    {
        public RawImage image;
        public float startTime;
        public Vector2 start;
        public Color color;
    }

    static readonly Color BloodSplat = new Color(0.42f, 0f, 0f, 0.6f);

    readonly List<ScreenSplat> screenSplats = new List<ScreenSplat>();
    int nextScreenSplat;

    class DamageNumber
    {
        public TMP_Text text;
        public Vector3 worldPosition;
        public float startTime;
        public float scale;
    }

    Canvas canvas;
    RectTransform root;
    Image healthFill;
    Image healthGhost;
    TMP_Text healthValue;
    float healthTarget = 1f;
    float healthShown = 1f;
    float healthGhostShown = 1f;
    float healthGhostHoldUntil;
    int healthShownValue = -1;
    TMP_Text xpLevelText;
    Image xpFill;
    int xpLevel = -1;
    float xpTarget;
    TMP_Text weaponText;
    TMP_Text roundsText;
    RectTransform gunBox;
    CanvasGroup fightPanels;
    RectTransform map;
    readonly List<Image> mapDots = new List<Image>();
    TMP_Text calloutText;
    TMP_Text catchHint;
    // searching and bandaging: a ring that fills, with what's being done under it
    Image taskRing;
    TMP_Text taskText;
    float calloutStart = -10f;
    float calloutUntil;
    readonly List<DamageNumber> damageNumbers = new List<DamageNumber>();
    int nextDamageNumber;
    bool aimOnTarget;
    CanvasGroup resultsGroup;
    TMP_Text resultsTitle;
    TMP_Text resultsBody;
    RectTransform resultStats;
    TMP_Text statTemplate;
    Coroutine resultsRoutine;
    // "Challenge a friend" under the results; its own group because the card doesn't take touches
    CanvasGroup shareGroup;
    CanvasGroup offerGroup;
    Button offerButton;
    System.Action onOffer;
    string shareMessage;
    RawImage vignette;
    RectTransform crosshair;
    Image crosshairImage;
    readonly List<Image> threatArrows = new List<Image>();
    GameObject bossBar;
    Image bossFill;
    TMP_Text bossLabel;
    TMP_Text scoreText;
    TMP_Text objectiveText;
    CanvasGroup bannerGroup;
    TMP_Text bannerTitle;
    TMP_Text bannerBody;

    float damageAlpha;
    float lowHealthAmount;
    float crosshairPunch;
    Image rushRing;
    Color crosshairFlashColor = Color.white;
    float shakeAmount;
    Coroutine bannerRoutine;

    public static GameHUD Create(Canvas canvas, TMP_Text textTemplate)
    {
        GameObject holder = new GameObject("GameHUD", typeof(RectTransform));
        RectTransform rect = holder.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        Stretch(rect);
        // first child, so prompts and the fade image draw on top of the HUD
        rect.SetAsFirstSibling();

        GameHUD hud = holder.AddComponent<GameHUD>();
        hud.canvas = canvas;
        hud.Build(rect, textTemplate);
        return hud;
    }

    void Build(RectTransform rootRect, TMP_Text template)
    {
        root = rootRect;

        vignette = NewRawImage("Vignette", GameFX.VignetteTexture);
        Stretch(vignette.rectTransform);
        vignette.color = new Color(0.6f, 0f, 0f, 0f);

        for (int i = 0; i < MaxScreenSplats; i++)
        {
            RawImage splat = NewRawImage("ScreenBlood", GameFX.SplatTexture(i));
            splat.rectTransform.anchorMin = splat.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            splat.gameObject.SetActive(false);
            screenSplats.Add(new ScreenSplat { image = splat });
        }

        // dark fade behind the top of the HUD so it reads over any camera image
        RawImage shade = NewRawImage("TopShade", GameFX.TopShadeTexture);
        shade.rectTransform.anchorMin = new Vector2(0f, 1f);
        shade.rectTransform.anchorMax = new Vector2(1f, 1f);
        shade.rectTransform.pivot = new Vector2(0.5f, 1f);
        shade.rectTransform.sizeDelta = new Vector2(0f, 150f);
        shade.color = new Color(0f, 0f, 0f, 0.6f);

        // hidden behind the results at the end of a run
        RectTransform panels = NewRect("FightPanels", root);
        Stretch(panels);
        fightPanels = panels.gameObject.AddComponent<CanvasGroup>();
        fightPanels.blocksRaycasts = fightPanels.interactable = false;
        BuildHealthPanel(template, panels);
        BuildGunBox(template, panels);
        BuildMap(panels);

        crosshairImage = NewImage("Crosshair", GameFX.RingSprite);
        crosshair = crosshairImage.rectTransform;
        crosshair.sizeDelta = new Vector2(56f, 56f);
        crosshairImage.color = new Color(1f, 1f, 1f, 0.85f);
        // the blood rush fills as a ring round the crosshair, where the eyes already are
        rushRing = NewImage("RushRing", UIStyle.CircleOutline);
        rushRing.rectTransform.sizeDelta = new Vector2(104f, 104f);
        rushRing.type = Image.Type.Filled;
        rushRing.fillMethod = Image.FillMethod.Radial360;
        rushRing.fillOrigin = 2;
        rushRing.enabled = false;
        // the scenes still carry the first version's crosshair, a black dot that showed on every screen
        GameObject oldCrosshair = GameObject.Find("CrossHair");
        if (oldCrosshair != null) oldCrosshair.SetActive(false);

        for (int i = 0; i < MaxThreatArrows; i++)
        {
            Image arrow = NewImage("ThreatArrow", GameFX.ArrowSprite);
            arrow.rectTransform.sizeDelta = new Vector2(44f, 44f);
            arrow.gameObject.SetActive(false);
            threatArrows.Add(arrow);
        }

        // boss health bar across the top
        bossBar = new GameObject("BossBar", typeof(RectTransform));
        RectTransform barRect = bossBar.GetComponent<RectTransform>();
        barRect.SetParent(root, false);
        barRect.anchorMin = barRect.anchorMax = new Vector2(0.5f, 1f);
        barRect.pivot = new Vector2(0.5f, 1f);
        barRect.anchoredPosition = new Vector2(0f, -132f);
        barRect.sizeDelta = new Vector2(560f, 18f);
        Image background = bossBar.AddComponent<Image>();
        background.sprite = GameFX.WhiteSprite;
        background.color = new Color(0f, 0f, 0f, 0.6f);
        background.raycastTarget = false;

        bossFill = NewImage("Fill", GameFX.WhiteSprite, barRect);
        Stretch(bossFill.rectTransform);
        bossFill.type = Image.Type.Filled;
        bossFill.fillMethod = Image.FillMethod.Horizontal;
        bossFill.color = new Color(0.8f, 0.05f, 0.05f, 1f);

        bossLabel = NewText(template, "BossLabel", 26f, TextAlignmentOptions.Bottom, barRect);
        bossLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
        bossLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        bossLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
        bossLabel.rectTransform.anchoredPosition = new Vector2(0f, 2f);
        bossLabel.rectTransform.sizeDelta = new Vector2(0f, 30f);
        bossBar.SetActive(false);

        // what to do is the larger line; the score sits quietly over it
        scoreText = NewText(template, "Score", 24f, TextAlignmentOptions.Top, root);
        AnchorTop(scoreText.rectTransform, -12f, 30f);
        scoreText.color = UIStyle.Dim;

        objectiveText = NewText(template, "Objective", 34f, TextAlignmentOptions.Top, root);
        AnchorTop(objectiveText.rectTransform, -40f, 44f);
        UIStyle.UseHeading(objectiveText);

        // level banner in the middle of the screen
        GameObject banner = new GameObject("Banner", typeof(RectTransform));
        RectTransform bannerRect = banner.GetComponent<RectTransform>();
        bannerRect.SetParent(root, false);
        bannerRect.anchorMin = new Vector2(0f, 0.5f);
        bannerRect.anchorMax = new Vector2(1f, 0.5f);
        bannerRect.sizeDelta = new Vector2(0f, 330f);
        bannerRect.anchoredPosition = new Vector2(0f, 64f);
        bannerGroup = banner.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.blocksRaycasts = false;
        bannerGroup.interactable = false;

        // a dark band behind it, clear at both ends, so the words read over any room
        RawImage band = NewRawImage("Band", BandTexture);
        band.rectTransform.SetParent(bannerRect, false);
        Stretch(band.rectTransform);
        band.color = new Color(UIStyle.Ink.r, UIStyle.Ink.g, UIStyle.Ink.b, 0.86f);

        bannerTitle = NewText(template, "Title", 62f, TextAlignmentOptions.Bottom, bannerRect);
        bannerTitle.rectTransform.anchorMin = new Vector2(0f, 0.64f);
        bannerTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
        bannerTitle.rectTransform.offsetMin = new Vector2(16f, 0f);
        bannerTitle.rectTransform.offsetMax = new Vector2(-16f, -8f);
        UIStyle.UseHeading(bannerTitle);

        bannerBody = NewText(template, "Body", 28f, TextAlignmentOptions.Top, bannerRect);
        bannerBody.rectTransform.anchorMin = new Vector2(0f, 0f);
        bannerBody.rectTransform.anchorMax = new Vector2(1f, 0.64f);
        // the longest briefing shrinks a little rather than running out of the band
        bannerBody.rectTransform.offsetMin = new Vector2(ScreenLayout.SideMargin, 12f);
        bannerBody.rectTransform.offsetMax = new Vector2(-ScreenLayout.SideMargin, -4f);
        UIKit.AutoSize(bannerBody, 18f);

        catchHint = NewText(template, "CatchHint", 26f, TextAlignmentOptions.Center, root);
        catchHint.rectTransform.anchorMin = catchHint.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        catchHint.rectTransform.sizeDelta = new Vector2(400f, 30f);
        catchHint.rectTransform.anchoredPosition = new Vector2(0f, -60f);
        catchHint.color = UIStyle.XP;
        UIStyle.UseHeading(catchHint);

        taskRing = NewImage("TaskRing", UIStyle.CircleOutline);
        taskRing.rectTransform.sizeDelta = new Vector2(150f, 150f);
        taskRing.type = Image.Type.Filled;
        taskRing.fillMethod = Image.FillMethod.Radial360;
        taskRing.fillOrigin = 2;
        taskRing.color = UIStyle.Gold;
        taskRing.enabled = false;
        taskText = NewText(template, "TaskText", 28f, TextAlignmentOptions.Center, root);
        taskText.rectTransform.anchorMin = taskText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        taskText.rectTransform.sizeDelta = new Vector2(600f, 36f);
        taskText.rectTransform.anchoredPosition = new Vector2(0f, -104f);
        taskText.color = UIStyle.Gold;
        UIStyle.UseHeading(taskText);
        taskText.text = string.Empty;

        // short call-outs like HEADSHOT! pop up above the crosshair
        calloutText = NewText(template, "Callout", 46f, TextAlignmentOptions.Center, root);
        calloutText.rectTransform.anchorMin = calloutText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        calloutText.rectTransform.sizeDelta = new Vector2(900f, 120f);
        // under the objective and clear of the boss bar
        calloutText.rectTransform.anchoredPosition = new Vector2(0f, 200f);
        UIStyle.UseHeading(calloutText);

        for (int i = 0; i < MaxDamageNumbers; i++)
        {
            TMP_Text number = NewText(template, "DamageNumber", 32f, TextAlignmentOptions.Center, root);
            number.rectTransform.anchorMin = number.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            number.rectTransform.sizeDelta = new Vector2(200f, 40f);
            UIStyle.UseHeading(number);
            number.gameObject.SetActive(false);
            damageNumbers.Add(new DamageNumber { text = number });
        }

        BuildResultsCard(template);
    }

    // along the bottom: the health bar, with the survivor level and a thin XP bar under it
    void BuildHealthPanel(TMP_Text template, RectTransform parent)
    {
        RectTransform bar = NewRect("Health", parent);
        bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0.5f, 0f);
        bar.anchoredPosition = new Vector2(0f, 32f);
        bar.sizeDelta = new Vector2(480f, 24f);
        Image track = bar.gameObject.AddComponent<Image>();
        track.sprite = GameFX.WhiteSprite;
        track.color = new Color(0f, 0f, 0f, 0.55f);
        track.raycastTarget = false;

        // a pale "ghost" that trails damage, then the live fill
        healthGhost = NewFill("Ghost", bar, new Color(1f, 0.95f, 0.85f, 0.75f));
        healthFill = NewFill("Fill", bar, HealthHigh);

        healthValue = NewText(template, "Value", 21f, TextAlignmentOptions.Center, bar);
        Stretch(healthValue.rectTransform);
        UIStyle.UseHeading(healthValue);
        // it sits half on the bright fill and half on the dark track, so it carries its own dark edge
        healthValue.outlineWidth = 0.2f;
        healthValue.outlineColor = new Color32(10, 8, 6, 255);

        Sprite heart = UIStyle.Icon("Health");
        if (heart != null)
        {
            Image icon = NewImage("Heart", heart, bar);
            icon.preserveAspect = true;
            icon.color = new Color(1f, 0.35f, 0.3f, 0.95f);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            icon.rectTransform.pivot = new Vector2(1f, 0.5f);
            icon.rectTransform.anchoredPosition = new Vector2(-8f, 0f);
            icon.rectTransform.sizeDelta = new Vector2(34f, 34f);
        }

        RectTransform xpBar = NewRect("XP", bar);
        xpBar.anchorMin = new Vector2(0f, 0f);
        xpBar.anchorMax = new Vector2(1f, 0f);
        xpBar.offsetMin = new Vector2(0f, -10f);
        xpBar.offsetMax = new Vector2(0f, -4f);
        Image xpTrack = xpBar.gameObject.AddComponent<Image>();
        xpTrack.sprite = GameFX.WhiteSprite;
        xpTrack.color = new Color(0f, 0f, 0f, 0.55f);
        xpTrack.raycastTarget = false;
        xpFill = NewFill("Fill", xpBar, XPBarColor);
        xpFill.fillAmount = 0f;

        xpLevelText = NewText(template, "Level", 22f, TextAlignmentOptions.MidlineLeft, bar);
        xpLevelText.rectTransform.anchorMin = xpLevelText.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        xpLevelText.rectTransform.pivot = new Vector2(0f, 0.5f);
        xpLevelText.rectTransform.anchoredPosition = new Vector2(10f, -4f);
        xpLevelText.rectTransform.sizeDelta = new Vector2(80f, 28f);
        xpLevelText.color = XPBarColor;
    }

    // the gun in the hands; the other one is a button beside it (UIController)
    void BuildGunBox(TMP_Text template, RectTransform parent)
    {
        gunBox = NewRect("GunBox", parent);
        gunBox.anchorMin = gunBox.anchorMax = gunBox.pivot = new Vector2(0.5f, 0f);
        gunBox.sizeDelta = new Vector2(270f, GunBoxHeight);
        UIStyle.AddPanel(gunBox.gameObject, new Color(UIStyle.Ink.r, UIStyle.Ink.g, UIStyle.Ink.b, 0.7f)).raycastTarget = false;
        // brighter than the other gun's box beside it: this is the one in the hands
        UIStyle.AddRim(gunBox, new Color(UIStyle.Bone.r, UIStyle.Bone.g, UIStyle.Bone.b, 0.7f));
        SetTwoGuns(false);

        Sprite bullets = UIStyle.Icon("Ammo");
        if (bullets != null)
        {
            Image icon = NewImage("Bullets", bullets, gunBox);
            icon.preserveAspect = true;
            icon.color = new Color(1f, 0.85f, 0.5f, 0.9f);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = icon.rectTransform.pivot = new Vector2(0f, 0.5f);
            icon.rectTransform.anchoredPosition = new Vector2(16f, 0f);
            icon.rectTransform.sizeDelta = new Vector2(42f, 42f);
        }

        weaponText = NewText(template, "Weapon", 21f, TextAlignmentOptions.MidlineLeft, gunBox);
        weaponText.rectTransform.anchorMin = new Vector2(0f, 0.62f);
        weaponText.rectTransform.anchorMax = new Vector2(1f, 0.94f);
        weaponText.rectTransform.offsetMin = new Vector2(70f, 0f);
        weaponText.rectTransform.offsetMax = new Vector2(-10f, 0f);
        weaponText.color = new Color(1f, 1f, 1f, 0.8f);
        // long names stay on one line and shrink rather than wrapping over the count
        weaponText.textWrappingMode = TextWrappingModes.NoWrap;
        weaponText.enableAutoSizing = true;
        weaponText.fontSizeMin = 14f;
        weaponText.fontSizeMax = 21f;
        weaponText.overflowMode = TextOverflowModes.Truncate;

        roundsText = NewText(template, "Rounds", 38f, TextAlignmentOptions.MidlineLeft, gunBox);
        roundsText.rectTransform.anchorMin = new Vector2(0f, 0.04f);
        roundsText.rectTransform.anchorMax = new Vector2(1f, 0.64f);
        roundsText.rectTransform.offsetMin = new Vector2(70f, 0f);
        roundsText.rectTransform.offsetMax = new Vector2(-10f, 0f);
        UIStyle.UseHeading(roundsText);
        roundsText.textWrappingMode = TextWrappingModes.NoWrap;
    }

    // makes room for the second gun's button
    public void SetTwoGuns(bool two)
    {
        gunBox.anchoredPosition = new Vector2(two ? -105f : 0f, GunBoxBottom);
    }

    void BuildMap(RectTransform parent)
    {
        map = NewRect("Map", parent);
        map.anchorMin = map.anchorMax = new Vector2(0f, 1f);
        map.pivot = new Vector2(0.5f, 0.5f);
        map.sizeDelta = new Vector2(MapSize, MapSize);
        map.anchoredPosition = MapCentre;
        Image disc = map.gameObject.AddComponent<Image>();
        disc.sprite = UIStyle.Circle;
        disc.color = new Color(UIStyle.Ink.r, UIStyle.Ink.g, UIStyle.Ink.b, 0.66f);
        disc.raycastTarget = false;
        MapRing(1f, 0.4f);
        MapRing(0.5f, 0.16f);

        for (int i = 0; i < MaxMapDots; i++)
        {
            Image dot = NewImage("Dot", UIStyle.Circle, map);
            dot.gameObject.SetActive(false);
            mapDots.Add(dot);
        }

        // the player, always in the middle and facing up
        Image player = NewImage("Player", GameFX.ArrowSprite, map);
        player.rectTransform.sizeDelta = new Vector2(24f, 24f);
        player.color = UIStyle.Bone;
    }

    void MapRing(float size, float alpha)
    {
        Image ring = NewImage("Ring", UIStyle.CircleOutline, map);
        ring.rectTransform.sizeDelta = new Vector2(MapSize, MapSize) * size;
        ring.color = new Color(1f, 1f, 1f, alpha);
    }

    public void SetMapVisible(bool visible)
    {
        if (map.gameObject.activeSelf != visible) map.gameObject.SetActive(visible);
    }

    // a red dot for every zombie; the ones further off wait on the edge
    public void UpdateMap(List<ZombieController> zombies, Camera viewCamera)
    {
        int used = 0;
        if (viewCamera != null && map.gameObject.activeSelf)
        {
            Transform view = viewCamera.transform;
            // looking straight down, ahead is where the top of the picture points
            Vector3 ahead = Vector3.ProjectOnPlane(view.forward, Vector3.up);
            if (ahead.sqrMagnitude < 0.02f) ahead = Vector3.ProjectOnPlane(view.up, Vector3.up);
            ahead.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, ahead);
            float edge = MapSize * 0.5f - 10f;
            foreach (ZombieController zombie in zombies)
            {
                if (used >= mapDots.Count) break;
                if (zombie == null || zombie.IsDead) continue;
                Vector3 offset = zombie.transform.position - view.position;
                Vector2 at = new Vector2(Vector3.Dot(offset, right), Vector3.Dot(offset, ahead)) / MapRange;
                bool far = at.sqrMagnitude > 1f;
                if (far) at.Normalize();

                Image dot = mapDots[used++];
                if (!dot.gameObject.activeSelf) dot.gameObject.SetActive(true);
                dot.rectTransform.anchoredPosition = at * edge;
                float size = zombie.IsBoss ? 24f : 14f;
                dot.rectTransform.sizeDelta = new Vector2(size, size);
                dot.color = new Color(1f, 0.2f, 0.15f, far ? 0.5f : 1f);
            }
        }
        for (int i = used; i < mapDots.Count; i++)
        {
            if (mapDots[i].gameObject.activeSelf) mapDots[i].gameObject.SetActive(false);
        }
    }

    // full-screen card shown behind the scene's restart prompt when the player dies
    void BuildResultsCard(TMP_Text template)
    {
        RectTransform card = NewRect("Results", root);
        Stretch(card);
        Image dim = card.gameObject.AddComponent<Image>();
        dim.sprite = GameFX.WhiteSprite;
        dim.color = new Color(0.07f, 0.012f, 0.006f, 0.84f);
        dim.raycastTarget = false;
        resultsGroup = card.gameObject.AddComponent<CanvasGroup>();
        resultsGroup.alpha = 0f;
        resultsGroup.blocksRaycasts = false;
        resultsGroup.interactable = false;

        resultsTitle = NewText(template, "Title", 118f, TextAlignmentOptions.Center, card);
        resultsTitle.rectTransform.anchorMin = new Vector2(0f, 0.76f);
        resultsTitle.rectTransform.anchorMax = new Vector2(1f, 0.97f);
        resultsTitle.rectTransform.offsetMin = resultsTitle.rectTransform.offsetMax = Vector2.zero;
        UIStyle.UseHeading(resultsTitle);

        // four numbers in a row, large enough to read at arm's length
        resultStats = NewRect("Stats", card);
        resultStats.anchorMin = resultStats.anchorMax = new Vector2(0.5f, 0.555f);
        resultStats.sizeDelta = new Vector2(980f, 150f);
        statTemplate = template;

        resultsBody = NewText(template, "Body", 32f, TextAlignmentOptions.Top, card);
        resultsBody.rectTransform.anchorMin = new Vector2(0.15f, 0.46f);
        resultsBody.rectTransform.anchorMax = new Vector2(0.85f, 0.76f);
        resultsBody.rectTransform.offsetMin = resultsBody.rectTransform.offsetMax = Vector2.zero;
        UIKit.AutoSize(resultsBody, 20f);

        RectTransform share = NewRect("Share", root);
        // between HOME and MISSIONS, under the prompt's Restart button
        share.anchorMin = share.anchorMax = share.pivot = new Vector2(0.5f, 0f);
        share.sizeDelta = new Vector2(430f, 90f);
        share.anchoredPosition = new Vector2(0f, 40f);
        shareGroup = share.gameObject.AddComponent<CanvasGroup>();
        Button shareButton = UIStyle.NewButton(share, template, "CHALLENGE A FRIEND", UIStyle.Gold, 28f, OnShare);
        Stretch(shareButton.GetComponent<RectTransform>());
        SetShareVisible(false);

        // one thing worth an ad, over the prompt's Restart button; gone unless something is offered
        RectTransform offer = NewRect("Offer", root);
        offer.anchorMin = offer.anchorMax = offer.pivot = new Vector2(0.5f, 0f);
        offer.sizeDelta = new Vector2(470f, 96f);
        offer.anchoredPosition = new Vector2(0f, 254f);
        offerGroup = offer.gameObject.AddComponent<CanvasGroup>();
        offerButton = UIStyle.NewButton(offer, template, "OFFER", UIStyle.Gold, 34f, () =>
        {
            System.Action take = onOffer;
            // once is enough: a second tap while the ad opens would ask for another
            SetOffer(null, null);
            take?.Invoke();
        });
        UIStyle.Primary(offerButton, UIStyle.Gold);
        UIStyle.AddSheen(offerButton);
        Stretch(offerButton.GetComponent<RectTransform>());
        SetOffer(null, null);
    }

    // a reward the player can take on the end-of-fight screens; null takes it away
    public void SetOffer(string label, System.Action take)
    {
        onOffer = take;
        bool shown = take != null;
        if (shown) offerButton.GetComponentInChildren<TMP_Text>().text = label;
        offerGroup.alpha = shown ? 1f : 0f;
        offerGroup.blocksRaycasts = offerGroup.interactable = shown;
    }

    // under the title: where the run ended, then the numbers, the best of them picked out in gold
    public void ShowResults(string title, Color titleColor, string line, params ResultStat[] stats)
    {
        foreach (Transform child in resultStats) Destroy(child.gameObject);
        for (int i = 0; i < stats.Length; i++)
        {
            RectTransform cell = UIKit.Card(resultStats, stats[i].label, Vector2.zero, Vector2.one, UIStyle.Panel, stats[i].best ? UIStyle.Gold : UIStyle.Line);
            UIKit.PlaceInGrid(cell, i, stats.Length, 1);
            TMP_Text value = UIKit.Heading(cell, statTemplate, stats[i].value, 54f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.36f), new Vector2(0.96f, 0.94f));
            value.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.AutoSize(value, 26f);
            if (stats[i].best) value.color = UIStyle.Gold;
            TMP_Text label = UIKit.Text(cell, statTemplate, stats[i].label, 25f, TextAlignmentOptions.Center, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.38f));
            label.color = UIStyle.Dim;
        }
        ShowResults(title, titleColor, line);
    }

    public struct ResultStat
    {
        public string label, value;
        public bool best;

        public ResultStat(string label, string value, bool best = false)
        {
            this.label = label;
            this.value = value;
            this.best = best;
        }
    }

    static Texture2D bandTexture;

    // solid in the middle, clear at the left and right ends
    static Texture2D BandTexture
    {
        get
        {
            if (bandTexture != null) return bandTexture;
            bandTexture = new Texture2D(64, 1, TextureFormat.RGBA32, false);
            bandTexture.wrapMode = TextureWrapMode.Clamp;
            for (int x = 0; x < 64; x++)
            {
                float edge = 1f - Mathf.Abs((x - 31.5f) / 31.5f);
                bandTexture.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, edge / 0.55f)));
            }
            bandTexture.Apply();
            return bandTexture;
        }
    }

    void OnShare()
    {
        if (string.IsNullOrEmpty(shareMessage)) return;
        bool sheetOpened = ShareChallenge.Send(shareMessage);
        if (!sheetOpened) Callout("COPIED - PASTE IT TO A FRIEND", new Color(1f, 0.78f, 0.2f), 2f);
        LifetimeStats.Add(Stat.ChallengesSent);
    }

    // shows the challenge button with this message; null or empty hides it
    public void SetShare(string message)
    {
        shareMessage = message;
        SetShareVisible(!string.IsNullOrEmpty(message));
    }

    void SetShareVisible(bool visible)
    {
        shareGroup.alpha = visible ? 1f : 0f;
        shareGroup.blocksRaycasts = visible;
        shareGroup.interactable = visible;
    }

    void Update()
    {
        // damage flash on top of a slow pulse when health is low
        damageAlpha = Mathf.MoveTowards(damageAlpha, 0f, Time.deltaTime * 1.2f);
        float pulse = lowHealthAmount * (0.16f + 0.08f * Mathf.Sin(Time.time * 6f));
        vignette.color = new Color(0.6f, 0f, 0f, Mathf.Clamp01(Mathf.Max(damageAlpha, pulse)));

        crosshairPunch = Mathf.MoveTowards(crosshairPunch, 0f, Time.deltaTime * 4f);
        crosshair.localScale = Vector3.one * (1f + crosshairPunch * 0.6f) * (aimOnTarget ? 0.85f : 1f);
        Color restColor = aimOnTarget ? AimOnTarget : new Color(1f, 1f, 1f, 0.85f);
        crosshairImage.color = Color.Lerp(restColor, crosshairFlashColor, crosshairPunch);

        shakeAmount = Mathf.MoveTowards(shakeAmount, 0f, Time.deltaTime * 30f);
        root.anchoredPosition = shakeAmount > 0f ? Random.insideUnitCircle * shakeAmount : Vector2.zero;

        UpdateHealthBar();
        UpdateCallout();
        UpdateDamageNumbers();
        UpdateScreenBlood();
        xpFill.fillAmount = Mathf.MoveTowards(xpFill.fillAmount, xpTarget, Time.deltaTime * 1.5f);
    }

    // blood splats near the screen edges that slowly drip down and fade
    public void ScreenBlood(int count)
    {
        ScreenSplatter(count, BloodSplat);
    }

    // blood, or green for a spitter's acid
    public void ScreenSplatter(int count, Color color)
    {
        Vector2 half = root.rect.size * 0.5f;
        for (int i = 0; i < count; i++)
        {
            ScreenSplat splat = screenSplats[nextScreenSplat];
            nextScreenSplat = (nextScreenSplat + 1) % screenSplats.Count;

            // keep away from the centre so the crosshair stays clear
            Vector2 direction = Random.insideUnitCircle.normalized;
            splat.start = new Vector2(direction.x * half.x * Random.Range(0.55f, 0.95f), direction.y * half.y * Random.Range(0.45f, 0.9f));
            float size = Random.Range(260f, 520f);
            splat.image.rectTransform.sizeDelta = new Vector2(size, size);
            splat.image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            splat.image.rectTransform.anchoredPosition = splat.start;
            splat.startTime = Time.time;
            splat.color = color;
            splat.image.gameObject.SetActive(true);
        }
    }

    void UpdateScreenBlood()
    {
        foreach (ScreenSplat splat in screenSplats)
        {
            if (!splat.image.gameObject.activeSelf) continue;
            float age = (Time.time - splat.startTime) / ScreenSplatLife;
            if (age >= 1f)
            {
                splat.image.gameObject.SetActive(false);
                continue;
            }
            splat.image.rectTransform.anchoredPosition = splat.start + Vector2.down * (age * 60f);
            Color color = splat.color;
            color.a *= age < 0.6f ? 1f : 1f - (age - 0.6f) / 0.4f;
            splat.image.color = color;
        }
    }

    public void SetVisible(bool visible)
    {
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
    }

    public void SetXP(int level, float progress)
    {
        if (level != xpLevel)
        {
            // a new level starts the bar from empty, except on the first update
            if (xpLevel >= 0) xpFill.fillAmount = 0f;
            else xpFill.fillAmount = progress;
            xpLevel = level;
            xpLevelText.text = "LV " + level;
        }
        xpTarget = progress;
    }

    void UpdateHealthBar()
    {
        // the fill eases quickly, the ghost lingers then drains so each hit is visible
        healthShown = Mathf.MoveTowards(healthShown, healthTarget, Time.deltaTime * 2.5f);
        if (healthGhostShown < healthShown) healthGhostShown = healthShown;
        else if (Time.time > healthGhostHoldUntil) healthGhostShown = Mathf.MoveTowards(healthGhostShown, healthShown, Time.deltaTime * 0.6f);

        healthFill.fillAmount = healthShown;
        healthGhost.fillAmount = healthGhostShown;
        Color color = Color.Lerp(HealthLow, HealthHigh, Mathf.InverseLerp(0.2f, 0.7f, healthShown));
        // the bar throbs once health is critical
        if (healthShown < 0.25f) color = Color.Lerp(color, Color.white, 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.time * 10f)));
        healthFill.color = color;
    }

    void UpdateCallout()
    {
        float age = Time.time - calloutStart;
        float pop = Mathf.Clamp01(age / 0.15f);
        calloutText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, pop);
        float alpha = Time.time < calloutUntil ? 1f : Mathf.Clamp01(1f - (Time.time - calloutUntil) / 0.3f);
        calloutText.alpha = alpha;
    }

    void UpdateDamageNumbers()
    {
        Camera view = Camera.main;
        Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

        foreach (DamageNumber number in damageNumbers)
        {
            if (!number.text.gameObject.activeSelf) continue;

            float age = (Time.time - number.startTime) / DamageNumberLife;
            Vector3 screen = view != null ? view.WorldToScreenPoint(number.worldPosition) : Vector3.back;
            if (age >= 1f || screen.z <= 0f)
            {
                number.text.gameObject.SetActive(false);
                continue;
            }

            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCamera, out Vector2 local);
            // drift up, pop in, fade out
            number.text.rectTransform.anchoredPosition = local + new Vector2(0f, 30f + age * 70f);
            number.text.rectTransform.localScale = Vector3.one * number.scale * (age < 0.15f ? Mathf.Lerp(1.6f, 1f, age / 0.15f) : 1f);
            number.text.alpha = age < 0.6f ? 1f : 1f - (age - 0.6f) / 0.4f;
        }
    }

    public void SetHealth(float current, float max)
    {
        float fraction = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (fraction < healthTarget) healthGhostHoldUntil = Time.time + 0.4f;
        healthTarget = fraction;
        int value = Mathf.CeilToInt(Mathf.Max(current, 0f));
        if (value != healthShownValue)
        {
            healthShownValue = value;
            healthValue.text = value.ToString();
        }
    }

    public void SetAmmo(string weapon, string rounds, Color color)
    {
        weaponText.text = weapon;
        roundsText.text = rounds;
        roundsText.color = color;
    }

    public void Callout(string message, Color color, float duration = 1.2f)
    {
        calloutText.text = message;
        calloutText.color = color;
        calloutStart = Time.time;
        calloutUntil = Time.time + duration;
    }

    public void ShowDamageNumber(Vector3 worldPosition, float damage, bool headshot, bool kill)
    {
        DamageNumber number = damageNumbers[nextDamageNumber];
        nextDamageNumber = (nextDamageNumber + 1) % damageNumbers.Count;

        // a little sideways jitter so a burst of hits doesn't stack into one number
        number.worldPosition = worldPosition + Random.insideUnitSphere * 0.08f;
        number.startTime = Time.time;
        number.scale = kill ? 1.35f : headshot ? 1.15f : 1f;
        number.text.text = Mathf.RoundToInt(damage).ToString();
        number.text.color = headshot ? new Color(1f, 0.85f, 0.15f) : kill ? new Color(1f, 0.35f, 0.25f) : Color.white;
        number.text.gameObject.SetActive(true);
    }

    // null hides it
    public void SetTask(string label, float progress)
    {
        bool show = !string.IsNullOrEmpty(label);
        taskRing.enabled = show;
        if (show) taskRing.fillAmount = Mathf.Clamp01(progress);
        label = show ? label : string.Empty;
        if (taskText.text != label) taskText.text = label;
    }

    // moves the crosshair, and what belongs to it, to where the gun points: -1 to 1, edge to edge
    public void SetAimPoint(float side, float up)
    {
        Vector2 at = Vector2.Scale(root.rect.size * 0.5f, new Vector2(side, up));
        crosshair.anchoredPosition = at;
        rushRing.rectTransform.anchoredPosition = at;
        catchHint.rectTransform.anchoredPosition = at + new Vector2(0f, -60f);
    }

    public void SetAimOnTarget(bool onTarget)
    {
        aimOnTarget = onTarget;
    }

    // "TRAP 62%" under the crosshair while aiming at a catchable zombie; empty hides it
    public void SetCatchHint(string hint)
    {
        if (catchHint.text != hint) catchHint.text = hint;
    }

    public void ShowResults(string title, Color titleColor, string body)
    {
        resultsTitle.text = title;
        resultsTitle.color = titleColor;
        resultsBody.text = body;
        fightPanels.alpha = 0f;
        if (resultsRoutine != null) StopCoroutine(resultsRoutine);
        resultsRoutine = StartCoroutine(FadeResults(1f));
    }

    public void HideResults()
    {
        SetShare(null);
        SetOffer(null, null);
        if (resultsRoutine != null) StopCoroutine(resultsRoutine);
        resultsGroup.alpha = 0f;
        fightPanels.alpha = 1f;
    }

    IEnumerator FadeResults(float target)
    {
        float start = resultsGroup.alpha;
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            resultsGroup.alpha = Mathf.Lerp(start, target, t / 0.6f);
            resultsTitle.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, t / 0.6f);
            yield return null;
        }
        resultsGroup.alpha = target;
        resultsTitle.rectTransform.localScale = Vector3.one;
    }

    public void FlashDamage(float strength = 0.5f)
    {
        damageAlpha = Mathf.Max(damageAlpha, strength);
        Shake(6f);
    }

    public void SetLowHealth(float amount)
    {
        lowHealthAmount = Mathf.Clamp01(amount);
    }

    public void Shake(float pixels)
    {
        shakeAmount = Mathf.Max(shakeAmount, pixels);
    }

    public void HitMarker(bool kill, bool headshot)
    {
        crosshairPunch = kill ? 1f : 0.6f;
        crosshairFlashColor = headshot ? new Color(1f, 0.85f, 0.1f, 1f) : new Color(1f, 0.15f, 0.15f, 1f);
    }

    public void SetCrosshairVisible(bool visible)
    {
        crosshair.gameObject.SetActive(visible);
    }

    // the blood rush: how full it is, or how much is left while it runs
    public void SetRush(float amount, bool active)
    {
        rushRing.enabled = amount > 0.02f && crosshair.gameObject.activeSelf;
        rushRing.fillAmount = amount;
        rushRing.color = active ? UIStyle.Gold : new Color(0.95f, 0.25f, 0.15f, 0.35f + 0.4f * amount);
    }

    // a wider ring shows the shotgun's pellet spread
    public void SetCrosshairWide(bool wide)
    {
        crosshair.sizeDelta = wide ? new Vector2(110f, 110f) : new Vector2(56f, 56f);
    }

    public void SetScore(int score, int combo)
    {
        scoreText.text = combo > 1
            ? score.ToString("N0") + "   <color=#FFB540>x" + combo + " combo</color>"
            : score.ToString("N0");
    }

    public void SetObjective(string text)
    {
        objectiveText.text = text;
    }

    public void SetBoss(string bossName, float fraction)
    {
        bossBar.SetActive(true);
        bossLabel.text = bossName;
        bossFill.fillAmount = Mathf.Clamp01(fraction);
    }

    public void HideBoss()
    {
        bossBar.SetActive(false);
    }

    public void ShowBanner(string title, string body, float duration)
    {
        if (bannerRoutine != null) StopCoroutine(bannerRoutine);
        bannerRoutine = StartCoroutine(BannerRoutine(title, body, duration));
    }

    IEnumerator BannerRoutine(string title, string body, float duration)
    {
        bannerTitle.text = title;
        bannerBody.text = body;
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            bannerGroup.alpha = t / 0.3f;
            bannerTitle.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, t / 0.3f);
            yield return null;
        }
        bannerGroup.alpha = 1f;
        bannerTitle.rectTransform.localScale = Vector3.one;

        if (duration <= 0f) yield break;
        yield return new WaitForSeconds(duration);

        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            bannerGroup.alpha = 1f - t / 0.5f;
            yield return null;
        }
        bannerGroup.alpha = 0f;
    }

    public void HideBanner()
    {
        if (bannerRoutine != null) StopCoroutine(bannerRoutine);
        bannerGroup.alpha = 0f;
    }

    // arrows around the crosshair pointing at zombies the player can't see
    public void UpdateThreats(List<ZombieController> zombies, Camera viewCamera)
    {
        int used = 0;
        if (viewCamera != null)
        {
            Vector2 radius = new Vector2(root.rect.width * 0.24f, root.rect.height * 0.29f);
            foreach (ZombieController zombie in zombies)
            {
                if (used >= threatArrows.Count) break;
                if (zombie == null || zombie.IsDead) continue;

                Vector3 viewport = viewCamera.WorldToViewportPoint(zombie.transform.position + Vector3.up);
                bool onScreen = viewport.z > 0f && viewport.x > 0.05f && viewport.x < 0.95f && viewport.y > 0.05f && viewport.y < 0.95f;
                if (onScreen) continue;

                // top of the screen is "ahead", bottom is "behind"
                Vector3 local = viewCamera.transform.InverseTransformPoint(zombie.transform.position);
                Vector2 direction = new Vector2(local.x, local.z);
                if (direction.sqrMagnitude < 0.0001f) continue;
                direction.Normalize();

                Image arrow = threatArrows[used++];
                arrow.gameObject.SetActive(true);
                arrow.rectTransform.anchoredPosition = new Vector2(direction.x * radius.x, direction.y * radius.y);
                arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg);

                // close zombies pulse and grow
                float distance = new Vector2(local.x, local.z).magnitude;
                float danger = Mathf.InverseLerp(5f, 1f, distance);
                float flicker = danger > 0.6f ? 0.5f + 0.5f * Mathf.Sin(Time.time * 18f) : 1f;
                arrow.color = new Color(1f, 0.15f, 0.1f, Mathf.Lerp(0.45f, 1f, danger) * flicker);
                arrow.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.4f, danger) * (zombie.IsBoss ? 1.5f : 1f);
            }
        }

        for (int i = used; i < threatArrows.Count; i++)
        {
            if (threatArrows[i].gameObject.activeSelf) threatArrows[i].gameObject.SetActive(false);
        }
    }

    // ---------- Builders ----------

    Image NewImage(string name, Sprite sprite, RectTransform parent = null)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.GetComponent<RectTransform>().SetParent(parent != null ? parent : root, false);
        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    RectTransform NewRect(string name, RectTransform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    Image NewFill(string name, RectTransform parent, Color color)
    {
        Image fill = NewImage(name, GameFX.WhiteSprite, parent);
        Stretch(fill.rectTransform);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.color = color;
        return fill;
    }

    RawImage NewRawImage(string name, Texture texture)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.GetComponent<RectTransform>().SetParent(root, false);
        RawImage image = go.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        return image;
    }

    static TMP_Text NewText(TMP_Text template, string name, float size, TextAlignmentOptions alignment, RectTransform parent)
    {
        // clone an existing label so the HUD keeps the scene's font and style
        TMP_Text text = Instantiate(template, parent, false);
        text.name = name;
        // the template's pivot is on its left edge; centre it so positions and scale pops are symmetric
        text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        text.text = string.Empty;
        text.fontSize = size;
        text.enableAutoSizing = false;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        text.richText = true;
        text.textWrappingMode = TextWrappingModes.Normal;
        foreach (Transform child in text.transform) Destroy(child.gameObject);
        return text;
    }

    static void AnchorTop(RectTransform rect, float y, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(-32f, height);
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;
    }
}
