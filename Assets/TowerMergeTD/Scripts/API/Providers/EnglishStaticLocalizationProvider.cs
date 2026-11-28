using R3;
using TowerMergeTD.Game.State;

public class EnglishStaticLocalizationProvider : ILocalizationProvider
{
    public Observable<ILocalizationAsset> LoadLocalizationAsset()
    {
        ILocalizationAsset localizationAsset = new EnglishLocalizationAsset();
        return Observable.Return(localizationAsset);
    }
}