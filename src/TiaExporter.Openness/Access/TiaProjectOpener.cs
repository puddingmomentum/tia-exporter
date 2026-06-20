using System;
using System.IO;
using Siemens.Engineering;
using Serilog;
using TiaExporter.Core;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Exceptions;

namespace TiaExporter.Openness.Access;

/// <summary>
/// Manages the TIA Portal process lifecycle: creates a TiaPortal instance,
/// opens a project, and provides access to the opened Project.
/// Implements IDisposable to properly close the project and release TiaPortal.
///
/// The Siemens.Engineering.dll must be loaded and the assembly resolver
/// initialized (via IPortalAssemblyLoader) before creating TiaProjectOpener.
/// </summary>
public sealed class TiaProjectOpener : IDisposable
{
    private TiaPortal? _portal;
    private Project? _project;

    /// <summary>
    /// Opens a TIA Portal project with the specified mode and optional UMAC credentials.
    /// </summary>
    public Project OpenProject(
        string projectPath,
        PortalMode mode,
        string? umacUser = null,
        string? umacPassword = null)
    {
        if (_project != null)
            throw new InvalidOperationException("A project is already open. Close it first.");

        if (!File.Exists(projectPath) && !Directory.Exists(projectPath))
        {
            throw new ExportException(ExitCodes.ProjectOpenFailed,
                $"Project path not found: {projectPath}");
        }

        var portalMode = mode == PortalMode.WithUserInterface
            ? TiaPortalMode.WithUserInterface
            : TiaPortalMode.WithoutUserInterface;

        Log.Information("Starting TIA Portal in {Mode} mode", portalMode);

        try
        {
            _portal = new TiaPortal(portalMode);
        }
        catch (EngineeringException ex)
        {
            throw new ExportException(ExitCodes.ProjectOpenFailed,
                $"Failed to start TIA Portal: {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is not ExportException)
        {
            throw new ExportException(ExitCodes.ProjectOpenFailed,
                $"Unexpected error starting TIA Portal: {ex.Message}", ex);
        }

        try
        {
            var fileInfo = new FileInfo(projectPath);
            Log.Information("Opening project: {Path}", projectPath);

            if (!string.IsNullOrEmpty(umacUser) && !string.IsNullOrEmpty(umacPassword))
            {
                Log.Information("Opening project with UMAC authentication for user: {User}", umacUser);
                var authenticator = new UmacAuthenticator(umacUser!, umacPassword!);
                UmacDelegate umacDelegate = authenticator.CreateUmacDelegate();
                _project = _portal.Projects.Open(fileInfo, umacDelegate);
            }
            else
            {
                _project = _portal.Projects.Open(fileInfo);
            }

            if (_project == null)
            {
                throw new ExportException(ExitCodes.ProjectOpenFailed,
                    $"Failed to open project: {projectPath}. Projects.Open returned null.");
            }

            Log.Information("Project opened successfully: {Name}", _project.Name);
            return _project;
        }
        catch (EngineeringException ex)
        {
            _portal?.Dispose();
            _portal = null;
            throw new ExportException(ExitCodes.ProjectOpenFailed,
                $"TIA Portal error opening project {projectPath}: {ex.Message}", ex);
        }
        catch (ExportException)
        {
            _portal?.Dispose();
            _portal = null;
            throw;
        }
        catch (Exception ex)
        {
            _portal?.Dispose();
            _portal = null;
            throw new ExportException(ExitCodes.ProjectOpenFailed,
                $"Unexpected error opening project {projectPath}: {ex.Message}", ex);
        }
    }

    public void Dispose()
    {
        Log.Information("Closing TIA Portal project and disposing resources");

        try
        {
            _project?.Close();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error closing TIA project");
        }

        try
        {
            _portal?.Dispose();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error disposing TIA Portal");
        }

        _project = null;
        _portal = null;
    }
}