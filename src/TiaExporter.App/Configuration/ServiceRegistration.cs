using Microsoft.Extensions.DependencyInjection;
using TiaExporter.Core.Interfaces;
using TiaExporter.App.Scanning;
using TiaExporter.App.Export;
using TiaExporter.App.Workers;
using TiaExporter.Loader.Configuration;
using TiaExporter.Openness.Configuration;

namespace TiaExporter.App.Configuration;

public static class ServiceRegistration
{
    public static IServiceCollection AddAppServices(this IServiceCollection services)
    {
        services.AddSingleton<IProjectScanner, ProjectScanner>();
        services.AddSingleton<DirectoryManager>();
        services.AddSingleton<IWorkerScheduler, WorkerScheduler>();
        services.AddSingleton<ExportPipeline>();

        // Register Loader and Openness services
        services.AddLoaderServices();
        services.AddOpennessServices();

        return services;
    }
}