using Microsoft.Extensions.DependencyInjection;
using TiaExporter.Core.Interfaces;
using TiaExporter.Openness.Access;
using TiaExporter.Openness.Exporters;

namespace TiaExporter.Openness.Configuration;

public static class OpennessServiceRegistration
{
    public static IServiceCollection AddOpennessServices(this IServiceCollection services)
    {
        // Internal holder classes (used to pass Siemens objects from ProjectExporter to sub-exporters)
        services.AddSingleton<PlcSoftwareHolder>();
        services.AddSingleton<ProjectHolder>();

        // Exporter implementations
        services.AddSingleton<IProjectExporter, ProjectExporter>();
        services.AddSingleton<IHardwareExporter, HardwareExporter>();
        services.AddSingleton<IBlockExporter, BlockExporter>();
        services.AddSingleton<ITagTableExporter, TagTableExporter>();
        services.AddSingleton<IUdtExporter, UdtExporter>();
        services.AddSingleton<IWatchTableExporter, WatchTableExporter>();
        services.AddSingleton<ICrossReferenceExporter, CrossReferenceExporter>();
        services.AddSingleton<IHmiExporter, HmiExporter>();

        return services;
    }
}