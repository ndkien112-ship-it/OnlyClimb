using System;
using System.Collections.Generic;
using UnityEngine;

public class QuestDef
{
    public readonly string id, stat, title, desc, icon;
    public readonly int target, gold, gems;
    public readonly bool daily;

    public QuestDef(bool daily, string id, string stat, int target, string title, string desc, string icon, int gold, int gems)
    {
        this.daily = daily;
        this.id = id;
        this.stat = stat;
        this.target = target;
        this.title = title;
        this.desc = desc;
        this.icon = icon;
        this.gold = gold;
        this.gems = gems;
    }
}

public static class RewardBook
{
    public const int DailyCount = 3;
    public const int BonusGems = 5;

    public static readonly QuestDef[] DailyPool =
    {
        new QuestDef(true, "d_coin", "coin", 30, "COIN GRABBER", "Collect 30 coins on the climb", "coin", 80, 0),
        new QuestDef(true, "d_cp", "checkpoint", 2, "SAFE SPOTS", "Reach 2 checkpoints", "flag", 100, 0),
        new QuestDef(true, "d_pad", "jumppad", 3, "BOING BOING", "Bounce on 3 jump pads", "pad", 80, 0),
        new QuestDef(true, "d_power", "powerup", 2, "POWERED UP", "Pick up 2 power-ups", "bolt", 90, 0),
        new QuestDef(true, "d_height", "height", 150, "HIGHER AND HIGHER", "Climb 150 m above the start", "mountain", 120, 0),
        new QuestDef(true, "d_time", "playtime", 600, "WARMED UP", "Play for 10 minutes", "clock", 100, 0),
        new QuestDef(true, "d_cart", "cart", 1, "ALL ABOARD", "Ride the mine cart to the end of the rail", "cart", 120, 0),
        new QuestDef(true, "d_ad", "ad", 1, "SPONSOR", "Watch 1 ad in the Shop", "tv", 0, 3),
    };

    public static readonly QuestDef[] Achievements =
    {
        new QuestDef(false, "a_first_cp", "checkpoint", 1, "FIRST STEPS", "Reach your first checkpoint", "flag", 100, 0),
        new QuestDef(false, "a_coin_200", "coin", 200, "COIN COLLECTOR", "Collect 200 coins", "coin", 300, 0),
        new QuestDef(false, "a_coin_1000", "coin", 1000, "TREASURE HUNTER", "Collect 1000 coins", "coin", 0, 10),
        new QuestDef(false, "a_pad_25", "jumppad", 25, "BOUNCY CASTLE", "Bounce on 25 jump pads", "pad", 200, 0),
        new QuestDef(false, "a_cart_5", "cart", 5, "NEXT STOP", "Finish 5 mine cart rides", "cart", 250, 0),
        new QuestDef(false, "a_height_1000", "height", 1000, "SKY HIGH", "Climb 1000 m in total", "mountain", 300, 0),
        new QuestDef(false, "a_death_25", "death", 25, "LAVA TASTER", "Fall into danger 25 times", "skull", 150, 0),
        new QuestDef(false, "a_level1", "level1", 1, "ESCAPE ARTIST", "Clear Level 1", "flame", 0, 15),
        new QuestDef(false, "a_finish", "finish", 1, "NO WAY DOWN", "Reach the top and open the door", "crown", 0, 30),
        new QuestDef(false, "a_fast", "finish_fast", 1, "SPEEDRUNNER", "Finish the climb in under 15 minutes", "clock", 0, 40),
        new QuestDef(false, "a_clean", "finish_clean", 1, "UNTOUCHABLE", "Finish the climb with 3 deaths or fewer", "trophy", 0, 50),
        new QuestDef(false, "a_buy_5", "buy", 5, "SHOPAHOLIC", "Buy 5 items in the Shop", "bag", 300, 0),
        new QuestDef(false, "a_week", "week", 1, "LOYAL CLIMBER", "Claim the day 7 daily reward", "calendar", 0, 25),
        new QuestDef(false, "a_ad_10", "ad", 10, "BIG SUPPORTER", "Watch 10 ads", "tv", 0, 5),
    };

    public static event Action<QuestDef> OnCompleted;
    public static event Action OnChanged;

    static bool demo;
    static readonly Dictionary<string, int> demoInts = new Dictionary<string, int>();
    static readonly Dictionary<string, string> demoStrings = new Dictionary<string, string>();
    static QuestDef[] todays;
    static string todaysKey;
    static bool dirty;

