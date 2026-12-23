using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Full-screen board with the survivor level, daily streak and today's missions. Built at runtime.
public class MissionBoard : MonoBehaviour
{
    class MissionRow
    {
        public Image card;
        public TMP_Text description;
        public TMP_Text progress;
        public Image fill;
        public Button claim;
        public TMP_Text claimLabel;
    }

    TMP_Text template;
    TMP_Text levelText;
    Image xpFill;
    TMP_Text xpText;
    TMP_Text rewardText;
    TMP_Text streakText;
    RectTransform streakPips;
    readonly List<MissionRow> rows = new List<MissionRow>();
    Action<int> onLevelsGained;
    Action onClosed;

    public static MissionBoard Show(Canvas canvas, TMP_Text textTemplate, Action<int> onLevelsGained, Action onClosed)
    {
        RectTransform rect = UIKit.Screen(canvas, "MissionBoard");
        MissionBoard board = rect.gameObject.AddComponent<MissionBoard>();
        board.template = textTemplate;
        board.onLevelsGained = onLevelsGained;
        board.onClosed = onClosed;
        board.Build(rect);
        board.Refresh();
        return board;
    }

    void Update()
    {
        // the pause menu under this one listens for the same press, so it's left to that one while it's open
        if (!PauseMenu.IsOpen && PauseMenu.BackPressed()) Close();
    }

    void Build(RectTransform root)
    {
        RectTransform body = UIKit.Header(root, template, "MISSIONS", Close, out TMP_Text status);
        status.text = "New ones every day. Swap one if it doesn't suit";

        // left: the survivor's level, what the next one brings, and the days played in a row
        RectTransform left = UIKit.Card(body, "Survivor", Vector2.zero, new Vector2(0.34f, 1f), UIStyle.PanelLight, UIStyle.Line);
        levelText = UIKit.Heading(left, template, string.Empty, 62f, TextAlignmentOptions.MidlineLeft, new Vector2(0.08f, 0.77f), new Vector2(0.95f, 0.95f));
        UIKit.AutoSize(levelText, 32f);
        xpFill = UIKit.Bar(left, new Vector2(0.08f, 0.725f), new Vector2(0.92f, 0.75f), UIStyle.XP);
        xpText = UIKit.Text(left, template, string.Empty, 26f, TextAlignmentOptions.MidlineLeft, new Vector2(0.08f, 0.64f), new Vector2(0.95f, 0.71f));
        xpText.color = UIStyle.Dim;
        rewardText = UIKit.Text(left, template, string.Empty, 28f, TextAlignmentOptions.TopLeft, new Vector2(0.08f, 0.46f), new Vector2(0.95f, 0.61f));
        UIKit.AutoSize(rewardText, 18f);

        streakText = UIKit.Text(left, template, string.Empty, 32f, TextAlignmentOptions.BottomLeft, new Vector2(0.08f, 0.2f), new Vector2(0.95f, 0.4f));
        UIKit.AutoSize(streakText, 18f);
        streakPips = UIKit.Rect(left, "Streak", new Vector2(0.08f, 0.09f), new Vector2(0.94f, 0.15f));

        RectTransform right = UIKit.Rect(body, "Today", new Vector2(0.34f, 0f), Vector2.one);
        right.offsetMin = new Vector2(20f, 0f);
        for (int i = 0; i < MissionSystem.MissionsPerDay; i++) rows.Add(BuildRow(right, i));
    }

    MissionRow BuildRow(RectTransform parent, int index)
    {
        MissionRow row = new MissionRow();
        RectTransform card = UIKit.Card(parent, "Mission " + (index + 1), Vector2.zero, Vector2.one, UIStyle.PanelLight, UIStyle.Line);
        UIKit.PlaceInGrid(card, index, 1, MissionSystem.MissionsPerDay);
        row.card = card.GetComponent<Image>();

        row.description = UIKit.Text(card, template, string.Empty, 36f, TextAlignmentOptions.MidlineLeft, new Vector2(0.035f, 0.52f), new Vector2(0.7f, 0.92f));
        UIKit.AutoSize(row.description, 20f);
        row.fill = UIKit.Bar(card, new Vector2(0.035f, 0.4f), new Vector2(0.7f, 0.46f), UIStyle.Gold);
        row.progress = UIKit.Text(card, template, string.Empty, 26f, TextAlignmentOptions.MidlineLeft, new Vector2(0.035f, 0.1f), new Vector2(0.7f, 0.36f));
        row.progress.color = UIStyle.Dim;

        int captured = index;
        row.claim = UIStyle.NewButton(card, template, "CLAIM", UIStyle.Gold, 32f, () => ClaimOrSwap(captured));
        UIKit.Stretch((RectTransform)row.claim.transform, new Vector2(0.74f, 0.22f), new Vector2(0.965f, 0.78f));
        row.claimLabel = row.claim.GetComponentInChildren<TMP_Text>();
        UIKit.AutoSize(row.claimLabel, 16f);
        return row;
    }

