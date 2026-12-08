using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class RewardsUI
{
    static readonly Color CoinTop = new Color(1f, 0.6f, 0.16f), CoinBottom = new Color(0.58f, 0.14f, 0.05f);
    static readonly Color GemTop = new Color(0.5f, 0.42f, 1f), GemBottom = new Color(0.17f, 0.08f, 0.48f);
    static readonly Color ChestTop = new Color(0.86f, 0.3f, 0.9f), ChestBottom = new Color(0.3f, 0.05f, 0.42f);

    GameObject dailyOverlay;
    RectTransform dailyPanel, cardRow, trackFill;
    CanvasGroup dailyGroup;
    Button dailyMain;
    TextMeshProUGUI dailyMainText, dailyTimer, streakText;
    Image dailyMainImage;
    GameObject dailyAdTag;
    readonly List<RectTransform> cards = new List<RectTransform>();
    readonly List<Image> spinners = new List<Image>();
    readonly List<Image> halos = new List<Image>();
    readonly List<Image> sparkles = new List<Image>();
    readonly List<Image> nodes = new List<Image>();
    float dailyTick;

    public bool DailyOpen { get { return dailyOverlay != null && dailyOverlay.activeSelf; } }

    void BuildDaily()
    {
        dailyOverlay = Overlay("Daily", new Vector2(1440f, 880f), out dailyPanel, out dailyGroup);
        TextMeshProUGUI title = Header(dailyPanel, "DAILY REWARDS", "Come back every day - day 7 hides a treasure chest");
        GoldTitle(title);

        GameObject stage = GameUIKit.Sliced(dailyPanel, "Stage", GameUIKit.Frame(30, new Color(0.02f, 0.03f, 0.12f, 0.55f), new Color(0.35f, 0.5f, 1f, 0.35f), 2, 0, Color.clear));
        GameUIKit.Place((RectTransform)stage.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1360f, 500f), new Vector2(0.5f, 0.5f));
        stage.GetComponent<Image>().raycastTarget = false;
        Image bigGlow = ArtImage(stage.transform, "Glow", GlowSprite, new Color(0.4f, 0.55f, 1f, 0.35f), 900f);
        bigGlow.rectTransform.sizeDelta = new Vector2(1300f, 520f);
        for (int i = 0; i < 18; i++)
        {
            Image st = ArtImage(stage.transform, "Sparkle", StarSprite, new Color(1f, 0.95f, 0.7f, 0f), Random.Range(18f, 34f));
            st.rectTransform.anchoredPosition = new Vector2(Random.Range(-660f, 660f), Random.Range(-230f, 230f));
            sparkles.Add(st);
        }

        GameObject chip = GameUIKit.Sliced(dailyPanel, "Streak", GameUIKit.Frame(26, new Color(0.3f, 0.1f, 0.03f, 0.95f), Gold, 4, 12, new Color(1f, 0.55f, 0.1f)));
        GameUIKit.Place((RectTransform)chip.transform, new Vector2(1f, 1f), new Vector2(-64f, -84f), new Vector2(400f, 86f), new Vector2(1f, 0.5f));
        Image flame = IconImage(chip.transform, "flame", 66f);
        GameUIKit.Place(flame.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 4f), new Vector2(66f, 66f), new Vector2(0f, 0.5f));
        streakText = GameUIKit.Text(chip.transform, "", 34, TextAlignmentOptions.MidlineLeft, Color.white, true);
        streakText.richText = true;
        streakText.enableAutoSizing = true;
        streakText.fontSizeMin = 18;
        streakText.fontSizeMax = 34;
        GameUIKit.Glow(streakText, GameUIKit.Ink);
        GameUIKit.Place(streakText.rectTransform, new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(296f, 60f), new Vector2(0f, 0.5f));

        GameObject row = new GameObject("Cards", typeof(RectTransform));
        row.transform.SetParent(dailyPanel, false);
        cardRow = (RectTransform)row.transform;
        GameUIKit.Place(cardRow, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1310f, 330f), new Vector2(0.5f, 0.5f));

        BuildTrack();

        Button close = GameUIKit.Pill(dailyPanel, "CLOSE", new Color(0.2f, 0.22f, 0.35f), new Color(0.45f, 0.5f, 0.75f), 30, CloseDaily);
        GameUIKit.Place((RectTransform)close.transform, new Vector2(0f, 0f), new Vector2(70f, 84f), new Vector2(240f, 80f), new Vector2(0f, 0.5f));

        dailyMain = GameUIKit.Pill(dailyPanel, "CLAIM", GameUIKit.Green, GameUIKit.GreenEdge, 42, OnDailyMain);
        GameUIKit.Place((RectTransform)dailyMain.transform, new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(500f, 106f), new Vector2(0.5f, 0.5f));
        dailyMainText = dailyMain.GetComponentInChildren<TextMeshProUGUI>();
        dailyMainImage = dailyMain.GetComponent<Image>();
        dailyAdTag = GameUIKit.Sliced(dailyMain.transform, "AdTag", GameUIKit.Frame(10, new Color(1f, 0.85f, 0.1f), new Color(0.4f, 0.25f, 0f), 2, 0, Color.clear));
        GameUIKit.Place((RectTransform)dailyAdTag.transform, new Vector2(0f, 1f), new Vector2(22f, 6f), new Vector2(60f, 32f), new Vector2(0f, 0.5f));
        dailyAdTag.GetComponent<Image>().raycastTarget = false;
        TextMeshProUGUI at = GameUIKit.Text(dailyAdTag.transform, "AD", 22, TextAlignmentOptions.Center, Color.black, true);
        GameUIKit.Stretch(at.rectTransform);

        dailyTimer = GameUIKit.Text(dailyPanel, "", 26, TextAlignmentOptions.MidlineRight, GameUIKit.Soft, true);
        dailyTimer.richText = true;
        dailyTimer.enableWordWrapping = true;
        GameUIKit.Place(dailyTimer.rectTransform, new Vector2(1f, 0f), new Vector2(-70f, 84f), new Vector2(360f, 80f), new Vector2(1f, 0.5f));
    }

    static float CardX(int i)
    {
        float x = -655f;
        for (int k = 0; k < i; k++) x += 148f + 18f;
        return x + (i == 6 ? 155f : 74f);
    }

    void BuildTrack()
    {
        GameObject track = new GameObject("StreakTrack", typeof(RectTransform));
        track.transform.SetParent(dailyPanel, false);
        RectTransform tr = (RectTransform)track.transform;
        GameUIKit.Place(tr, new Vector2(0.5f, 0.5f), new Vector2(0f, -195f), new Vector2(1310f, 40f), new Vector2(0.5f, 0.5f));
        float x0 = CardX(0), x1 = CardX(6);
        GameObject bar = GameUIKit.Sliced(tr, "Bar", GameUIKit.Frame(8, new Color(0.03f, 0.05f, 0.16f), new Color(0.3f, 0.42f, 0.85f), 2, 0, Color.clear));
        GameUIKit.Place((RectTransform)bar.transform, new Vector2(0.5f, 0.5f), new Vector2((x0 + x1) * 0.5f, 0f), new Vector2(x1 - x0, 18f), new Vector2(0.5f, 0.5f));
        GameObject fill = GameUIKit.Sliced(tr, "Fill", GameUIKit.Frame(6, Gold, new Color(1f, 0.95f, 0.6f), 2, 6, new Color(1f, 0.6f, 0.1f)));
        trackFill = (RectTransform)fill.transform;
        GameUIKit.Place(trackFill, new Vector2(0.5f, 0.5f), new Vector2(x0, 0f), new Vector2(0f, 14f), new Vector2(0f, 0.5f));
        for (int i = 0; i < 7; i++)
        {
            GameObject n = GameUIKit.Sliced(tr, "Node" + i, GameUIKit.Frame(16, Color.white, Color.white, 0, 6, Color.white));
            GameUIKit.Place((RectTransform)n.transform, new Vector2(0.5f, 0.5f), new Vector2(CardX(i), 0f), new Vector2(i == 6 ? 40f : 32f, i == 6 ? 40f : 32f), new Vector2(0.5f, 0.5f));
            Image img = n.GetComponent<Image>();
            img.raycastTarget = false;
            nodes.Add(img);
        }
    }

    public void OpenDaily()
    {
        EnsureEventSystem();
        CloseQuests();
        dailyOverlay.SetActive(true);
        if (GameUIKit.Font != null) GameUIKit.ApplyFont(dailyOverlay);
        BuildCards();
        RefreshDaily();
        AudioManager.Get().Play("menu_whoosh", 0.7f);
        StartCoroutine(PopIn(dailyPanel, dailyGroup));
    }

    public void CloseDaily()
    {
        if (dailyOverlay != null) dailyOverlay.SetActive(false);
        RefreshBadges();
    }

    void BuildCards()
    {
        for (int i = cardRow.childCount - 1; i >= 0; i--) Destroy(cardRow.GetChild(i).gameObject);
        cards.Clear();
        spinners.Clear();
        halos.Clear();
        int claimed = DailyLogin.ClaimedInCycle;
        int today = DailyLogin.TodayIndex;
        bool canClaim = DailyLogin.CanClaim;
        for (int i = 0; i < 7; i++)
        {
            float w = i == 6 ? 310f : 148f;
            cards.Add(Card(i, new Vector2(CardX(i), 0f), new Vector2(w, 300f), i < claimed, canClaim && i == today));
        }
        for (int i = 0; i < nodes.Count; i++)
        {
            bool done = i < claimed;
            bool now = canClaim && i == today;
            nodes[i].color = done ? Gold : now ? Color.white : new Color(0.22f, 0.28f, 0.55f);
        }
        float x0 = CardX(0);
        float reach = claimed > 0 ? CardX(Mathf.Min(claimed, 7) - 1) : x0;
        if (canClaim) reach = CardX(today);
        trackFill.sizeDelta = new Vector2(Mathf.Max(0f, reach - x0), 14f);
        if (GameUIKit.Font != null) GameUIKit.ApplyFont(cardRow.gameObject);
    }

    RectTransform Card(int i, Vector2 pos, Vector2 size, bool claimed, bool today)
    {
        int gold = DailyLogin.Gold[i], gems = DailyLogin.Gems[i];
        bool chestDay = i == 6;
        Color top = chestDay ? ChestTop : gems > 0 ? GemTop : CoinTop;
        Color bottom = chestDay ? ChestBottom : gems > 0 ? GemBottom : CoinBottom;
        if (claimed)
        {
            top = Color.Lerp(top, new Color(0.25f, 0.3f, 0.35f), 0.75f);
            bottom = Color.Lerp(bottom, new Color(0.08f, 0.1f, 0.14f), 0.75f);
        }
        else if (!today)
        {
            top = Color.Lerp(top, Color.black, 0.22f);
            bottom = Color.Lerp(bottom, Color.black, 0.22f);
        }
        Color border = today ? new Color(1f, 0.93f, 0.55f) : claimed ? new Color(0.45f, 0.85f, 0.5f) : Color.Lerp(top, Color.white, 0.45f);

        GameObject holder = new GameObject("Day" + (i + 1), typeof(RectTransform));
        holder.transform.SetParent(cardRow, false);
        RectTransform rt = (RectTransform)holder.transform;
        GameUIKit.Place(rt, new Vector2(0.5f, 0.5f), pos, size, new Vector2(0.5f, 0.5f));

        if (today)
        {
            GameObject halo = GameUIKit.Sliced(holder.transform, "Halo", GameUIKit.Frame(30, new Color(1f, 0.8f, 0.3f, 0f), new Color(1f, 0.85f, 0.3f, 0.9f), 3, 22, new Color(1f, 0.7f, 0.15f)));
            GameUIKit.Stretch((RectTransform)halo.transform, -18f);
            Image hi = halo.GetComponent<Image>();
            hi.raycastTarget = false;
            halos.Add(hi);
        }

        GameObject card = new GameObject("Card", typeof(RectTransform), typeof(Image));
        card.transform.SetParent(holder.transform, false);
        GameUIKit.Stretch((RectTransform)card.transform);
        Image ci = card.GetComponent<Image>();
        ci.sprite = CardSprite(22, top, bottom, border, today ? 5 : 4);
        ci.type = Image.Type.Sliced;
        ci.raycastTarget = false;
        card.AddComponent<Shadow>().effectDistance = new Vector2(0f, -6f);

        GameObject band = GameUIKit.Sliced(card.transform, "Band", GameUIKit.Frame(14, new Color(0f, 0f, 0f, 0.28f), new Color(1f, 1f, 1f, 0.12f), 2, 0, Color.clear));
        RectTransform br = (RectTransform)band.transform;
        br.anchorMin = new Vector2(0f, 1f);
        br.anchorMax = new Vector2(1f, 1f);
        br.pivot = new Vector2(0.5f, 1f);
        br.offsetMin = new Vector2(10f, -62f);
        br.offsetMax = new Vector2(-10f, -12f);
        band.GetComponent<Image>().raycastTarget = false;
        TextMeshProUGUI day = GameUIKit.Text(band.transform, "DAY " + (i + 1), 30, TextAlignmentOptions.Center, today ? new Color(1f, 0.95f, 0.6f) : Color.white, true);
        GameUIKit.Glow(day, new Color(0.1f, 0.03f, 0f));
        GameUIKit.Stretch(day.rectTransform);

        GameObject artRoot = new GameObject("Art", typeof(RectTransform));
        artRoot.transform.SetParent(card.transform, false);
        GameUIKit.Place((RectTransform)artRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(size.x, 172f), new Vector2(0.5f, 0.5f));
        artRoot.AddComponent<RectMask2D>();

        float iconSize = chestDay ? 168f : 96f;
        if (today || chestDay)
        {
            Image rays = ArtImage(artRoot.transform, "Rays", RaysSprite, chestDay ? new Color(1f, 0.85f, 0.4f, 0.55f) : new Color(1f, 0.95f, 0.6f, 0.6f), chestDay ? 320f : 220f);
            spinners.Add(rays);
        }
        ArtImage(artRoot.transform, "Glow", GlowSprite, new Color(1f, 0.95f, 0.75f, claimed ? 0.12f : 0.45f), iconSize * 1.6f);

        GameObject iconHolder = new GameObject("IconHolder", typeof(RectTransform));
        iconHolder.transform.SetParent(artRoot.transform, false);
        ((RectTransform)iconHolder.transform).sizeDelta = new Vector2(iconSize, iconSize);
        Image ic = IconImage(iconHolder.transform, chestDay ? "chest" : gems > 0 ? "gem" : "coin", iconSize);
        if (!claimed) ic.gameObject.AddComponent<ShopIconBob>().phase = i * 0.9f;
        if (claimed) ic.color = new Color(1f, 1f, 1f, 0.45f);

        GameObject pill = GameUIKit.Sliced(card.transform, "Amount", GameUIKit.Frame(20, new Color(0f, 0f, 0f, 0.38f), new Color(1f, 1f, 1f, 0.18f), 2, 0, Color.clear));
        GameUIKit.Place((RectTransform)pill.transform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(size.x - 20f, 52f), new Vector2(0.5f, 0f));
        pill.GetComponent<Image>().raycastTarget = false;
        RectTransform chip = RewardChip(pill.transform, gold, gems, chestDay ? 40f : 34f);
        GameUIKit.Stretch(chip);

        if (claimed)
        {
            GameObject disc = GameUIKit.Sliced(card.transform, "Done", GameUIKit.Frame(36, new Color(0.2f, 0.75f, 0.28f), new Color(0.85f, 1f, 0.7f), 5, 12, new Color(0.4f, 1f, 0.4f)));
            GameUIKit.Place((RectTransform)disc.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(88f, 88f), new Vector2(0.5f, 0.5f));
            disc.transform.localRotation = Quaternion.Euler(0f, 0f, -8f);
            Check(disc.transform, 74f, Color.white);
        }
        if (today)
        {
            GameObject tag = GameUIKit.Sliced(holder.transform, "Today", GameUIKit.Frame(16, new Color(1f, 0.82f, 0.2f), new Color(0.5f, 0.22f, 0f), 3, 8, new Color(1f, 0.7f, 0.1f)));
            GameUIKit.Place((RectTransform)tag.transform, new Vector2(0.5f, 1f), new Vector2(0f, 6f), new Vector2(Mathf.Min(size.x - 6f, 136f), 40f), new Vector2(0.5f, 0.5f));
            tag.GetComponent<Image>().raycastTarget = false;
            TextMeshProUGUI tt = GameUIKit.Text(tag.transform, "TODAY", 26, TextAlignmentOptions.Center, new Color(0.35f, 0.12f, 0f), true);
            GameUIKit.Stretch(tt.rectTransform);
        }
        return rt;
    }

    void RefreshDaily()
    {
        if (!DailyOpen) return;
        int claimed = DailyLogin.ClaimedInCycle;
        streakText.text = "STREAK  <color=#FFD45A>" + claimed + "</color><size=75%><color=#C8D4FF> / 7</color></size>";
        AdsManager ads = AdsManager.Get();
        string clock = "<color=#FFFFFF>" + RewardBook.Clock(RewardBook.UntilMidnight) + "</color>";
        if (DailyLogin.CanClaim)
        {
            SetMain("CLAIM  DAY " + (DailyLogin.TodayIndex + 1), GameUIKit.Green, GameUIKit.GreenEdge, true, false);
            dailyTimer.text = "TODAY ENDS IN\n" + clock;
        }
        else if (DailyLogin.CanDouble)
        {
            SetMain(ads.IsReady ? "WATCH AD  x2" : ads.Status(AdReward.Gold), new Color(0.85f, 0.55f, 0.05f), new Color(1f, 0.85f, 0.3f), ads.IsReady, true);
            dailyTimer.text = "NEXT REWARD IN\n" + clock;
        }
        else
        {
            SetMain("SEE YOU TOMORROW", new Color(0.2f, 0.22f, 0.35f), new Color(0.45f, 0.5f, 0.75f), false, false);
            dailyTimer.text = "NEXT REWARD IN\n" + clock;
        }
    }

    void SetMain(string text, Color fill, Color edge, bool active, bool ad)
    {
        dailyMainText.text = text;
        dailyMainImage.sprite = GameUIKit.Frame(26, fill, edge, 4, 10, edge);
        dailyMainImage.color = new Color(1f, 1f, 1f, active ? 1f : 0.6f);
        dailyMain.interactable = active;
        dailyAdTag.SetActive(ad);
    }

    void TickDaily()
    {
        if (!DailyOpen) return;
        float now = Time.unscaledTime;
        dailyTick -= Time.unscaledDeltaTime;
        if (dailyTick <= 0f)
        {
            dailyTick = 0.25f;
            RefreshDaily();
        }
        foreach (Image r in spinners) if (r != null) r.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -now * 22f);
        foreach (Image h in halos)
            if (h != null) h.color = new Color(1f, 1f, 1f, 0.55f + 0.45f * Mathf.Sin(now * 4f));
        for (int i = 0; i < sparkles.Count; i++)
        {
            Image s = sparkles[i];
            float k = Mathf.Sin(now * (1.3f + i * 0.17f) + i * 2.1f);
            float a = Mathf.Clamp01(k) * 0.9f;
            s.color = new Color(1f, 0.95f, 0.7f, a);
            s.rectTransform.localScale = Vector3.one * (0.4f + a);
            s.rectTransform.localRotation = Quaternion.Euler(0f, 0f, now * 40f + i * 20f);
        }
        if (DailyLogin.CanClaim)
        {
            int t = DailyLogin.TodayIndex;
            if (t < cards.Count && cards[t] != null) cards[t].localScale = Vector3.one * (1.04f + 0.03f * Mathf.Sin(now * 4f));
            if (t < nodes.Count) nodes[t].rectTransform.localScale = Vector3.one * (1f + 0.25f * Mathf.Abs(Mathf.Sin(now * 3f)));
            dailyMain.transform.localScale = Vector3.one * (1f + 0.035f * Mathf.Sin(now * 5f));
        }
        else dailyMain.transform.localScale = Vector3.one;
    }

    void OnDailyMain()
    {
        if (DailyLogin.CanClaim)
        {
            int i = DailyLogin.TodayIndex;
            if (!DailyLogin.Claim()) return;
            RectTransform card = cards[i];
            AudioManager.Get().Play(i == 6 ? "chest_open" : "reward_claim", 0.9f);
            Burst(card, DailyLogin.Gems[i] > 0 && DailyLogin.Gold[i] == 0 ? "gem" : "coin", i == 6 ? 22 : 12, Label(DailyLogin.Gold[i], DailyLogin.Gems[i]), Gold);
            BuildCards();
            StartCoroutine(Punch(cards[i]));
            RefreshDaily();
            RefreshBadges();
            return;
        }
        if (!DailyLogin.CanDouble) return;
        AdsManager ads = AdsManager.Get();
        if (!ads.IsReady) return;
        ads.ShowRewarded(ok =>
        {
            if (!ok) return;
            int i = DailyLogin.TodayIndex;
            DailyLogin.Double();
            AudioManager.Get().Play("reward_claim", 0.9f);
            if (i < cards.Count) Burst(cards[i], DailyLogin.Gems[i] > 0 && DailyLogin.Gold[i] == 0 ? "gem" : "coin", 12, "x2  " + Label(DailyLogin.Gold[i], DailyLogin.Gems[i]), Gold);
            RefreshDaily();
        });
    }

    static string Label(int gold, int gems)
    {
        string s = "";
        if (gold > 0) s += "+" + gold + " GOLD";
        if (gems > 0) s += (s.Length > 0 ? "  " : "") + "+" + gems + " GEMS";
        return s;
    }

    static IEnumerator Punch(RectTransform rt)
    {
        float t = 0f;
        while (t < 0.45f && rt != null)
        {
            t += Time.unscaledDeltaTime;
            float k = t / 0.45f;
            rt.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(k * Mathf.PI) * (1f - k));
            yield return null;
        }
        if (rt != null) rt.localScale = Vector3.one;
    }
}