    public static int GetI(string k, int d = 0)
    {
        if (demo) { int v; return demoInts.TryGetValue(k, out v) ? v : d; }
        return PlayerPrefs.GetInt(k, d);
    }

    public static void SetI(string k, int v)
    {
        if (demo) { demoInts[k] = v; return; }
        PlayerPrefs.SetInt(k, v);
        dirty = true;
    }

    public static string GetS(string k)
    {
        if (demo) { string v; return demoStrings.TryGetValue(k, out v) ? v : ""; }
        return PlayerPrefs.GetString(k, "");
    }

    public static void SetS(string k, string v)
    {
        if (demo) { demoStrings[k] = v; return; }
        PlayerPrefs.SetString(k, v);
        dirty = true;
    }

    public static void Flush()
    {
        if (!dirty) return;
        dirty = false;
        PlayerPrefs.Save();
    }

    public static string DayKey(DateTime d)
    {
        return d.ToString("yyyyMMdd");
    }

    public static string Today { get { return DayKey(DateTime.Now); } }

    public static TimeSpan UntilMidnight { get { return DateTime.Today.AddDays(1) - DateTime.Now; } }

    public static string Clock(TimeSpan t)
    {
        return string.Format("{0:00}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds);
    }

    static void EnsureDay()
    {
        string today = Today;
        if (GetS("oc_dq_day") == today) return;
        SetS("oc_dq_day", today);
        foreach (QuestDef q in DailyPool)
        {
            SetI("oc_dq_" + q.stat, 0);
            SetI("oc_dqc_" + q.id, 0);
        }
        SetI("oc_dq_bonus", 0);
    }

    public static QuestDef[] TodaysQuests()
    {
        string today = Today;
        if (todays != null && todaysKey == today) return todays;
        List<QuestDef> pool = new List<QuestDef>(DailyPool);
        System.Random r = new System.Random(int.Parse(today));
        todays = new QuestDef[DailyCount];
        for (int i = 0; i < DailyCount; i++)
        {
            int k = r.Next(pool.Count);
            todays[i] = pool[k];
            pool.RemoveAt(k);
        }
        todaysKey = today;
        return todays;
    }

    static bool IsToday(QuestDef q)
    {
        return Array.IndexOf(TodaysQuests(), q) >= 0;
    }

    public static int Progress(QuestDef q)
    {
        EnsureDay();
        return q.daily ? GetI("oc_dq_" + q.stat) : GetI("oc_stat_" + q.stat);
    }

    public static bool Done(QuestDef q)
    {
        return Progress(q) >= q.target;
    }

    public static bool Claimed(QuestDef q)
    {
        EnsureDay();
        return GetI((q.daily ? "oc_dqc_" : "oc_ach_") + q.id) == 1;
    }

    public static bool CanClaim(QuestDef q)
    {
        if (q.daily && !IsToday(q)) return false;
        return Done(q) && !Claimed(q);
    }

    public static void Report(string stat, int amount = 1)
    {
        if (amount <= 0) return;
        EnsureDay();
        List<QuestDef> watch = new List<QuestDef>();
        foreach (QuestDef q in Achievements) if (q.stat == stat && !Done(q)) watch.Add(q);
        foreach (QuestDef q in TodaysQuests()) if (q.stat == stat && !Done(q)) watch.Add(q);

        SetI("oc_stat_" + stat, GetI("oc_stat_" + stat) + amount);
        SetI("oc_dq_" + stat, GetI("oc_dq_" + stat) + amount);

        foreach (QuestDef q in watch)
            if (Done(q) && OnCompleted != null) OnCompleted(q);
        if (watch.Count > 0 && OnChanged != null) OnChanged();
    }

    public static void ReportFinish(float time, int deaths)
    {
        Report("finish");
        if (time > 0f && time < 900f) Report("finish_fast");
        if (deaths <= 3) Report("finish_clean");
    }

    public static bool Claim(QuestDef q)
    {
        if (!CanClaim(q)) return false;
        SetI((q.daily ? "oc_dqc_" : "oc_ach_") + q.id, 1);
        Grant(q.gold, q.gems);
        Flush();
        if (OnChanged != null) OnChanged();
        return true;
    }

    public static int DailyClaimedCount()
    {
        int n = 0;
        foreach (QuestDef q in TodaysQuests()) if (Claimed(q)) n++;
        return n;
    }

    public static bool BonusClaimed { get { EnsureDay(); return GetI("oc_dq_bonus") == 1; } }

    public static bool BonusReady { get { return DailyClaimedCount() >= DailyCount && !BonusClaimed; } }

    public static bool ClaimBonus()
    {
        if (!BonusReady) return false;
        SetI("oc_dq_bonus", 1);
        Grant(0, BonusGems);
        Flush();
        if (OnChanged != null) OnChanged();
        return true;
    }

    public static int UnlockedCount()
    {
        int n = 0;
        foreach (QuestDef q in Achievements) if (Done(q)) n++;
        return n;
    }

    public static int ClaimableDaily()
    {
        int n = BonusReady ? 1 : 0;
        foreach (QuestDef q in TodaysQuests()) if (CanClaim(q)) n++;
        return n;
    }

    public static int ClaimableAchievements()
    {
        int n = 0;
        foreach (QuestDef q in Achievements) if (CanClaim(q)) n++;
        return n;
    }

    public static void Grant(int gold, int gems)
    {
        CurrencyManager wallet = CurrencyManager.Instance;
        if (wallet == null) return;
        if (gold > 0) wallet.AddGold(gold);
        if (gems > 0) wallet.AddGems(gems);
    }

    public static void Demo(bool on)
    {
        demo = on;
        demoInts.Clear();
        demoStrings.Clear();
        todays = null;
        if (!on) { if (OnChanged != null) OnChanged(); return; }
        QuestDef[] t = TodaysQuests();
        SetS("oc_dq_day", Today);
        SetI("oc_dq_" + t[0].stat, t[0].target);
        SetI("oc_dqc_" + t[0].id, 1);
        SetI("oc_dq_" + t[1].stat, t[1].target);
        SetI("oc_dq_" + t[2].stat, Mathf.Max(1, t[2].target * 2 / 5));
        int[] stats = { 1, 260, 260, 14, 3, 640, 25, 1, 0, 0, 0, 2, 0, 4 };
        for (int i = 0; i < Achievements.Length; i++)
            SetI("oc_stat_" + Achievements[i].stat, Mathf.Max(GetI("oc_stat_" + Achievements[i].stat), stats[i]));
        SetI("oc_ach_a_first_cp", 1);
        SetI("oc_ach_a_coin_200", 1);
        SetI("oc_ach_a_level1", 1);
        SetS("oc_login_last", DayKey(DateTime.Now.AddDays(-1)));
        SetI("oc_login_streak", 3);
        if (OnChanged != null) OnChanged();
    }
}

public static class DailyLogin
{
    public static readonly int[] Gold = { 80, 120, 0, 180, 250, 0, 400 };
    public static readonly int[] Gems = { 0, 0, 5, 0, 0, 10, 20 };

