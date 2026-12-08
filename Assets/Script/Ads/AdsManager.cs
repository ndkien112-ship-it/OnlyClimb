using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_ANDROID || UNITY_IOS
using UnityEngine.Advertisements;
#endif

public enum AdReward { Gold, Gems }

// ADS MANAGER: quảng cáo có thưởng (Rewarded Ads). Xem hết quảng cáo thì nhận +200 vàng hoặc +5 gems.
// Dùng Unity Ads trên Android/iOS; trên PC dùng quảng cáo mô phỏng vì Unity Ads không hỗ trợ Windows.
public class AdsManager : MonoBehaviour
{
    public static AdsManager Instance { get; private set; }

    [Header("Unity Ads")]
    public string androidGameId = "0000000";
    public string iosGameId = "0000000";
    public string androidRewardedId = "Rewarded_Android";
    public string iosRewardedId = "Rewarded_iOS";
    public bool testMode = true;

    [Header("Rewards")]
    // Phần thưởng và giới hạn chống lạm dụng: tối đa 10 lần/ngày, mỗi lần cách nhau 30 giây
    public int goldReward = 200;
    public int gemReward = 5;
    public int dailyLimit = 10;
    public float cooldown = 30f;

    [Header("Simulated ad (PC / Editor)")]
    public float simulatedLength = 6f;

    [Header("Debug")]
    public string backend;
    public string lastEvent;
    public int watchedToday;

    // Lưu ngày và số lần đã xem trong ngày vào PlayerPrefs
    const string DayKey = "oc_ad_day";
    const string CountKey = "oc_ad_count";

    // Interface IAdBackend: AdsManager không cần biết đang dùng quảng cáo thật hay mô phỏng
    IAdBackend ads;
    float nextReady;
    // Callback chờ kết quả: true = xem hết, false = bỏ qua/lỗi
    Action<bool> pending;

    // Sự kiện để nút WATCH AD trong Shop tự cập nhật chữ
    public event Action OnStateChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    // Tự tạo AdsManager khi game chạy
    static void Boot()
    {
        Get();
    }

    public static AdsManager Get()
    {
        if (Instance != null) return Instance;
        GameObject go = new GameObject("AdsManager");
        DontDestroyOnLoad(go);
        return go.AddComponent<AdsManager>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        ResetDayIfNeeded();
    }

    // Chọn backend theo nền tảng
    void Start()
    {
// Biên dịch có điều kiện: đoạn này chỉ có trong bản Android/iOS
#if UNITY_ANDROID || UNITY_IOS
        if (Advertisement.isSupported)
        {
#if UNITY_IOS
            ads = new UnityAdsBackend(iosGameId, iosRewardedId, testMode, this);
#else
            ads = new UnityAdsBackend(androidGameId, androidRewardedId, testMode, this);
#endif
        }
#endif
        // Không phải điện thoại thì dùng quảng cáo mô phỏng (bản Windows .exe)
        if (ads == null) ads = new SimulatedAdBackend(this);
        backend = ads.Name;
        ads.Init();
    }

    // Sẵn sàng hiện quảng cáo: đã tải xong, còn lượt trong ngày, hết thời gian chờ, không có quảng cáo đang mở
    public bool IsReady
    {
        get { return ads != null && ads.Ready && Left > 0 && CooldownLeft <= 0f && pending == null; }
    }

    public int Left
    {
        get
        {
            ResetDayIfNeeded();
            return Mathf.Max(0, dailyLimit - watchedToday);
        }
    }

    public float CooldownLeft
    {
        get { return Mathf.Max(0f, nextReady - Time.unscaledTime); }
    }

    public int RewardAmount(AdReward r)
    {
        return r == AdReward.Gold ? goldReward : gemReward;
    }

    // Chữ hiện trên nút: hết lượt, đang tải, chờ bao nhiêu giây, hoặc "WATCH AD +200 GOLD"
    public string Status(AdReward r)
    {
        if (Left <= 0) return "COME BACK TOMORROW";
        if (pending != null) return "LOADING...";
        float cd = CooldownLeft;
        if (cd > 0f) return "WAIT " + Mathf.CeilToInt(cd) + "s";
        if (ads == null || !ads.Ready) return "LOADING AD...";
        return "WATCH AD  +" + RewardAmount(r) + (r == AdReward.Gold ? " GOLD" : " GEMS");
    }