    void Refresh()
    {
        int level = PlayerProfile.Level;
        levelText.text = "LEVEL " + level;
        xpFill.fillAmount = PlayerProfile.LevelProgress;
        xpText.text = level >= PlayerProfile.MaxLevel
            ? "MAX LEVEL"
            : Mathf.RoundToInt(PlayerProfile.LevelProgress * PlayerProfile.XPToNext(level)) + " / " + PlayerProfile.XPToNext(level) + " XP";

        int next = PlayerProfile.NextRewardLevel(level);
        rewardText.text = next > 0 ? "<color=#B0A99D>At level " + next + "</color>\n<color=#FFB540>" + PlayerProfile.RewardFor(next) + "</color>" : string.Empty;

        int streak = PlayerProfile.Streak;
        int toBonus = 7 - streak % 7;
        bool bonusToday = streak > 0 && toBonus == 7;
        streakText.text = streak + (streak == 1 ? " day" : " days") + " in a row\n<size=80%><color=#B0A99D>" +
            (bonusToday ? "Bonus earned today" : toBonus + " more for +" + PlayerProfile.StreakBonusXP + " XP") + "</color></size>";
        foreach (Transform child in streakPips) Destroy(child.gameObject);
        UIKit.Pips(streakPips, bonusToday ? 7 : streak % 7, 7, UIStyle.Gold, Vector2.zero, Vector2.one);

        List<MissionSystem.Mission> missions = MissionSystem.Today;
        for (int i = 0; i < rows.Count && i < missions.Count; i++)
        {
            MissionSystem.Mission mission = missions[i];
            MissionRow row = rows[i];
            row.description.text = mission.description;
            row.fill.fillAmount = mission.progress / (float)mission.target;
            row.progress.text = Mathf.Min(mission.progress, mission.target) + " of " + mission.target + "    <color=#78C2F2>+" + mission.xp + " XP</color>";
            row.card.color = mission.claimed ? UIStyle.Panel : UIStyle.PanelLight;
            row.description.color = mission.claimed ? UIStyle.Dim : UIStyle.Bone;
            row.fill.color = mission.Complete ? UIStyle.Toxic : UIStyle.Gold;

            // a button only while there's something to collect or trade; otherwise plain words
            bool claimable = mission.Complete && !mission.claimed, swappable = MissionSystem.CanSwap(i);
            row.claim.interactable = claimable || swappable;
            if (claimable) UIStyle.Primary(row.claim, UIStyle.Gold);
            else UIStyle.StyleButton(row.claim, UIStyle.Steel);
            row.claim.targetGraphic.enabled = claimable || swappable;
            row.claim.transform.Find("Rim").gameObject.SetActive(claimable || swappable);
            row.claimLabel.text = mission.claimed ? "DONE" : mission.Complete ? "CLAIM" : swappable ? "SWAP" : Mathf.FloorToInt(100f * mission.progress / mission.target) + "%";
            if (!claimable) row.claimLabel.color = mission.claimed ? UIStyle.Toxic : swappable ? UIStyle.Bone : UIStyle.Dim;
        }
    }

    void ClaimOrSwap(int index)
    {
        if (MissionSystem.Swap(index))
        {
            GameAudio.Play(GameAudio.Pickup, 0.6f, 0.8f);
            Refresh();
        }
        else Claim(index);
    }

    void Claim(int index)
    {
        int xp = MissionSystem.Claim(index);
        if (xp <= 0) return;

        GameAudio.Play(GameAudio.Pickup, 0.8f);
        int levels = PlayerProfile.AddXP(xp);
        if (levels > 0)
        {
            GameAudio.Play(GameAudio.Fanfare, 0.9f);
            onLevelsGained?.Invoke(levels);
        }
        Refresh();
    }

    void Close()
    {
        GameAudio.Play(GameAudio.DryFire, 0.6f, 1.2f);
        Action closed = onClosed;
        Destroy(gameObject);
        closed?.Invoke();
    }
}
