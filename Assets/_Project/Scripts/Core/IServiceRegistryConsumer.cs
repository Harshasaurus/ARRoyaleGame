namespace Lanefront.Core
{
    /// <summary>Scene-load injection hook enabling Boot services to wire loaded scenes without singletons.</summary>
    public interface IServiceRegistryConsumer
    {
        /// <summary>Receives the active application ServiceRegistry prior to match/menu initialization.</summary>
        void InjectServices(ServiceRegistry services);
    }
}
