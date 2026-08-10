using System.Collections;
using UnityEngine;
using Unity.Services.Core;

/// <summary>
/// Entry point for the update check flow.
/// Place this on a persistent GameObject in the first scene.
/// Works alongside UGSManager — both safely check UnityServices.State before initializing.
/// </summary>
public class Bootstrap : MonoBehaviour
{
    [Header("Required Managers")]
    public RemoteConfigManager remoteConfigManager;
    public UpdateManager updateManager;

    [Header("Settings")]
    [Tooltip("Max seconds to wait for Remote Config before falling back to defaults.")]
    public float fetchTimeout = 8f;

    private IEnumerator Start()
    {
        yield return null; // Let all Awake()s finish

        // Wait for Unity Services to be ready (UGSManager or GameAnalyticsManager may have started this)
        float elapsed = 0f;
        while (UnityServices.State != ServicesInitializationState.Initialized && elapsed < fetchTimeout)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        // Fetch Remote Config
        bool configReady = false;
        RemoteConfigManager.OnConfigReady += () => configReady = true;

        _ = remoteConfigManager.Initialize(); // fire and forget — callback sets configReady

        elapsed = 0f;
        while (!configReady && elapsed < fetchTimeout)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (!configReady)
            Debug.LogWarning("[Bootstrap] Remote Config timed out — using defaults.");

        updateManager.Initialize();
    }
}