    // Shop gọi hàm này: hiện quảng cáo, xem xong thì cộng thưởng và báo kết quả qua callback
    public void ShowRewarded(AdReward reward, Action<bool> done)
    {
        if (!IsReady)
        {
            if (done != null) done(false);
            return;
        }
        // Lambda lưu lại để gọi khi quảng cáo kết thúc: xem hết (ok = true) mới cộng thưởng
        pending = ok =>
        {
            if (ok) Grant(reward);
            if (done != null) done(ok);
        };
        Log("show " + reward);
        ads.Show();
        Changed();
    }

    // Quảng cáo không kèm thưởng mặc định: nơi gọi tự quyết định thưởng (ví dụ nhân đôi quà hằng ngày)
    public void ShowRewarded(Action<bool> done)
    {
        if (!IsReady)
        {
            if (done != null) done(false);
            return;
        }
        pending = ok => { if (done != null) done(ok); };
        Log("show bonus");
        ads.Show();
        Changed();
    }

    // Backend gọi khi quảng cáo đóng
    public void Finish(bool completed)
    {
        Log(completed ? "completed" : "skipped / failed");
        Action<bool> cb = pending;
        pending = null;
        if (completed)
        {
            // Xem hết: tăng số lần trong ngày, lưu lại, đặt thời gian chờ 30 giây
            watchedToday++;
            PlayerPrefs.SetInt(CountKey, watchedToday);
            PlayerPrefs.Save();
            nextReady = Time.unscaledTime + cooldown;
            RewardBook.Report("ad");
        }
        if (cb != null) cb(completed);
        // Tải sẵn quảng cáo tiếp theo
        ads.Load();
        Changed();
    }

    // Cộng thưởng qua CurrencyManager
    void Grant(AdReward reward)
    {
        CurrencyManager wallet = CurrencyManager.Instance;
        if (wallet == null) return;
        if (reward == AdReward.Gold) wallet.AddGold(goldReward);
        else wallet.AddGems(gemReward);
        AudioManager.Get().Play("coin_pickup");
    }

    public void Log(string e)
    {
        lastEvent = DateTime.Now.ToString("HH:mm:ss") + "  " + e;
        Debug.Log("[Ads] " + e);
    }

    public void Changed()
    {
        if (OnStateChanged != null) OnStateChanged();
    }

    // Sang ngày mới thì reset số lần xem về 0
    void ResetDayIfNeeded()
    {
        string today = DateTime.Now.ToString("yyyyMMdd");
        if (PlayerPrefs.GetString(DayKey, "") != today)
        {
            PlayerPrefs.SetString(DayKey, today);
            PlayerPrefs.SetInt(CountKey, 0);
        }
        watchedToday = PlayerPrefs.GetInt(CountKey, 0);
    }
}

// INTERFACE (mẫu Adapter): hai lớp bên dưới cài cùng các hàm Init, Load, Show
public interface IAdBackend
{
    string Name { get; }
    bool Ready { get; }
    void Init();
    void Load();
    void Show();
}

#if UNITY_ANDROID || UNITY_IOS
// Quảng cáo thật của Unity Ads; cài các listener để Unity báo khi khởi tạo xong, tải xong, xem xong
public class UnityAdsBackend : IAdBackend, IUnityAdsInitializationListener, IUnityAdsLoadListener, IUnityAdsShowListener
{
    readonly string gameId;
    readonly string placement;
    readonly bool test;
    readonly AdsManager owner;
    bool loaded;

    public UnityAdsBackend(string gameId, string placement, bool test, AdsManager owner)
    {
        this.gameId = gameId;
        this.placement = placement;
        this.test = test;
        this.owner = owner;
    }

    public string Name { get { return "Unity Ads " + (test ? "(test mode)" : "(live)"); } }
    public bool Ready { get { return loaded; } }

    public void Init()
    {
        if (Advertisement.isInitialized) Load();
        // Khởi tạo Unity Ads với Game ID, testMode = quảng cáo thử
        else Advertisement.Initialize(gameId, test, this);
    }

    public void Load()
    {
        loaded = false;
        // Tải trước quảng cáo Rewarded
        Advertisement.Load(placement, this);
    }

    public void Show()
    {
        loaded = false;
        // Hiện quảng cáo
        Advertisement.Show(placement, this);
    }

    public void OnInitializationComplete()
    {
        owner.Log("Unity Ads initialized");
        Load();
    }

    public void OnInitializationFailed(UnityAdsInitializationError error, string message)
    {
        owner.Log("init failed: " + error + " " + message);
    }

