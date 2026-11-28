using TowerMergeTD.API;
using TowerMergeTD.GameRoot;
using UnityEngine;
using UnityEngine.Advertisements;

public class UnityADInitializer : IAPIEnvironmentService, IUnityAdsLoadListener, IUnityAdsInitializationListener
{
    private const string GAME_ID_GOOGLE_PLAY = "6179397";
    private const string REWARDED_AD_ID = "Rewarded_Android";
    
    public bool IsReady { get; private set; }

    public UnityADInitializer()
    {
        IsReady = true;
    }
    
    public void GameLoadingAndReady()
    {
        bool isTestMode = Resources.Load<ProjectConfig>("ProjectConfig").IsDevelopmentSettings;
        Advertisement.Initialize(GAME_ID_GOOGLE_PLAY, isTestMode, this);
        Advertisement.Load(REWARDED_AD_ID, this);
    }

    public void GameplayStart() { }

    public void GameplayStop() { }

    public void SetPaused(bool isPaused) { }
    
    public void OnUnityAdsAdLoaded(string placementId)
    {
        Debug.Log("Unity ads loaded");
    }

    public void OnUnityAdsFailedToLoad(string placementId, UnityAdsLoadError error, string message)
    {
        Debug.Log("Unity ads loaded FAILED: " + message);
    }

    public void OnInitializationComplete()
    {
        Debug.Log("Unity ads initialized");
    }

    public void OnInitializationFailed(UnityAdsInitializationError error, string message)
    {
        Debug.Log("Unity ads initialized FAILED: " + message);
    }
}
