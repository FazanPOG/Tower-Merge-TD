using System;
using TowerMergeTD.API;
using UnityEngine.Advertisements;

public class UnityADService : IADService, IUnityAdsLoadListener, IUnityAdsShowListener
{
    private const string REWARDED_AD_ID = "Rewarded_Android";
    private const string INTERSTITIAL_AD_ID = "Interstitial_Android";
    
    private string _currentRewardId;
    
    public bool IsFullscreenAvailable { get; private set; }
    public bool IsRewardedAvailable { get; private set; }
    
    public event Action<bool> OnFullscreenClose;
    public event Action<string> OnRewardedReward;

    public UnityADService()
    {
        IsFullscreenAvailable = true;
        IsRewardedAvailable = true;
    }
    
    public void ShowFullscreen()
    {
        Advertisement.Show(INTERSTITIAL_AD_ID, this);
    }

    public void ShowRewarded(string rewardID)
    {
        Advertisement.Show(REWARDED_AD_ID, this);
        _currentRewardId = rewardID;
    }

    public void OnUnityAdsAdLoaded(string placementId) { }

    public void OnUnityAdsFailedToLoad(string placementId, UnityAdsLoadError error, string message) { }

    public void OnUnityAdsShowFailure(string placementId, UnityAdsShowError error, string message)
    {
        if(placementId == REWARDED_AD_ID)
            Advertisement.Load(REWARDED_AD_ID, this);
        else
            Advertisement.Load(INTERSTITIAL_AD_ID, this);
    }

    public void OnUnityAdsShowStart(string placementId) { }

    public void OnUnityAdsShowClick(string placementId) { }

    public void OnUnityAdsShowComplete(string placementId, UnityAdsShowCompletionState showCompletionState)
    {
        if (placementId == REWARDED_AD_ID)
        {
            Advertisement.Load(REWARDED_AD_ID, this);
            
            if (showCompletionState == UnityAdsShowCompletionState.COMPLETED)
                OnRewardedReward?.Invoke(_currentRewardId);
        }
        else
        {
            Advertisement.Load(INTERSTITIAL_AD_ID, this);
            OnFullscreenClose?.Invoke(true);
        }
    }
}
