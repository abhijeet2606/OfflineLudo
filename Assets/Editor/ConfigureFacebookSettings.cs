#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Facebook.Unity.Settings;

[InitializeOnLoad]
public static class ConfigureFacebookSettings
{
    private const string AppId = "1125352943193643";
    private const string ClientToken = "cf5b6aba6245d1093cc944b887a98189";
    private const string AppLabel = "Offline Ludo";

    static ConfigureFacebookSettings()
    {
        EditorApplication.delayCall += ApplySettings;
    }

    [MenuItem("Facebook/Configure App ID & Token")]
    public static void ApplySettings()
    {
        try
        {
            var settings = FacebookSettings.Instance;
            if (settings == null)
            {
                Debug.LogWarning("[Meta/FB] FacebookSettings.Instance could not be created.");
                return;
            }

            FacebookSettings.AppLabels = new List<string> { AppLabel };
            FacebookSettings.AppIds = new List<string> { AppId };
            FacebookSettings.ClientTokens = new List<string> { ClientToken };
            FacebookSettings.SelectedAppIndex = 0;
            FacebookSettings.AutoLogAppEventsEnabled = true;
            FacebookSettings.AdvertiserIDCollectionEnabled = true;
            FacebookSettings.Cookie = true;

            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            // Ensure AndroidManifest has Facebook components
            try
            {
                var manifestModType = System.Type.GetType("Facebook.Unity.Editor.ManifestMod, Facebook.Unity.Editor");
                if (manifestModType != null)
                {
                    var generateMethod = manifestModType.GetMethod("GenerateManifest", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    generateMethod?.Invoke(null, null);
                }
            }
            catch { }

            Debug.Log($"[Meta/FB] Configured Facebook App ID ({AppId}) and Client Token successfully.");
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[Meta/FB] Could not configure settings automatically: " + ex.Message);
        }
    }
}
#endif