    public static event Action OnChanged;

    static string Last { get { return RewardBook.GetS("oc_login_last"); } }
    static int Streak { get { return RewardBook.GetI("oc_login_streak"); } }

    public static bool CanClaim { get { return Last != RewardBook.Today; } }

    public static bool ContinuesStreak
    {
        get { return Last == RewardBook.DayKey(DateTime.Now.AddDays(-1)); }
    }

    public static int TodayIndex
    {
        get
        {
            if (!CanClaim) return Mathf.Clamp(Streak - 1, 0, 6);
            if (ContinuesStreak) return Streak % 7;
            return 0;
        }
    }

    public static int ClaimedInCycle
    {
        get
        {
            if (!CanClaim) return Mathf.Clamp(Streak, 0, 7);
            if (ContinuesStreak) return Streak % 7;
            return 0;
        }
    }

    public static bool Claim()
    {
        if (!CanClaim) return false;
        int i = TodayIndex;
        RewardBook.SetS("oc_login_last", RewardBook.Today);
        RewardBook.SetI("oc_login_streak", i + 1);
        RewardBook.Grant(Gold[i], Gems[i]);
        RewardBook.Flush();
        if (i == 6) RewardBook.Report("week");
        if (OnChanged != null) OnChanged();
        return true;
    }

    public static bool CanDouble
    {
        get { return !CanClaim && RewardBook.GetS("oc_login_double") != RewardBook.Today; }
    }

    public static void Double()
    {
        if (!CanDouble) return;
        int i = TodayIndex;
        RewardBook.SetS("oc_login_double", RewardBook.Today);
        RewardBook.Grant(Gold[i], Gems[i]);
        RewardBook.Flush();
        if (OnChanged != null) OnChanged();
    }
}
