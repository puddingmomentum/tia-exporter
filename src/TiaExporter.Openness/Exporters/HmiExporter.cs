using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Xml.Linq;
using Serilog;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using TiaExporter.Core.Interfaces;
using TiaExporter.Core.Models;
using TiaExporter.Openness.Access;
using TiaExporter.Openness.Helpers;
using SiemensExportOptions = Siemens.Engineering.ExportOptions;
using SiemensProject = Siemens.Engineering.Project;

namespace TiaExporter.Openness.Exporters;

/// <summary>
/// Exports classic WinCC HMIs (Comfort/Advanced, Siemens.Engineering.Hmi.HmiTarget) as SimaticML XML.
/// Produces one folder per HMI with one sub-folder per export type (screens, tagtables, vbscripts, ...).
///
/// The HmiTarget folders and lists are reached by reflection rather than compiled against,
/// so a member that is missing or renamed in the installed TIA version is logged and skipped
/// instead of breaking the build. Use --hmi-probe to write the real member names to hmi-probe.txt.
///
/// WinCC Unified (HmiSoftware) is not handled. Comfort HMI alarms cannot be exported through
/// Openness; the manifest gets an "alarms" entry saying so.
/// </summary>
public sealed class HmiExporter : IHmiExporter
{
    // HmiTarget members tried first, in this order, with the folder name used on disk.
    // Any other member that holds exportable objects is exported afterwards under its own name.
    private static readonly (string ExportType, string Member)[] KnownMembers =
    [
        ("screens", "ScreenFolder"),
        ("templates", "ScreenTemplateFolder"),
        ("popups", "ScreenPopupFolder"),
        ("slideins", "ScreenSlideinFolder"),
        ("globalscreen", "ScreenGlobalElements"),
        ("overview", "ScreenOverview"),
        ("tagtables", "TagFolder"),
        ("vbscripts", "VBScriptFolder"),
        ("textlists", "TextLists"),
        ("graphiclists", "GraphicLists"),
        ("cycles", "Cycles"),
        ("connections", "Connections"),
    ];

    // Members that are navigation, not content.
    private static readonly HashSet<string> SkipMembers = new(StringComparer.Ordinal)
    {
        "Parent", "Name", "Software", "Container",
    };

    private const int MaxDepth = 25;

    private readonly ProjectHolder _projectHolder;

    public HmiExporter(ProjectHolder projectHolder)
    {
        _projectHolder = projectHolder ?? throw new ArgumentNullException(nameof(projectHolder));
    }

