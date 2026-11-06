using UnityEngine;
using System;
using System.Collections;
using GoogleMobileAds.Api;

public class GoogleAdsManager : MonoBehaviour
{
    public static GoogleAdsManager Instance { get; private set; }

    [Header("General")]
    public bool useTestAds = true;
    public bool useAdaptiveBanner = true;

    [Header("Android AdMob Banners (Dual ID Rotation)")]
    [SerializeField] private string androidBannerId1               = "ca-app-pub-4650825417220512/9684142885";
    [SerializeField] private string androidBannerId2               = "ca-app-pub-4650825417220512/8810964121";

    [Header("Android Interstitial & Rewarded")]
    [SerializeField] private string androidInterstitialId         = "ca-app-pub-4650825417220512/3269508852";
    [SerializeField] private string androidInterstitialIdRewarded = "ca-app-pub-4650825417220512/1684964448";

    [Header("Android Rewarded Placements")]
    [Tooltip("Placement 1 (e.g. Spin Wheel)")]
    [SerializeField] private string androidRewardedId1 = "ca-app-pub-4650825417220512/8371061210";
    [Tooltip("Placement 2 (e.g. Daily Missions)")]
    [SerializeField] private string androidRewardedId2 = "ca-app-pub-4650825417220512/6610739402";
    [Tooltip("Placement 3 (e.g. Store / Free Coins)")]
    [SerializeField] private string androidRewardedId3 = "ca-app-pub-4650825417220512/6610739402";

    [Header("iOS AdMob Banners (Dual ID Rotation)")]
    [SerializeField] private string iosBannerId1               = "ca-app-pub-4650825417220512/3403635911";
    [SerializeField] private string iosBannerId2               = "ca-app-pub-4650825417220512/3403635911";

    [Header("iOS Interstitial & Rewarded")]
    [SerializeField] private string iosInterstitialId         = "ca-app-pub-4650825417220512/9777472578";
    [SerializeField] private string iosInterstitialIdRewarded = "ca-app-pub-4650825417220512/4183995429";

    [Header("iOS Rewarded Placements")]
    [SerializeField] private string iosRewardedId1 = "ca-app-pub-4650825417220512/9652531259";
    [SerializeField] private string iosRewardedId2 = "ca-app-pub-4650825417220512/9652531259";
    [SerializeField] private string iosRewardedId3 = "ca-app-pub-4650825417220512/9652531259";

    [Header("Behaviour")]
    private float interstitialCooldown = 30f;
    [SerializeField] private float maxRetryDelaySeconds = 64f;
    [Tooltip("Time in seconds before rotating between Banner ID 1 and Banner ID 2 for max fill & eCPM.")]
    [SerializeField] private float bannerRotationIntervalSeconds = 45f;

    // Ad objects
    private BannerView     bannerView;
    private InterstitialAd interstitialAd;
    private InterstitialAd interstitialAdRewarded; // Dedicated Interstitial for Rewarded Fallback

    // 3 Rewarded Ad instances (Placement 1, Placement 2, Placement 3)
    private RewardedAd[] rewardedAds       = new RewardedAd[3];
    private bool[]       isRewardedLoaded  = new bool[3];
    private bool[]       rewardedLoading   = new bool[3];
    private int[]        rewardedRetryCount = new int[3];

    private bool isBannerVisible                = false;
    private bool isInterstitialLoaded           = false;
    private bool interstitialLoading            = false;
    private bool isInterstitialRewardedLoaded   = false;
    private bool interstitialRewardedLoading    = false;
    private bool interstitialIsRewardedFallback = false;
    private bool earnedRewardThisShow           = false;
    private bool skipRewardFlag                 = false;

    private float lastInterstitialTime          = -9999f;
    private int   bannerRetryCount              = 0;
    private int   interstitialRetryCount        = 0;
    private int   interstitialRewardedRetryCount = 0;

    // Dual Banner Rotation state
    private int currentBannerIndex = 0; // 0 for Banner ID 1, 1 for Banner ID 2
    private Coroutine bannerRotationCoroutine;

    private Action<bool> pendingRewardCallback;
    private bool isDestroyed = false;
    private bool _appQuitting = false;

    // ── Main-thread dispatch queue ──────────────────────────────────────────
    // Ad SDK callbacks can arrive on non-Unity threads. Marshalling all Unity
    // API calls (StartCoroutine, etc.) through this queue prevents SIGSEGV.
    private readonly System.Collections.Generic.Queue<Action> _mainThreadActions
        = new System.Collections.Generic.Queue<Action>();

