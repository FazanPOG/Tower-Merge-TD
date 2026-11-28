using TowerMergeTD.API;

public class MobileStaticDeviceProvider : IDeviceProvider
{
    public DeviceType GetCurrentDevice() => DeviceType.Mobile;
}