    public void OnUnityAdsAdLoaded(string placementId)
    {
        loaded = true;
        owner.Log("loaded " + placementId);
        owner.Changed();
    }

    public void OnUnityAdsFailedToLoad(string placementId, UnityAdsLoadError error, string message)
    {
        owner.Log("load failed: " + error + " " + message);
        owner.StartCoroutine(Retry());
    }

    IEnumerator Retry()
    {
        yield return new WaitForSecondsRealtime(10f);
        Load();
    }

    public void OnUnityAdsShowFailure(string placementId, UnityAdsShowError error, string message)
    {
        owner.Log("show failed: " + error + " " + message);
        owner.Finish(false);
    }

    public void OnUnityAdsShowStart(string placementId) { }

    public void OnUnityAdsShowClick(string placementId) { }

    // Unity báo quảng cáo đã đóng: COMPLETED là xem hết, được thưởng
    public void OnUnityAdsShowComplete(string placementId, UnityAdsShowCompletionState state)
    {
        owner.Finish(state == UnityAdsShowCompletionState.COMPLETED);
    }
}
#endif

// Quảng cáo mô phỏng cho PC / Editor: cùng luồng như quảng cáo thật
public class SimulatedAdBackend : IAdBackend
{
    readonly AdsManager owner;
    bool ready;

    public SimulatedAdBackend(AdsManager owner)
    {
        this.owner = owner;
    }

    public string Name { get { return "Simulated test ad (" + Application.platform + ")"; } }
    public bool Ready { get { return ready; } }

    public void Init()
    {
        owner.Log("simulated ads ready");
        Load();
    }

    public void Load()
    {
        ready = false;
        owner.StartCoroutine(FakeLoad());
    }

    IEnumerator FakeLoad()
    {
        yield return new WaitForSecondsRealtime(0.6f);
        ready = true;
        owner.Changed();
    }

    public void Show()
    {
        ready = false;
        SimulatedAdView.Open(owner.simulatedLength, owner.Finish);
    }
}

// Màn hình quảng cáo mô phỏng dựng bằng code (Canvas), gắn nhãn TEST MODE
public class SimulatedAdView : MonoBehaviour
{
    float length;
    float t;
    bool done;
    Action<bool> onClose;
    float oldTimeScale;
    bool oldPause;
    Image bar;
    TextMeshProUGUI counter;
    RectTransform art;
    GameObject closeBtn;
    GameObject skipBtn;
    TextMeshProUGUI rewardText;

    public static void Open(float length, Action<bool> onClose)
    {
        GameObject go = new GameObject("SimulatedAd", typeof(RectTransform));
        DontDestroyOnLoad(go);
        SimulatedAdView v = go.AddComponent<SimulatedAdView>();
        v.length = length;
        v.onClose = onClose;
        v.Build();
    }

    void Build()
    {
        oldTimeScale = Time.timeScale;
        oldPause = AudioListener.pause;
        // Dừng game và tắt tiếng trong lúc xem quảng cáo
        Time.timeScale = 0f;
        AudioListener.pause = true;

        Canvas c = gameObject.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 1000;
        CanvasScaler s = gameObject.AddComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920, 1080);
        s.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        Image bg = Box(transform, "Bg", new Color(0.02f, 0.02f, 0.05f, 0.97f));
        Fill(bg.rectTransform);