    private void RunOnMainThread(Action action)
    {
        if (isDestroyed || _appQuitting || action == null) return;
        lock (_mainThreadActions)
            _mainThreadActions.Enqueue(action);
    }

    private void Update()
    {
        if (_mainThreadActions.Count == 0) return;
        lock (_mainThreadActions)
        {
            while (_mainThreadActions.Count > 0)
            {
                var action = _mainThreadActions.Dequeue();
                if (!isDestroyed && !_appQuitting)
                    action?.Invoke();
            }
        }
    }

    private string BANNER_ID_1;
    private string BANNER_ID_2;
    private string INTERSTITIAL_ID;
    private string INTERSTITIAL_ID_REWARDED;
    private string[] REWARDED_IDS = new string[3];

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        ResolvePlatformIds();
    }

    private void ResolvePlatformIds()
    {
#if UNITY_ANDROID
        BANNER_ID_1              = useTestAds ? "ca-app-pub-3940256099942544/6300978111" : androidBannerId1;
        BANNER_ID_2              = useTestAds ? "ca-app-pub-3940256099942544/6300978111" : (string.IsNullOrEmpty(androidBannerId2) ? androidBannerId1 : androidBannerId2);
        INTERSTITIAL_ID          = useTestAds ? "ca-app-pub-3940256099942544/1033173712" : androidInterstitialId;
        INTERSTITIAL_ID_REWARDED = useTestAds ? "ca-app-pub-3940256099942544/1033173712" : (string.IsNullOrEmpty(androidInterstitialIdRewarded) ? androidInterstitialId : androidInterstitialIdRewarded);

        REWARDED_IDS[0] = useTestAds ? "ca-app-pub-3940256099942544/5224354917" : androidRewardedId1;
        REWARDED_IDS[1] = useTestAds ? "ca-app-pub-3940256099942544/5224354917" : (string.IsNullOrEmpty(androidRewardedId2) ? androidRewardedId1 : androidRewardedId2);
        REWARDED_IDS[2] = useTestAds ? "ca-app-pub-3940256099942544/5224354917" : (string.IsNullOrEmpty(androidRewardedId3) ? androidRewardedId1 : androidRewardedId3);
#elif UNITY_IOS
        BANNER_ID_1              = useTestAds ? "ca-app-pub-3940256099942544/2934735716" : (string.IsNullOrEmpty(iosBannerId1) ? "ca-app-pub-4650825417220512/3403635911" : iosBannerId1);
        BANNER_ID_2              = useTestAds ? "ca-app-pub-3940256099942544/2934735716" : (string.IsNullOrEmpty(iosBannerId2) ? BANNER_ID_1 : iosBannerId2);
        INTERSTITIAL_ID          = useTestAds ? "ca-app-pub-3940256099942544/4411468910" : (string.IsNullOrEmpty(iosInterstitialId) ? "ca-app-pub-4650825417220512/9777472578" : iosInterstitialId);
        INTERSTITIAL_ID_REWARDED = useTestAds ? "ca-app-pub-3940256099942544/4411468910" : (string.IsNullOrEmpty(iosInterstitialIdRewarded) ? "ca-app-pub-4650825417220512/4183995429" : iosInterstitialIdRewarded);

        REWARDED_IDS[0] = useTestAds ? "ca-app-pub-3940256099942544/1712485313" : (string.IsNullOrEmpty(iosRewardedId1) ? "ca-app-pub-4650825417220512/9652531259" : iosRewardedId1);
        REWARDED_IDS[1] = useTestAds ? "ca-app-pub-3940256099942544/1712485313" : (string.IsNullOrEmpty(iosRewardedId2) ? REWARDED_IDS[0] : iosRewardedId2);
        REWARDED_IDS[2] = useTestAds ? "ca-app-pub-3940256099942544/1712485313" : (string.IsNullOrEmpty(iosRewardedId3) ? REWARDED_IDS[0] : iosRewardedId3);
#else
        BANNER_ID_1              = androidBannerId1;
        BANNER_ID_2              = string.IsNullOrEmpty(androidBannerId2) ? androidBannerId1 : androidBannerId2;
        INTERSTITIAL_ID          = androidInterstitialId;
        INTERSTITIAL_ID_REWARDED = string.IsNullOrEmpty(androidInterstitialIdRewarded) ? androidInterstitialId : androidInterstitialIdRewarded;

        REWARDED_IDS[0] = androidRewardedId1;
        REWARDED_IDS[1] = string.IsNullOrEmpty(androidRewardedId2) ? androidRewardedId1 : androidRewardedId2;
        REWARDED_IDS[2] = string.IsNullOrEmpty(androidRewardedId3) ? androidRewardedId1 : androidRewardedId3;
#endif
    }

    private void OnApplicationQuit()
    {
        _appQuitting = true;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            // Stop all retry coroutines immediately when app is backgrounded.
            // The ad SDK may still call back later, but RunOnMainThread will
            // guard against executing anything on resume.
            StopAllCoroutines();
            bannerRotationCoroutine = null;
            Debug.Log("[Ads] App paused – retry coroutines stopped.");
        }
    }

    private void Start()
    {
        MobileAds.Initialize(initStatus =>
        {
            Debug.Log("[Ads] AdMob initialized.");
            RunOnMainThread(() => StartCoroutine(DelayedAdLoad()));
        });
    }

    private IEnumerator DelayedAdLoad()
    {
        yield return new WaitForSeconds(0.5f);
        LoadBannerAd();
        ShowBanner();

        LoadInterstitialAd();
        LoadInterstitialRewardedAd();

        // Load all 3 rewarded ad placements
        LoadRewardedAdPlacement(0);
        LoadRewardedAdPlacement(1);
        LoadRewardedAdPlacement(2);
    }

    private bool IsNoAds() => PlayerPrefs.GetInt("NO_ADS", 0) == 1;

    #region BANNER (DUAL ID ROTATION & FALLBACK)

    private string GetActiveBannerId()
    {
        return currentBannerIndex == 0 ? BANNER_ID_1 : BANNER_ID_2;
    }

    private void CreateBannerIfNeeded()
    {
        if (bannerView != null) return;

        AdSize size = useAdaptiveBanner
            ? AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth)
            : AdSize.Banner;

        string activeUnitId = GetActiveBannerId();
        Debug.Log($"[Ads] Creating BannerView with Unit ID #{currentBannerIndex + 1}: {activeUnitId}");
        bannerView = new BannerView(activeUnitId, size, AdPosition.Bottom);

        bannerView.OnBannerAdLoaded += () =>
        {
            if (isDestroyed || this == null) return;
            bannerRetryCount = 0;
            if (isBannerVisible) bannerView?.Show();
            Debug.Log($"[Ads] Banner #{currentBannerIndex + 1} loaded successfully.");

            // Analytics
            if (GameAnalyticsManager.Instance != null)
                GameAnalyticsManager.Instance.TrackAdEvent("banner", "loaded");

            // Schedule next banner rotation
            StartBannerRotationTimer();
        };

        bannerView.OnBannerAdLoadFailed += (LoadAdError error) =>
        {
            if (isDestroyed || this == null) return;
            bannerRetryCount++;
            Debug.LogWarning($"[Ads] Banner #{currentBannerIndex + 1} load failed ({bannerRetryCount}): {error}");

            // Analytics
            if (GameAnalyticsManager.Instance != null)
                GameAnalyticsManager.Instance.TrackAdEvent("banner", "failed");

            // Immediately switch to the secondary banner unit ID as fallback
            currentBannerIndex = 1 - currentBannerIndex;
            Debug.Log($"[Ads] Falling back to Banner Unit ID #{currentBannerIndex + 1} ({GetActiveBannerId()})");

            float delay = Mathf.Min(Mathf.Pow(2f, bannerRetryCount), maxRetryDelaySeconds);
            RunOnMainThread(() => StartCoroutine(RetryBannerLoad(delay)));
        };
    }

    public void LoadBannerAd()
    {
        if (IsNoAds()) return;
        bannerView?.Destroy();
        bannerView = null;

        CreateBannerIfNeeded();
        bannerView?.LoadAd(new AdRequest());
    }

    public void ShowBanner()
    {
        if (IsNoAds()) return;
        if (bannerView == null) LoadBannerAd();
        bannerView?.Show();
        isBannerVisible = true;
    }

    public void HideBanner()
    {
        if (bannerView != null) bannerView.Hide();
        isBannerVisible = false;
        StopBannerRotationTimer();
    }

    private void StartBannerRotationTimer()
    {
        StopBannerRotationTimer();
        if (gameObject.activeInHierarchy && isBannerVisible)
        {
            bannerRotationCoroutine = StartCoroutine(RotateBannerAfterDelay());
        }
    }

    private void StopBannerRotationTimer()
    {
        if (bannerRotationCoroutine != null)
        {
            StopCoroutine(bannerRotationCoroutine);
            bannerRotationCoroutine = null;
        }
    }

    private IEnumerator RotateBannerAfterDelay()
    {
        yield return new WaitForSeconds(bannerRotationIntervalSeconds);
        if (isBannerVisible && !IsNoAds())
        {
            // Toggle between Banner ID 1 and Banner ID 2
            currentBannerIndex = 1 - currentBannerIndex;
            Debug.Log($"[Ads] Rotating to Banner Unit ID #{currentBannerIndex + 1} for fresh ad content.");
            LoadBannerAd();
        }
    }

    private IEnumerator RetryBannerLoad(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (!isDestroyed && !_appQuitting) LoadBannerAd();
    }
    #endregion

    #region INTERSTITIAL & INTERSTITIAL REWARDED
    public void LoadInterstitialAd()
    {
        if (interstitialLoading) return;
        if (isInterstitialLoaded && interstitialAd != null && interstitialAd.CanShowAd()) return;

        interstitialLoading = true;
        interstitialAd?.Destroy();
        interstitialAd   = null;
        isInterstitialLoaded = false;

        InterstitialAd.Load(INTERSTITIAL_ID, new AdRequest(), (ad, error) =>
        {
            interstitialLoading = false;
            if (isDestroyed || this == null) return;

            if (error != null || ad == null)
            {
                Debug.LogWarning($"[Ads] Interstitial load failed: {error}");

                // Analytics
                if (GameAnalyticsManager.Instance != null)
                {
                    GameAnalyticsManager.Instance.TrackAdEvent("interstitial", "failed");
                    GameAnalyticsManager.Instance.TrackError("ad_failure", $"Interstitial load: {error}");
                }
                interstitialRetryCount++;
                float delay = Mathf.Min(Mathf.Pow(2f, interstitialRetryCount), maxRetryDelaySeconds);
                RunOnMainThread(() => StartCoroutine(RetryInterstitialLoad(delay)));
                return;
            }

            interstitialRetryCount = 0;
            interstitialAd         = ad;
            isInterstitialLoaded   = true;
            Debug.Log("[Ads] Interstitial loaded.");

            // Analytics
            if (GameAnalyticsManager.Instance != null)
                GameAnalyticsManager.Instance.TrackAdEvent("interstitial", "loaded");

            ad.OnAdFullScreenContentClosed += () =>
            {
                if (isDestroyed || this == null) return;
                isInterstitialLoaded = false;
                LoadInterstitialAd();

                if (interstitialIsRewardedFallback)
                {
                    interstitialIsRewardedFallback = false;
                    FireRewardCallback(true);
                }
            };

            ad.OnAdFullScreenContentFailed += (AdError iError) =>
            {
                if (isDestroyed || this == null) return;
                Debug.LogWarning($"[Ads] Interstitial show failed: {iError}");
                isInterstitialLoaded = false;
                LoadInterstitialAd();

                if (interstitialIsRewardedFallback)
                {
                    interstitialIsRewardedFallback = false;
                    ShowNoAdsAvailablePopup();
                    FireRewardCallback(false);
                }
            };
        });
    }

    private IEnumerator RetryInterstitialLoad(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (!isDestroyed && !_appQuitting) LoadInterstitialAd();
    }

    public void LoadInterstitialRewardedAd()
    {
        if (interstitialRewardedLoading) return;
        if (isInterstitialRewardedLoaded && interstitialAdRewarded != null && interstitialAdRewarded.CanShowAd()) return;

        interstitialRewardedLoading = true;
        interstitialAdRewarded?.Destroy();
        interstitialAdRewarded = null;
        isInterstitialRewardedLoaded = false;

        Debug.Log("[Ads] Loading Dedicated Interstitial Rewarded Ad…");
        InterstitialAd.Load(INTERSTITIAL_ID_REWARDED, new AdRequest(), (ad, error) =>
        {
            interstitialRewardedLoading = false;
            if (isDestroyed || this == null) return;

            if (error != null || ad == null)
            {
                Debug.LogWarning($"[Ads] Dedicated Interstitial Rewarded load failed: {error}");
                interstitialRewardedRetryCount++;
                float delay = Mathf.Min(Mathf.Pow(2f, interstitialRewardedRetryCount), maxRetryDelaySeconds);
                RunOnMainThread(() => StartCoroutine(RetryInterstitialRewardedLoad(delay)));
                return;
            }

            interstitialRewardedRetryCount = 0;
            interstitialAdRewarded        = ad;
            isInterstitialRewardedLoaded  = true;
            Debug.Log("[Ads] Dedicated Interstitial Rewarded Ad loaded.");

            ad.OnAdFullScreenContentClosed += () =>
            {
                if (isDestroyed || this == null) return;
                isInterstitialRewardedLoaded = false;
                LoadInterstitialRewardedAd();

                if (interstitialIsRewardedFallback)
                {
                    interstitialIsRewardedFallback = false;
                    FireRewardCallback(true);
                }
            };

            ad.OnAdFullScreenContentFailed += (AdError iError) =>
            {
                if (isDestroyed || this == null) return;
                Debug.LogWarning($"[Ads] Dedicated Interstitial Rewarded show failed: {iError}");
                isInterstitialRewardedLoaded = false;
                LoadInterstitialRewardedAd();

                // Try normal interstitial fallback if dedicated interstitial rewarded fails
                if (!TryShowInterstitialAsFallback())
                {
                    ShowNoAdsAvailablePopup();
                    FireRewardCallback(false);
                }
            };
        });
    }

    private IEnumerator RetryInterstitialRewardedLoad(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (!isDestroyed && !_appQuitting) LoadInterstitialRewardedAd();
    }

    public void ShowInterstitial()
    {
        if (IsNoAds()) return;

        float elapsed = Time.time - lastInterstitialTime;
        if (elapsed < interstitialCooldown)
        {
            Debug.Log($"[Ads] Interstitial cooldown ({interstitialCooldown - elapsed:F0}s left).");
            return;
        }

        if (isInterstitialLoaded && interstitialAd != null && interstitialAd.CanShowAd())
        {
            // Analytics
            if (GameAnalyticsManager.Instance != null)
                GameAnalyticsManager.Instance.TrackAdEvent("interstitial", "shown");

            interstitialAd.Show();
            lastInterstitialTime = Time.time;
            return;
        }

        Debug.Log("[Ads] No interstitial available.");
    }

    private bool TryShowInterstitialRewardedAsFallback()
    {
        if (!isInterstitialRewardedLoaded || interstitialAdRewarded == null || !interstitialAdRewarded.CanShowAd())
            return false;

        interstitialIsRewardedFallback = true;
        interstitialAdRewarded.Show();
        lastInterstitialTime = Time.time;
        Debug.Log("[Ads] Showing Dedicated Interstitial Rewarded ad as fallback.");
        return true;
    }

    private bool TryShowInterstitialAsFallback()
    {
        if (!isInterstitialLoaded || interstitialAd == null || !interstitialAd.CanShowAd())
            return false;

        interstitialIsRewardedFallback = true;
        interstitialAd.Show();
        lastInterstitialTime = Time.time;
        Debug.Log("[Ads] Showing Interstitial as fallback.");
        return true;
    }
    #endregion

    #region REWARDED (3 PLACEMENTS)

    public void LoadRewardedAd(bool isLongAd = false) => LoadRewardedAdPlacement(0);

    public void LoadRewardedAdPlacement(int index)
    {
        if (index < 0 || index >= 3) return;
        if (rewardedLoading[index]) return;
        if (isRewardedLoaded[index] && rewardedAds[index] != null && rewardedAds[index].CanShowAd()) return;

        rewardedLoading[index] = true;
        rewardedAds[index]?.Destroy();
        rewardedAds[index]     = null;
        isRewardedLoaded[index] = false;

        string unitId = REWARDED_IDS[index];
        int placementNum = index + 1;
        Debug.Log($"[Ads] Loading Rewarded Placement #{placementNum} ({unitId})…");

        RewardedAd.Load(unitId, new AdRequest(), (ad, error) =>
        {
            rewardedLoading[index] = false;
            if (isDestroyed || this == null) return;

            if (error != null || ad == null)
            {
                Debug.LogWarning($"[Ads] Rewarded Placement #{placementNum} load failed: {error}");

                // Analytics
                if (GameAnalyticsManager.Instance != null)
                {
                    GameAnalyticsManager.Instance.TrackAdEvent("rewarded", "failed", $"placement_{placementNum}");
                    GameAnalyticsManager.Instance.TrackError("ad_failure", $"Rewarded Placement #{placementNum}: {error}");
                }
                rewardedRetryCount[index]++;
                float delay = Mathf.Min(Mathf.Pow(2f, rewardedRetryCount[index]), maxRetryDelaySeconds);
                RunOnMainThread(() => StartCoroutine(RetryRewardedLoadPlacement(index, delay)));
                return;
            }

            rewardedRetryCount[index] = 0;
            rewardedAds[index]        = ad;
            isRewardedLoaded[index]   = true;
            Debug.Log($"[Ads] Rewarded Placement #{placementNum} loaded.");

            // Analytics
            if (GameAnalyticsManager.Instance != null)
                GameAnalyticsManager.Instance.TrackAdEvent("rewarded", "loaded", $"placement_{placementNum}");

            ad.OnAdFullScreenContentClosed += () =>
            {
                if (isDestroyed || this == null) return;
                bool didEarn = earnedRewardThisShow;
                earnedRewardThisShow = false;
                isRewardedLoaded[index] = false;
                FireRewardCallback(didEarn);
                LoadRewardedAdPlacement(index);
            };

            ad.OnAdFullScreenContentFailed += (AdError iError) =>
            {
                if (isDestroyed || this == null) return;
                Debug.LogWarning($"[Ads] Rewarded Placement #{placementNum} show failed: {iError}");
                earnedRewardThisShow = false;
                isRewardedLoaded[index] = false;
                LoadRewardedAdPlacement(index);

                // Try Dedicated Interstitial Rewarded fallback first, then general Interstitial
                if (!TryShowInterstitialRewardedAsFallback() && !TryShowInterstitialAsFallback())
                {
                    ShowNoAdsAvailablePopup();
                    FireRewardCallback(false);
                }
            };
        });
    }

    private IEnumerator RetryRewardedLoadPlacement(int index, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (!isDestroyed && !_appQuitting) LoadRewardedAdPlacement(index);
    }

    // Default call -> Placement 1
    public void ShowRewardedAd(Action<bool> onComplete, bool skipReward = false)
    {
        ShowRewardedAdPlacement(1, onComplete, skipReward);
    }

    // Specific placement functions:
    public void ShowRewardedAd1(Action<bool> onComplete, bool skipReward = false) => ShowRewardedAdPlacement(1, onComplete, skipReward);
    public void ShowRewardedAd2(Action<bool> onComplete, bool skipReward = false) => ShowRewardedAdPlacement(2, onComplete, skipReward);
    public void ShowRewardedAd3(Action<bool> onComplete, bool skipReward = false) => ShowRewardedAdPlacement(3, onComplete, skipReward);

    /// <summary>
    /// Shows rewarded ad for placement 1, 2, or 3.
    /// Fallback chain: Primary Rewarded Ad -> Dedicated Interstitial Rewarded Ad -> General Interstitial Ad.
    /// </summary>
    public void ShowRewardedAdPlacement(int placementNum, Action<bool> onComplete, bool skipReward = false)
    {
        if (IsNoAds()) { onComplete?.Invoke(false); return; }

        int index = Mathf.Clamp(placementNum - 1, 0, 2);

        pendingRewardCallback = onComplete;
        skipRewardFlag        = skipReward;
        earnedRewardThisShow  = false;

        // 1. Try Primary Rewarded Ad for this placement
        if (isRewardedLoaded[index] && rewardedAds[index] != null && rewardedAds[index].CanShowAd())
        {
            Debug.Log($"[Ads] Showing Rewarded Placement #{placementNum}.");

            // Analytics
            if (GameAnalyticsManager.Instance != null)
                GameAnalyticsManager.Instance.TrackAdEvent("rewarded", "shown", $"placement_{placementNum}");

            rewardedAds[index].Show(reward => { earnedRewardThisShow = true; });
            return;
        }

        // 2. Fallback to Dedicated Interstitial Rewarded Ad
        Debug.Log($"[Ads] Rewarded Placement #{placementNum} not ready – trying Dedicated Interstitial Rewarded fallback.");
        if (TryShowInterstitialRewardedAsFallback()) return;

        // 3. Fallback to General Interstitial Ad
        Debug.Log($"[Ads] Dedicated Interstitial Rewarded not ready – trying General Interstitial fallback.");
        if (TryShowInterstitialAsFallback()) return;

        // 4. No ads available
        Debug.Log("[Ads] No ads available.");

        // Analytics
        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackAdEvent("rewarded", "no_ads_available", $"placement_{placementNum}");

        ShowNoAdsAvailablePopup();
        onComplete?.Invoke(false);
        pendingRewardCallback = null;
    }

    private void FireRewardCallback(bool earned)
    {
        if (pendingRewardCallback == null) return;
        bool result = earned && !skipRewardFlag;
        var cb = pendingRewardCallback;
        pendingRewardCallback = null;
        skipRewardFlag        = false;

        // Analytics: Track reward completion
        if (GameAnalyticsManager.Instance != null)
            GameAnalyticsManager.Instance.TrackAdEvent("rewarded", result ? "completed" : "not_completed");

        // The caller (a button/panel MonoBehaviour) may have been destroyed while the
        // ad was on screen (e.g. user backed out mid-ad). Invoking into a destroyed
        // Unity object throws MissingReferenceException, so skip it in that case.
        if (cb.Target is UnityEngine.Object unityTarget && unityTarget == null)
        {
            Debug.LogWarning("[Ads] Reward callback target was destroyed; skipping invoke.");
            return;
        }

        cb.Invoke(result);
    }

    private void ShowNoAdsAvailablePopup()
    {
        SpinWheelManager spin = FindObjectOfType<SpinWheelManager>();
        if (spin != null) { spin.ShowStatus("No ads available right now!"); return; }

        RewardAdButtonManager rewardBtn = FindObjectOfType<RewardAdButtonManager>();
        if (rewardBtn != null) { rewardBtn.ShowStatus("No ads available right now!"); return; }
    }
    #endregion

    #region PUBLIC HELPERS
    public void ShowInterstitialFromButton() => ShowInterstitial();
    public void ShowRewardedFromButton()     => ShowRewardedAd1(success => Debug.Log("[Ads] Rewarded 1: " + success));
    public void ShowRewarded1FromButton()    => ShowRewardedAd1(success => Debug.Log("[Ads] Rewarded 1: " + success));
    public void ShowRewarded2FromButton()    => ShowRewardedAd2(success => Debug.Log("[Ads] Rewarded 2: " + success));
    public void ShowRewarded3FromButton()    => ShowRewardedAd3(success => Debug.Log("[Ads] Rewarded 3: " + success));
    public void ShowBannerFromUI()           => ShowBanner();
    public void HideBannerFromUI()           => HideBanner();

    /// <summary>
    /// Returns true if any rewarded ad (primary rewarded, dedicated interstitial rewarded,
    /// or general interstitial fallback) is loaded and ready to show for the given placement (1-3).
    /// </summary>
    public bool IsRewardedAdAvailable(int placementNum = 1)
    {
        if (IsNoAds()) return false;

        int index = Mathf.Clamp(placementNum - 1, 0, 2);

        // Primary rewarded ad for this placement
        if (isRewardedLoaded[index] && rewardedAds[index] != null && rewardedAds[index].CanShowAd())
            return true;

        // Dedicated interstitial rewarded fallback
        if (isInterstitialRewardedLoaded && interstitialAdRewarded != null && interstitialAdRewarded.CanShowAd())
            return true;

        // General interstitial fallback
        if (isInterstitialLoaded && interstitialAd != null && interstitialAd.CanShowAd())
            return true;

        return false;
    }
    #endregion

    private void OnDestroy()
    {
        isDestroyed = true;
        Instance = null;

        // Clear pending callback FIRST to prevent FireRewardCallback invoking
        // into a scene object that may already be destroyed.
        pendingRewardCallback = null;

        // Drain the main-thread queue so no stale actions run after destroy.
        lock (_mainThreadActions)
            _mainThreadActions.Clear();

        // Stop all retry coroutines
        StopAllCoroutines();
        bannerRotationCoroutine = null;

        try { bannerView?.Destroy(); } catch { }
        try { interstitialAd?.Destroy(); } catch { }
        try { interstitialAdRewarded?.Destroy(); } catch { }
        for (int i = 0; i < 3; i++)
        {
            try { rewardedAds[i]?.Destroy(); } catch { }
        }

        bannerView = null;
        interstitialAd = null;
        interstitialAdRewarded = null;
        for (int i = 0; i < 3; i++) rewardedAds[i] = null;
    }
}
