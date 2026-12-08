using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class RewardsUI
{
    static readonly string[] QuestTabs = { "DAILY QUESTS", "ACHIEVEMENTS" };

    GameObject questOverlay;
    RectTransform questPanel, questContent, questTabBar, questActive;
    CanvasGroup questGroup;
    ScrollRect questScroll;
    TextMeshProUGUI questInfo;
    readonly List<TextMeshProUGUI> questTabLabels = new List<TextMeshProUGUI>();
    readonly List<Badge> questTabBadges = new List<Badge>();
    int questTab;
    float questTick;
    bool questDirty;

    public bool QuestsOpen { get { return questOverlay != null && questOverlay.activeSelf; } }

    void BuildQuests()
    {
        questOverlay = Overlay("Quests", new Vector2(1240f, 940f), out questPanel, out questGroup);
        GoldTitle(Header(questPanel, "QUESTS", "Finish quests on the climb to earn gold and gems for the Shop"));

        GameObject trophyHolder = new GameObject("TrophyHolder", typeof(RectTransform));
        trophyHolder.transform.SetParent(questPanel, false);
        GameUIKit.Place((RectTransform)trophyHolder.transform, new Vector2(1f, 1f), new Vector2(-70f, -96f), new Vector2(120f, 120f), new Vector2(1f, 0.5f));
        Image trophy = IconImage(trophyHolder.transform, "trophy", 120f);
        trophy.gameObject.AddComponent<ShopIconBob>();

        questTabBar = new GameObject("Tabs", typeof(RectTransform)).GetComponent<RectTransform>();
        questTabBar.SetParent(questPanel, false);
        questTabBar.anchorMin = new Vector2(0f, 1f);
        questTabBar.anchorMax = new Vector2(1f, 1f);
        questTabBar.pivot = new Vector2(0.5f, 1f);
        questTabBar.offsetMin = new Vector2(50f, -250f);
        questTabBar.offsetMax = new Vector2(-50f, -172f);
        GameObject line = GameUIKit.MakeImage(questTabBar, "Line", new Color(0.25f, 0.45f, 0.95f, 0.55f));
        RectTransform lr = (RectTransform)line.transform;
        lr.anchorMin = Vector2.zero;
        lr.anchorMax = new Vector2(1f, 0f);
        lr.pivot = new Vector2(0.5f, 0f);
        lr.sizeDelta = new Vector2(0f, 3f);
        for (int i = 0; i < QuestTabs.Length; i++)
        {
            int idx = i;
            GameObject tb = GameUIKit.MakeImage(questTabBar, "Tab_" + QuestTabs[i], new Color(1f, 1f, 1f, 0f));
            RectTransform trt = (RectTransform)tb.transform;
            trt.anchorMin = new Vector2(i / (float)QuestTabs.Length, 0f);
            trt.anchorMax = new Vector2((i + 1) / (float)QuestTabs.Length, 1f);
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            Button b = tb.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => ShowQuestTab(idx));
            tb.AddComponent<ShopHover>();
            TextMeshProUGUI tl = GameUIKit.Text(tb.transform, QuestTabs[i], 36, TextAlignmentOptions.Center, Color.white, true);
            GameUIKit.Stretch(tl.rectTransform);
            questTabLabels.Add(tl);
            Badge bd = MakeBadge(tb.transform, new Vector2(-70f, -16f));
            bd.rect.sizeDelta = new Vector2(44f, 44f);
            bd.text.fontSize = 24;
            questTabBadges.Add(bd);
        }
        questActive = (RectTransform)GameUIKit.MakeImage(questTabBar, "Active", GameUIKit.Cyan).transform;
        questActive.anchorMin = questActive.anchorMax = Vector2.zero;
        questActive.pivot = new Vector2(0.5f, 0f);
        questActive.sizeDelta = new Vector2(300f, 7f);

        GameObject list = new GameObject("List", typeof(RectTransform), typeof(Image));
        list.transform.SetParent(questPanel, false);
        RectTransform lrt = (RectTransform)list.transform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(46f, 150f);
        lrt.offsetMax = new Vector2(-46f, -268f);
        list.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);
        list.AddComponent<RectMask2D>();
        questScroll = list.AddComponent<ScrollRect>();
        questScroll.horizontal = false;
        questScroll.movementType = ScrollRect.MovementType.Elastic;
        questScroll.elasticity = 0.08f;
        questScroll.scrollSensitivity = 45f;
        questScroll.viewport = lrt;
        GameObject c = new GameObject("Content", typeof(RectTransform));
        c.transform.SetParent(list.transform, false);
        questContent = (RectTransform)c.transform;
        questContent.anchorMin = new Vector2(0f, 1f);
        questContent.anchorMax = new Vector2(1f, 1f);
        questContent.pivot = new Vector2(0.5f, 1f);
        questContent.sizeDelta = Vector2.zero;
        VerticalLayoutGroup v = c.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(8, 8, 6, 10);
        v.spacing = 14f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        c.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        questScroll.content = questContent;

        questInfo = GameUIKit.Text(questPanel, "", 28, TextAlignmentOptions.MidlineLeft, GameUIKit.Soft, true);
        questInfo.richText = true;
        GameUIKit.Place(questInfo.rectTransform, new Vector2(0f, 0f), new Vector2(70f, 78f), new Vector2(620f, 60f), new Vector2(0f, 0.5f));

        Button close = GameUIKit.Pill(questPanel, "CLOSE  >", GameUIKit.Green, GameUIKit.GreenEdge, 40, CloseQuests);
        GameUIKit.Place((RectTransform)close.transform, new Vector2(1f, 0f), new Vector2(-70f, 78f), new Vector2(340f, 96f), new Vector2(1f, 0.5f));
    }

    public void OpenQuests()
    {
        EnsureEventSystem();
        CloseDaily();
        questOverlay.SetActive(true);
        if (GameUIKit.Font != null) GameUIKit.ApplyFont(questOverlay);
        if (RewardBook.ClaimableDaily() == 0 && RewardBook.ClaimableAchievements() > 0) questTab = 1;
        ShowQuestTab(questTab);
        AudioManager.Get().Play("menu_whoosh", 0.7f);
        StartCoroutine(PopIn(questPanel, questGroup));
    }

    public void CloseQuests()
    {
        if (questOverlay != null) questOverlay.SetActive(false);
        RefreshBadges();
    }

    public void ShowQuestTab(int i)
    {
        questTab = i;
        for (int k = 0; k < questTabLabels.Count; k++) questTabLabels[k].color = k == i ? GameUIKit.Cyan : GameUIKit.Muted;
        float w = questTabBar.rect.width > 0f ? questTabBar.rect.width : 1140f;
        questActive.anchoredPosition = new Vector2(w * (i + 0.5f) / QuestTabs.Length, 0f);
        questActive.sizeDelta = new Vector2(w / QuestTabs.Length - 80f, 7f);
        BuildQuestRows();
        questScroll.verticalNormalizedPosition = 1f;
    }

    void BuildQuestRows()
    {
        for (int k = questContent.childCount - 1; k >= 0; k--) Destroy(questContent.GetChild(k).gameObject);
        if (questTab == 0)
        {
            foreach (QuestDef q in RewardBook.TodaysQuests()) QuestRow(q);
            BonusRow();
        }
        else
        {
            List<QuestDef> list = new List<QuestDef>(RewardBook.Achievements);
            list.Sort((a, b) => Order(a).CompareTo(Order(b)));
            foreach (QuestDef q in list) QuestRow(q);
        }
        if (GameUIKit.Font != null) GameUIKit.ApplyFont(questContent.gameObject);
        RefreshQuestInfo();
        RefreshTabBadges();
        questDirty = false;
    }

    static int Order(QuestDef q)
    {
        if (RewardBook.CanClaim(q)) return 0;
        if (RewardBook.Claimed(q)) return 2;
        return 1;
    }

    void RefreshQuestInfo()
    {
        if (questTab == 0)
            questInfo.text = "NEW QUESTS IN  <color=#FFFFFF>" + RewardBook.Clock(RewardBook.UntilMidnight) + "</color>";
        else
            questInfo.text = "UNLOCKED  <color=#FFD45A>" + RewardBook.UnlockedCount() + "</color> / " + RewardBook.Achievements.Length;
    }

    void RefreshTabBadges()
    {
        if (questTabBadges.Count < 2) return;
        SetBadge(questTabBadges[0], RewardBook.ClaimableDaily());
        SetBadge(questTabBadges[1], RewardBook.ClaimableAchievements());
    }

    RectTransform RowFrame(string name, bool ready, bool claimed)
    {
        Color fill = claimed ? new Color(0.07f, 0.12f, 0.3f, 0.9f) : GameUIKit.RowFill;
        Color edge = ready ? Gold : claimed ? new Color(0.3f, 0.4f, 0.7f, 0.6f) : GameUIKit.Edge;
        GameObject row = GameUIKit.Sliced(questContent, "Row_" + name, GameUIKit.Frame(20, fill, edge, ready ? 4 : 3, ready ? 10 : 0, ready ? Gold : Color.clear));
        row.AddComponent<LayoutElement>().preferredHeight = 132f;
        GameObject shine = GameUIKit.MakeImage(row.transform, "Shine", new Color(1f, 1f, 1f, 0.05f));
        RectTransform sr = (RectTransform)shine.transform;
        sr.anchorMin = new Vector2(0f, 0.5f);
        sr.anchorMax = Vector2.one;
        sr.offsetMin = new Vector2(10f, 0f);
        sr.offsetMax = new Vector2(-10f, -6f);
        shine.GetComponent<Image>().raycastTarget = false;
        return (RectTransform)row.transform;
    }

    void RowBody(RectTransform row, string icon, string title, string desc, int have, int target, string unit, bool claimed)
    {
        GameObject disc = GameUIKit.Sliced(row, "IconDisc", GameUIKit.Frame(40, GameUIKit.Ink, GameUIKit.Edge, 3, 0, Color.clear));
        GameUIKit.Place((RectTransform)disc.transform, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(100f, 100f), new Vector2(0f, 0.5f));
        Image ic = IconImage(disc.transform, icon, 76f);
        ic.rectTransform.anchoredPosition = Vector2.zero;
        if (claimed) ic.color = new Color(1f, 1f, 1f, 0.55f);

        TextMeshProUGUI name = GameUIKit.Text(row, title, 34, TextAlignmentOptions.BottomLeft, claimed ? GameUIKit.Muted : Color.white, true);
        GameUIKit.Glow(name, GameUIKit.Ink);
        GameUIKit.Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(144f, 14f), new Vector2(560f, 46f), new Vector2(0f, 0f));
        TextMeshProUGUI d = GameUIKit.Text(row, desc, 23, TextAlignmentOptions.TopLeft, GameUIKit.Soft);
        d.overflowMode = TextOverflowModes.Ellipsis;
        GameUIKit.Place(d.rectTransform, new Vector2(0f, 0.5f), new Vector2(144f, 12f), new Vector2(560f, 32f), new Vector2(0f, 1f));

        float k = target > 0 ? Mathf.Clamp01(have / (float)target) : 0f;
        bool full = k >= 1f;
        GameObject track = GameUIKit.Sliced(row, "Bar", GameUIKit.Frame(11, GameUIKit.Ink, GameUIKit.Edge, 2, 0, Color.clear));
        GameUIKit.Place((RectTransform)track.transform, new Vector2(0f, 0.5f), new Vector2(144f, -40f), new Vector2(400f, 24f), new Vector2(0f, 0.5f));
        if (k > 0f)
        {
            Color fc = full ? Gold : GameUIKit.Cyan;
            GameObject fill = GameUIKit.Sliced(track.transform, "Fill", GameUIKit.Frame(8, fc, Color.Lerp(fc, Color.white, 0.5f), 2, 4, fc));
            RectTransform fr = (RectTransform)fill.transform;
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = new Vector2(Mathf.Max(k, 0.06f), 1f);
            fr.offsetMin = new Vector2(3f, 3f);
            fr.offsetMax = new Vector2(-3f, -3f);
        }
        TextMeshProUGUI num = GameUIKit.Text(row, Mathf.Min(have, target) + " / " + target + unit, 24, TextAlignmentOptions.MidlineLeft, full ? Gold : GameUIKit.Soft, true);
        GameUIKit.Place(num.rectTransform, new Vector2(0f, 0.5f), new Vector2(556f, -40f), new Vector2(170f, 30f), new Vector2(0f, 0.5f));
    }

    void RowAction(RectTransform row, int gold, int gems, bool ready, bool claimed, UnityEngine.Events.UnityAction claim)
    {
        RectTransform chip = RewardChip(row, gold, gems, 44f);
        GameUIKit.Place(chip, new Vector2(1f, 0.5f), new Vector2(-370f, 0f), new Vector2(170f, 50f), new Vector2(0.5f, 0.5f));
        if (claimed)
        {
            foreach (Graphic g in chip.GetComponentsInChildren<Graphic>()) g.color = new Color(g.color.r, g.color.g, g.color.b, 0.45f);
            GameObject done = GameUIKit.Sliced(row, "Done", GameUIKit.Frame(26, new Color(0.08f, 0.3f, 0.16f), new Color(0.35f, 0.75f, 0.4f), 3, 0, Color.clear));
            GameUIKit.Place((RectTransform)done.transform, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(220f, 84f), new Vector2(1f, 0.5f));
            Check(done.transform, 48f, new Color(0.6f, 1f, 0.6f));
            ((RectTransform)done.transform.Find("Check")).anchoredPosition = new Vector2(-62f, 0f);
            TextMeshProUGUI t = GameUIKit.Text(done.transform, "DONE", 30, TextAlignmentOptions.Center, new Color(0.6f, 1f, 0.6f), true);
            GameUIKit.Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(140f, 60f), new Vector2(0.5f, 0.5f));
            return;
        }
        if (ready)
        {
            Button b = GameUIKit.Pill(row, "CLAIM", GameUIKit.Green, GameUIKit.GreenEdge, 36, claim);
            GameUIKit.Place((RectTransform)b.transform, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(220f, 88f), new Vector2(1f, 0.5f));
            b.gameObject.AddComponent<ShopButtonFX>().Init();
            return;
        }
        GameObject wait = GameUIKit.Sliced(row, "Wait", GameUIKit.Frame(26, new Color(0.08f, 0.1f, 0.24f), new Color(0.3f, 0.38f, 0.65f), 3, 0, Color.clear));
        GameUIKit.Place((RectTransform)wait.transform, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(220f, 84f), new Vector2(1f, 0.5f));
        TextMeshProUGUI w = GameUIKit.Text(wait.transform, "IN PROGRESS", 24, TextAlignmentOptions.Center, GameUIKit.Muted, true);
        GameUIKit.Stretch(w.rectTransform);
    }

    static string Unit(QuestDef q, ref int have, ref int target)
    {
        if (q.stat == "playtime")
        {
            have /= 60;
            target /= 60;
            return " MIN";
        }
        if (q.stat == "height") return " M";
        return "";
    }

    void QuestRow(QuestDef q)
    {
        bool claimed = RewardBook.Claimed(q);
        bool ready = RewardBook.CanClaim(q);
        RectTransform row = RowFrame(q.id, ready, claimed);
        int have = RewardBook.Progress(q), target = q.target;
        string unit = Unit(q, ref have, ref target);
        RowBody(row, q.icon, q.title, q.desc, have, target, unit, claimed);
        RowAction(row, q.gold, q.gems, ready, claimed, () => ClaimQuest(q, row));
    }

    void BonusRow()
    {
        bool claimed = RewardBook.BonusClaimed;
        bool ready = RewardBook.BonusReady;
        RectTransform row = RowFrame("Bonus", ready, claimed);
        RowBody(row, "chest", "DAILY BONUS CHEST", "Claim all 3 daily quests to open it", RewardBook.DailyClaimedCount(), RewardBook.DailyCount, "", claimed);
        RowAction(row, 0, RewardBook.BonusGems, ready, claimed, () =>
        {
            if (!RewardBook.ClaimBonus()) return;
            AudioManager.Get().Play("chest_open", 0.9f);
            Burst(row, "gem", 16, "+" + RewardBook.BonusGems + " GEMS", GemBlue);
            questDirty = true;
        });
    }

    void ClaimQuest(QuestDef q, RectTransform row)
    {
        if (!RewardBook.Claim(q)) return;
        AudioManager.Get().Play("reward_claim", 0.9f);
        Burst(row, q.gems > 0 && q.gold == 0 ? "gem" : "coin", 12, Label(q.gold, q.gems), q.gems > 0 && q.gold == 0 ? GemBlue : Gold);
        questDirty = true;
    }

    void TickQuests()
    {
        if (!QuestsOpen) return;
        if (questDirty)
        {
            float pos = questScroll.verticalNormalizedPosition;
            BuildQuestRows();
            questScroll.verticalNormalizedPosition = pos;
        }
        questTick -= Time.unscaledDeltaTime;
        if (questTick > 0f) return;
        questTick = 0.5f;
        RefreshQuestInfo();
    }
}
