using Microsoft.Extensions.DependencyInjection;
using NetSync.App;
using NetSync.Infra;

namespace NetSync;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddNetSync(this IServiceCollection services, Action<NetSyncOptions>? configure = null)
    {
        services.AddSingleton<ISerializer, JsonUtf8Serializer>();
        services.AddSingleton<ICommunicate, NetworkCommunicator>();
        services.AddSingleton<ISyncData, SyncData>();
        services.AddHostedService<NetworkService>();
        if (configure is not null)
        {
            services.Configure(configure);
        }
        return services;
    }
}