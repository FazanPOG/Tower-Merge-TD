using Zenject;

namespace TowerMergeTD.API
{
    public class APIBinder
    {
        private readonly DiContainer _container;

        public APIBinder(DiContainer container)
        {
            _container = container;
        }
        
        public void Bind()
        {
            _container.Bind<IAPIEnvironmentService>().To<UnityADInitializer>().FromNew().AsSingle().NonLazy();
            _container.Bind<IADService>().To<UnityADService>().FromNew().AsSingle().NonLazy();
            _container.Bind<IDeviceProvider>().To<MobileStaticDeviceProvider>().FromNew().AsSingle().NonLazy();
        }
    }
}