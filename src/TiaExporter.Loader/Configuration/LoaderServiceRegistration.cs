using Microsoft.Extensions.DependencyInjection;
using TiaExporter.Core.Interfaces;
using TiaExporter.Loader;

namespace TiaExporter.Loader.Configuration;

public static class LoaderServiceRegistration
{
    public static IServiceCollection AddLoaderServices(this IServiceCollection services)
    {
        services.AddSingleton<IPortalAssemblyLoader, PortalAssemblyLoader>();
        services.AddSingleton<PortalDiscovery>();
        services.AddSingleton<ProjectVersionDetector>();

        return services;
    }
}