        Texture2D tex = Resources.Load<Texture2D>("ShopBanners/banner_heroes");
        GameObject ag = new GameObject("Creative", typeof(RectTransform), typeof(RawImage));
        ag.transform.SetParent(transform, false);
        RawImage ri = ag.GetComponent<RawImage>();
        ri.texture = tex;
        ri.color = tex != null ? Color.white : new Color(0.15f, 0.2f, 0.45f);
        art = (RectTransform)ag.transform;
        art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.58f);
        float w = 1500f;
        float h = tex != null ? w * tex.height / tex.width : 300f;
        art.sizeDelta = new Vector2(w, h);

        Text(transform, "ONLY CLIMB!  HEROES", 72, new Vector2(0.5f, 0.3f), new Vector2(1400f, 100f), new Color(1f, 0.75f, 0.2f));
        Text(transform, "8 legendary climbers are waiting in the shop", 34, new Vector2(0.5f, 0.23f), new Vector2(1400f, 60f), new Color(0.75f, 0.85f, 1f));

        Image tag = Box(transform, "Tag", new Color(1f, 0.8f, 0.1f));
        Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(250f, 54f), new Vector2(0f, 1f));
        TextMeshProUGUI tt = Text(tag.transform, "AD  |  TEST MODE", 26, new Vector2(0.5f, 0.5f), new Vector2(250f, 54f), Color.black);
        tt.fontStyle = FontStyles.Bold;

        Image pill = Box(transform, "Counter", new Color(0f, 0f, 0f, 0.6f));
        Place(pill.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(330f, 60f), new Vector2(1f, 1f));
        counter = Text(pill.transform, "", 28, new Vector2(0.5f, 0.5f), new Vector2(330f, 60f), Color.white);

        Image track = Box(transform, "Track", new Color(1f, 1f, 1f, 0.18f));
        Place(track.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1700f, 10f), new Vector2(0.5f, 0.5f));
        bar = Box(track.transform, "Bar", new Color(1f, 0.75f, 0.2f));
        bar.rectTransform.anchorMin = Vector2.zero;
        bar.rectTransform.anchorMax = new Vector2(0f, 1f);
        bar.rectTransform.pivot = new Vector2(0f, 0.5f);
        bar.rectTransform.offsetMin = bar.rectTransform.offsetMax = Vector2.zero;

        skipBtn = ButtonBox("SKIP (NO REWARD)", new Color(0.25f, 0.25f, 0.3f), new Vector2(0f, 0f), new Vector2(40f, 100f), new Vector2(340f, 64f), () => Close(false));
        skipBtn.SetActive(false);
        closeBtn = ButtonBox("CLAIM REWARD", new Color(0.2f, 0.7f, 0.25f), new Vector2(0.5f, 0.12f), Vector2.zero, new Vector2(480f, 96f), () => Close(true));
        closeBtn.SetActive(false);

        rewardText = Text(transform, "", 40, new Vector2(0.5f, 0.17f), new Vector2(1200f, 60f), new Color(0.5f, 1f, 0.5f));
    }

    void Update()
    {
        if (done) return;
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / length);
        bar.rectTransform.anchorMax = new Vector2(k, 1f);
        art.localScale = Vector3.one * (1f + 0.06f * k);
        int left = Mathf.CeilToInt(length - t);
        counter.text = left > 0 ? "Reward in " + left + "s" : "Reward ready";
        // Sau 2 giây mới cho bấm bỏ qua (bỏ qua thì không có thưởng)
        if (t > 2f && !skipBtn.activeSelf) skipBtn.SetActive(true);
        if (k >= 1f)
        {
            done = true;
            skipBtn.SetActive(false);
            closeBtn.SetActive(true);
            rewardText.text = "Thanks for watching!";
        }
    }

    // Đóng quảng cáo: trả lại timeScale và âm thanh như trước
    void Close(bool completed)
    {
        Time.timeScale = oldTimeScale;
        AudioListener.pause = oldPause;
        Destroy(gameObject);
        if (onClose != null) onClose(completed && done);
    }

    GameObject ButtonBox(string label, Color color, Vector2 anchor, Vector2 pos, Vector2 size, Action click)
    {
        Image im = Box(transform, "Btn", color);
        Place(im.rectTransform, anchor, pos, size, anchor == new Vector2(0f, 0f) ? Vector2.zero : new Vector2(0.5f, 0.5f));
        im.raycastTarget = true;
        Button b = im.gameObject.AddComponent<Button>();
        b.onClick.AddListener(() => click());
        TextMeshProUGUI t2 = Text(im.transform, label, size.y * 0.42f, new Vector2(0.5f, 0.5f), size, Color.white);
        t2.fontStyle = FontStyles.Bold;
        return im.gameObject;
    }

    static Image Box(Transform parent, string name, Color c)
    {
        GameObject g = new GameObject(name, typeof(RectTransform), typeof(Image));
        g.transform.SetParent(parent, false);
        Image im = g.GetComponent<Image>();
        im.color = c;
        im.raycastTarget = name == "Bg";
        return im;
    }

    static TextMeshProUGUI Text(Transform parent, string s, float size, Vector2 anchor, Vector2 box, Color c)
    {
        GameObject g = new GameObject("Text", typeof(RectTransform));
        g.transform.SetParent(parent, false);
        TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
        t.text = s;
        t.fontSize = size;
        t.color = c;
        t.alignment = TextAlignmentOptions.Center;
        t.enableWordWrapping = false;
        t.raycastTarget = false;
        Place(t.rectTransform, anchor, Vector2.zero, box, new Vector2(0.5f, 0.5f));
        return t;
    }

    static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    static void Fill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
