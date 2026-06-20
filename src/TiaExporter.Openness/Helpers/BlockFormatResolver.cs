using TiaExporter.Core.Enums;

namespace TiaExporter.Openness.Helpers;

/// <summary>
/// Export format action determined by the combination of block type and format configuration.
/// </summary>
internal enum ExportFormat
{
    SimaticML,
    ExternalSource,
    SimaticSD
}

/// <summary>
/// Resolves the export format for blocks and UDTs based on their type
/// and the configured format options.
/// </summary>
internal static class BlockFormatResolver
{
    /// <summary>
    /// Resolves the export format for SCL blocks based on the configured SclFormat.
    /// </summary>
    public static ExportFormat ResolveSclFormat(SclFormat format) => format switch
    {
        SclFormat.SimaticML => ExportFormat.SimaticML,
        SclFormat.ExternalSource => ExportFormat.ExternalSource,
        SclFormat.SimaticSD => ExportFormat.SimaticSD,
        _ => ExportFormat.SimaticML
    };

    /// <summary>
    /// Resolves the export format for STL blocks based on the configured StlFormat.
    /// </summary>
    public static ExportFormat ResolveStlFormat(StlFormat format) => format switch
    {
        StlFormat.SimaticML => ExportFormat.SimaticML,
        StlFormat.ExternalSource => ExportFormat.ExternalSource,
        _ => ExportFormat.SimaticML
    };

    /// <summary>
    /// Resolves the export format for LAD blocks based on the configured LadFormat.
    /// </summary>
    public static ExportFormat ResolveLadFormat(LadFormat format) => format switch
    {
        LadFormat.SimaticML => ExportFormat.SimaticML,
        LadFormat.SimaticSD => ExportFormat.SimaticSD,
        _ => ExportFormat.SimaticML
    };

    /// <summary>
    /// Resolves the export format for DB blocks based on the configured DbFormat.
    /// </summary>
    public static ExportFormat ResolveDbFormat(DbFormat format) => format switch
    {
        DbFormat.SimaticML => ExportFormat.SimaticML,
        DbFormat.ExternalSource => ExportFormat.ExternalSource,
        DbFormat.SimaticSD => ExportFormat.SimaticSD,
        _ => ExportFormat.SimaticML
    };

    /// <summary>
    /// Resolves the export format for UDTs based on the configured UdtFormat.
    /// </summary>
    public static ExportFormat ResolveUdtFormat(UdtFormat format) => format switch
    {
        UdtFormat.SimaticML => ExportFormat.SimaticML,
        UdtFormat.ExternalSource => ExportFormat.ExternalSource,
        UdtFormat.SimaticSD => ExportFormat.SimaticSD,
        _ => ExportFormat.SimaticML
    };

    /// <summary>
    /// Resolves the export format for Safety DB blocks based on the configured SafetyDbFormat.
    /// </summary>
    public static ExportFormat ResolveSafetyDbFormat(SafetyDbFormat format) => format switch
    {
        SafetyDbFormat.SimaticML => ExportFormat.SimaticML,
        SafetyDbFormat.SimaticSD => ExportFormat.SimaticSD,
        _ => ExportFormat.SimaticML
    };

    /// <summary>
    /// Resolves the export format for Safety UDTs based on the configured SafetyUdtFormat.
    /// </summary>
    public static ExportFormat ResolveSafetyUdtFormat(SafetyUdtFormat format) => format switch
    {
        SafetyUdtFormat.SimaticML => ExportFormat.SimaticML,
        SafetyUdtFormat.SimaticSD => ExportFormat.SimaticSD,
        _ => ExportFormat.SimaticML
    };
}