    public IReadOnlyList<HmiExport> Export(HmiExportOptions options, CancellationToken ct = default)
    {
        if (options == null) throw new ArgumentNullException(nameof(options));
        if (_projectHolder.Project == null)
            throw new InvalidOperationException("No TIA Project is open. Call ProjectExporter.Export first.");

        var project = (SiemensProject)_projectHolder.Project;

        var hmis = FindHmiTargets(project)
            .Where(h => options.HmiFilter == null
                        || string.Equals(h.DeviceName, options.HmiFilter, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(h.HmiName, options.HmiFilter, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (hmis.Count == 0)
        {
            Log.Information("No classic WinCC HMI found in project {Name}{Filter}", project.Name,
                options.HmiFilter != null ? $" matching '{options.HmiFilter}'" : string.Empty);
            return [];
        }

        Log.Information("Found {Count} HMI(s) in project {Name}", hmis.Count, project.Name);

        var exports = new List<HmiExport>();
        foreach (var hmi in hmis)
        {
            if (ct.IsCancellationRequested) break;

            var hmiDir = Path.Combine(options.OutputDirectory, FileNameSanitizer.Sanitize(hmi.HmiName));
            if (options.IncrementalUpdate && Directory.Exists(hmiDir))
            {
                Directory.Delete(hmiDir, recursive: true);
                Log.Information("Incremental update: removed existing export for HMI {Name}", hmi.HmiName);
            }
            Directory.CreateDirectory(hmiDir);

            if (options.Probe)
            {
                var probeFile = Path.Combine(hmiDir, "hmi-probe.txt");
                File.WriteAllText(probeFile, Probe(hmi), Encoding.UTF8);
                Log.Information("HMI member listing written to {Path}", probeFile);
            }

            exports.Add(ExportHmi(hmi, hmiDir, ct));
        }

        return exports;
    }

    // ---------------------------------------------------------------- discovery

    private sealed class HmiRef
    {
        public string DeviceName = string.Empty;
        public string HmiName = string.Empty;
        public object Target = null!;
    }

    private static IEnumerable<HmiRef> FindHmiTargets(SiemensProject project)
    {
        // HMIs are often in device groups, so look beyond project.Devices.
        var devices = new List<Device>();
        devices.AddRange(project.Devices);
        CollectGroupDevices(project.DeviceGroups, devices);
        if (GetMember(GetMember(project, "UngroupedDevicesGroup"), "Devices") is IEnumerable ungrouped)
            devices.AddRange(ungrouped.OfType<Device>());

        var seen = new HashSet<object>();
        foreach (var device in devices.Distinct())
        {
            foreach (var item in AllItems(device.DeviceItems))
            {
                object? software;
                try { software = item.GetService<SoftwareContainer>()?.Software; }
                catch { continue; } // GetService throws if the feature is not available on this item

                if (software == null || !IsClassicHmiTarget(software) || !seen.Add(software)) continue;

                yield return new HmiRef
                {
                    DeviceName = device.Name,
                    HmiName = GetMember(software, "Name") as string ?? item.Name,
                    Target = software,
                };
            }
        }
    }

    private static bool IsClassicHmiTarget(object software)
    {
        // Siemens.Engineering.Hmi.HmiTarget; Unified is Siemens.Engineering.HmiUnified.HmiSoftware.
        for (var t = software.GetType(); t != null; t = t.BaseType)
            if (t.FullName == "Siemens.Engineering.Hmi.HmiTarget") return true;
        return false;
    }

    private static void CollectGroupDevices(IEnumerable? groups, List<Device> into)
    {
        if (groups == null) return;
        foreach (var group in groups)
        {
            if (GetMember(group, "Devices") is IEnumerable devices) into.AddRange(devices.OfType<Device>());
            CollectGroupDevices(GetMember(group, "Groups") as IEnumerable, into);
        }
    }

    private static IEnumerable<DeviceItem> AllItems(IEnumerable<DeviceItem> items)
    {
        foreach (var item in items)
        {
            yield return item;
            foreach (var child in AllItems(item.DeviceItems)) yield return child;
        }
    }

    // ---------------------------------------------------------------- export

    private static HmiExport ExportHmi(HmiRef hmi, string hmiDir, CancellationToken ct)
    {
        var export = new HmiExport { HmiName = hmi.HmiName, DeviceName = hmi.DeviceName };
        Log.Information("Exporting HMI: {Name} (device {Device})", hmi.HmiName, hmi.DeviceName);

        var done = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (type, member) in KnownMembers)
        {
            if (ct.IsCancellationRequested) return export;
            done.Add(member);

            var result = NewResult(type);
            if (!HasMember(hmi.Target, member))
            {
                result.Note = $"HmiTarget has no member '{member}' in this TIA version.";
                Log.Debug("HMI {Name}: {Note}", hmi.HmiName, result.Note);
            }
            else
            {
                object? node = null;
                try { node = GetMember(hmi.Target, member); }
                catch (Exception ex) { Fail(result, hmi.HmiName, member, ex); }

                var typeDir = Path.Combine(hmiDir, type);
                ExportNode(node, typeDir, result, hmi.HmiName, 0);
                if (type == "vbscripts") WriteVbsFiles(typeDir);
            }

            LogResult(hmi.HmiName, result);
            export.Results.Add(result);
        }

        // Anything else HmiTarget exposes that holds exportable objects.
        foreach (var prop in hmi.Target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (ct.IsCancellationRequested) return export;
            if (done.Contains(prop.Name) || SkipMembers.Contains(prop.Name) || prop.GetIndexParameters().Length > 0) continue;
            if (prop.PropertyType.IsPrimitive || prop.PropertyType == typeof(string) || prop.PropertyType.IsEnum) continue;

            object? node;
            try { node = prop.GetValue(hmi.Target); }
            catch { continue; }
            if (node == null) continue;

            var type = prop.Name.ToLowerInvariant();
            var result = NewResult(type);
            result.Note = $"Found by discovery (member {prop.Name}).";
            ExportNode(node, Path.Combine(hmiDir, type), result, hmi.HmiName, 0);
            if (result.SuccessCount + result.FailureCount == 0) continue; // nothing exportable in it

            LogResult(hmi.HmiName, result);
            export.Results.Add(result);
        }

        if (!export.Results.Any(r => r.ExportType.Contains("alarm") && r.SuccessCount > 0))
        {
            var alarms = NewResult("alarms");
            alarms.Note = "HMI alarms (discrete, analog, classes, groups) are not exportable through Openness for WinCC Comfort. " +
                          "Export them from the HMI alarms editor (Export button, .xlsx).";
            export.Results.Add(alarms);
        }

        return export;
    }

    /// <summary>
    /// Exports an exportable object, a composition of them, or a folder (its "Folders" become sub-directories).
    /// </summary>
    private static void ExportNode(object? node, string dir, ExportResult result, string hmiName, int depth)
    {
        if (node == null || depth > MaxDepth) return;

        var exportMethod = FindExportMethod(node);
        if (exportMethod != null)
        {
            var name = ObjectName(node);
            var file = UniqueFile(dir, name, result);
            try
            {
                Directory.CreateDirectory(dir);
                if (file.Exists) file.Delete(); // Openness refuses to overwrite
                exportMethod.Invoke(node, [file, SiemensExportOptions.WithDefaults]);
                result.SuccessCount++;
            }
            catch (Exception ex)
            {
                Fail(result, hmiName, Path.Combine(dir, name), ex);
            }
            return;
        }

        if (node is IEnumerable items && node is not string)
        {
            foreach (var item in SafeEnumerate(items, result, hmiName, dir))
                ExportNode(item, dir, result, hmiName, depth + 1);
            return;
        }

        // A folder object: walk its sub-folders and its compositions.
        foreach (var prop in node.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (SkipMembers.Contains(prop.Name) || prop.GetIndexParameters().Length > 0) continue;
            if (!typeof(IEnumerable).IsAssignableFrom(prop.PropertyType) || prop.PropertyType == typeof(string)) continue;

            object? value;
            try { value = prop.GetValue(node); }
            catch (Exception ex) { Fail(result, hmiName, Path.Combine(dir, prop.Name), ex); continue; }
            if (value is not IEnumerable children) continue;

            if (prop.Name == "Folders")
            {
                foreach (var sub in SafeEnumerate(children, result, hmiName, dir))
                {
                    var subName = GetMember(sub, "Name") as string ?? "Folder";
                    ExportNode(sub, Path.Combine(dir, FileNameSanitizer.Sanitize(subName)), result, hmiName, depth + 1);
                }
            }
            else
            {
                ExportNode(children, dir, result, hmiName, depth + 1);
            }
        }
    }

    /// <summary>
    /// Name used for the export file. Objects without a Name (slide-ins) are named after their type,
    /// e.g. "ScreenSlidein_Right".
    /// </summary>
    private static string ObjectName(object node)
    {
        if (GetMember(node, "Name") is string name && name.Length > 0) return name;

        var typeName = node.GetType().Name;
        foreach (var member in new[] { "SlideinType", "Type" })
        {
            object? value;
            try { value = GetMember(node, member); }
            catch { continue; }
            if (value != null) return $"{typeName}_{value}";
        }
        return typeName;
    }

    /// <summary>
    /// Returns the export file for an object. If another object in the same export type already used
    /// that file name, a numeric suffix is added so the earlier file is not overwritten.
    /// </summary>
    private static FileInfo UniqueFile(string dir, string name, ExportResult result)
    {
        var written = WrittenFiles.GetValue(result, _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        var baseName = FileNameSanitizer.Sanitize(name);
        var path = Path.Combine(dir, baseName + ".xml");
        for (int i = 2; !written.Add(path); i++)
            path = Path.Combine(dir, $"{baseName}_{i}.xml");
        return new FileInfo(path);
    }

    // Files written per export type during this run, to detect name collisions.
    private static readonly ConditionalWeakTable<ExportResult, HashSet<string>> WrittenFiles = new();

    private static List<object> SafeEnumerate(IEnumerable items, ExportResult result, string hmiName, string where)
    {
        var list = new List<object>();
        try
        {
            foreach (var item in items)
                if (item != null) list.Add(item);
        }
        catch (Exception ex)
        {
            Fail(result, hmiName, where, ex);
        }
        return list;
    }

    private static MethodInfo? FindExportMethod(object o) =>
        o.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance).FirstOrDefault(m =>
        {
            if (m.Name != "Export") return false;
            var ps = m.GetParameters();
            return ps.Length == 2
                   && ps[0].ParameterType == typeof(FileInfo)
                   && ps[1].ParameterType.FullName == "Siemens.Engineering.ExportOptions";
        });

    /// <summary>
    /// VB scripts: also write a plain .vbs next to each XML so the code diffs and searches easily.
    /// </summary>
    private static void WriteVbsFiles(string dir)
    {
        if (!Directory.Exists(dir)) return;
        foreach (var xml in Directory.GetFiles(dir, "*.xml", SearchOption.AllDirectories))
        {
            try
            {
                // The script body is the VBScript's <Code> element (without the Sub/Function line).
                var code = XDocument.Load(xml).Descendants()
                    .Where(e => e.Name.LocalName == "Code" && !e.HasElements)
                    .Select(e => e.Value)
                    .OrderByDescending(v => v.Length)
                    .FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(code))
                    File.WriteAllText(Path.ChangeExtension(xml, ".vbs"),
                        code!.Replace("\r\n", "\n").Replace("\n", "\r\n"), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                // The XML is the real export; the .vbs is a convenience.
                Log.Debug(ex, "Could not extract VB script code from {Path}", xml);
            }
        }
    }

    // ---------------------------------------------------------------- probe

    private static string Probe(HmiRef hmi)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"HMI {hmi.HmiName} (device {hmi.DeviceName}), type {hmi.Target.GetType().FullName}");
        foreach (var prop in hmi.Target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).OrderBy(p => p.Name))
        {
            if (prop.GetIndexParameters().Length > 0) continue;
            object? value = null;
            string? error = null;
            try { value = prop.GetValue(hmi.Target); } catch (Exception ex) { error = Inner(ex).Message; }
            sb.AppendLine($"  {prop.Name} : {prop.PropertyType.Name}{Describe(value, error)}");

            if (value == null || prop.PropertyType.IsPrimitive || value is string || SkipMembers.Contains(prop.Name)) continue;
            foreach (var sub in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).OrderBy(p => p.Name))
            {
                if (sub.GetIndexParameters().Length > 0 || sub.Name == "Parent") continue;
                object? subValue = null;
                string? subError = null;
                try { subValue = sub.GetValue(value); } catch (Exception ex) { subError = Inner(ex).Message; }
                sb.AppendLine($"      .{sub.Name} : {sub.PropertyType.Name}{Describe(subValue, subError)}");
            }
        }
        return sb.ToString();
    }

    private static string Describe(object? value, string? error)
    {
        if (error != null) return $"  (error: {error})";
        if (value == null) return "  (null)";
        var s = FindExportMethod(value) != null ? "  [Export]" : string.Empty;
        if (value is IEnumerable items && value is not string)
        {
            int count = 0;
            bool exportable = false;
            try
            {
                foreach (var item in items)
                {
                    if (count == 0 && item != null) exportable = FindExportMethod(item) != null;
                    count++;
                }
            }
            catch
            {
                return s + "  (not enumerable here)";
            }
            s += $"  ({count} item(s){(exportable ? ", exportable" : string.Empty)})";
        }
        return s;
    }

    // ---------------------------------------------------------------- helpers

    private static ExportResult NewResult(string type) =>
        new() { ExportType = type, ExportTime = DateTime.UtcNow.ToString("O") };

    private static bool HasMember(object? o, string name) =>
        o != null && o.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance) != null;

    private static object? GetMember(object? o, string name)
    {
        if (o == null) return null;
        var prop = o.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        if (prop == null || prop.GetIndexParameters().Length > 0) return null;
        try { return prop.GetValue(o); }
        catch (TargetInvocationException ex) { throw Inner(ex); }
    }

    private static Exception Inner(Exception ex)
    {
        while (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
        return ex;
    }

    private static void Fail(ExportResult result, string hmiName, string what, Exception ex)
    {
        result.FailureCount++;
        var inner = Inner(ex);
        Log.Warning("HMI {Name} [{Type}] {What}: {Error}: {Message}",
            hmiName, result.ExportType, what, inner.GetType().Name, inner.Message);
    }

    private static void LogResult(string hmiName, ExportResult result)
    {
        if (result.SuccessCount + result.FailureCount == 0 && result.Note != null)
            Log.Information("HMI {Name} {Type}: nothing exported. {Note}", hmiName, result.ExportType, result.Note);
        else
            Log.Information("HMI {Name} {Type}: {Success} exported, {Failed} failed",
                hmiName, result.ExportType, result.SuccessCount, result.FailureCount);
    }
}
