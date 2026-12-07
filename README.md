# TIA Exporter

A command-line tool that exports content from **Siemens TIA Portal** projects using the official Openness API. Supports TIA Portal V17 - V20.

## Features

- **Batch export** — scan a directory for TIA Portal project files (`.ap17`-`.ap20`, `.zap17`-`.zap20`) and export them all
- **Multiple export modes** — hardware, blocks, tag tables, UDTs, watch tables, cross-references, WinCC Comfort/Advanced HMIs, or any combination
- **Parallel processing** — configurable worker count for concurrent project export
- **Flexible output formats** — SimaticML, ExternalSource (SCL/AWL/DB), SimaticSD
- **Folder structure** — optionally preserve the original TIA Portal group hierarchy
- **Incremental update** — re-export only specific types without clearing other output (`--incremental-update`)
- **Export statistics** — per-PLC, per-type success/failure counts recorded in `manifest.json`
- **Enum validation** — invalid option values produce a clear error and exit code 1
- **Graceful shutdown** — Ctrl+C immediately releases TIA Portal and aborts remaining operations
- **UMAC authentication** — support for password-protected projects
- **Safety blocks** — dedicated format options for Safety blocks and UDTs

## Prerequisites

- **Windows** (required by the TIA Portal Openness API)
- **.NET Framework 4.8** runtime
- **Siemens TIA Portal** V17, V18, V19, or V20 installed (the Openness API DLLs are loaded at runtime from the TIA Portal installation)

> [!NOTE]
> The tool must be run on a machine where TIA Portal is installed. It detects the installed version automatically and loads the matching `Siemens.Engineering.dll` at runtime.

## Installation

Download `tia-export.exe` from the [latest release](../../releases/latest) and place it anywhere on your PATH.

## Usage

```text
tia-export.exe --indir <PATH> --outdir <PATH> [options]

Required:
  --indir <PATH>          Input directory containing TIA Portal projects
  --outdir <PATH>         Output directory for exported files

Options:
  --logfile <PATH>        Log file path
  --loglevel <LEVEL>      Minimum log level: debug, info, warn, error
  --portal-mode <MODE>    WithoutUserInterface (default) or WithUserInterface
  --keep-folder-structure  Preserve TIA Portal group hierarchy in output
  --incremental-update     Do not delete other export types' output; only overwrite matching types
  --export-mode <MODE>    Comma-separated: hardware, block, tag, udt, watchtable, reference, hmi, all (default)
  --max-workers <N>       Maximum parallel workers (default: auto)
  --project-filter <REGEX> Regex filter for project names
  --umac-user <USER>      UMAC local user name
  --umac-password <PASS>  UMAC local user password
  --compile               Compile each PLC before exporting it (the project is not saved)
  --skip-references       Skip the cross reference export, even with --export-mode all
  --reference-skip <REGEX> Blocks and UDTs whose name matches (case-insensitive) are not cross-referenced
  --previous-export <PATH> Earlier export folder: re-query cross references only for what changed since

HMI options:
  --hmi-filter <NAME>     Export only the HMI whose device or HMI name matches
  --hmi-probe             Also write hmi-probe.txt listing each HMI's Openness members

Block format options:
  --scl-format <FORMAT>     ExternalSource (default), SimaticML, SimaticSD
  --stl-format <FORMAT>     ExternalSource (default), SimaticML
  --lad-format <FORMAT>    SimaticML (default), SimaticSD
  --db-format <FORMAT>     ExternalSource (default), SimaticML, SimaticSD

UDT format options:
  --udt-format <FORMAT>            ExternalSource (default), SimaticML, SimaticSD
  --safety-db-format <FORMAT>       SimaticML (default), SimaticSD
  --safety-udt-format <FORMAT>      SimaticML (default), SimaticSD
```

### Examples

Export everything from all projects in a directory:

```shell
tia-export.exe --indir D:\Projects --outdir D:\Exports
```

Export only blocks and tags, keeping folder structure:

```shell
tia-export.exe --indir D:\Projects --outdir D:\Exports --export-mode block,tag --keep-folder-structure
```

Export with debug logging to a file:

```shell
tia-export.exe --indir D:\Projects --outdir D:\Exports --loglevel debug --logfile export.log
```

## Output Structure

```
outdir/
  <ProjectName>/
    manifest.json
    hardware.aml
    <PlcName>/
      blocks/
        Organization_Block/   (*.xml, *.scl, *.awl, *.db, …)
        Function_Block/
        Function/
        Data_Block/
      tagtables/              (*.xml)
      udts/                   (*.xml, *.udt)
      watchtables/            (*.xml)
      references/             (*.json)
      references-index.json   (state used by --previous-export)
    <HmiName>/
      screens/                (*.xml, screen folders as sub-directories)
      templates/  popups/  slideins/  globalscreen/  overview/
      tagtables/              (*.xml)
      vbscripts/              (*.xml, plus *.vbs with the plain script code)
      textlists/  graphiclists/  cycles/  connections/
```

With `--keep-folder-structure`, the TIA Portal group hierarchy is preserved as nested directories inside each block type folder.

### manifest.json

Each project folder contains a `manifest.json` with export metadata and per-PLC, per-type statistics:

```json
{
  "ProjectName": "MyProject",
  "TiaVersion": "V19",
  "ExportTime": "2026-06-24T12:00:00.0000000Z",
  "ExporterVersion": "1.0.0",
  "Plcs": ["PLC_1", "PLC_2"],
  "HardwareExport": {
    "ExportType": "hardware",
    "ExportTime": "2026-06-24T12:00:00.0000000Z",
    "SuccessCount": 1,
    "FailureCount": 0
  },
  "PlcExports": [
    {
      "PlcName": "PLC_1",
      "Results": [
        { "ExportType": "blocks", "ExportTime": "...", "SuccessCount": 42, "FailureCount": 0 },
        { "ExportType": "tags", "ExportTime": "...", "SuccessCount": 5, "FailureCount": 0 },
        { "ExportType": "udts", "ExportTime": "...", "SuccessCount": 12, "FailureCount": 1 },
        { "ExportType": "watchtables", "ExportTime": "...", "SuccessCount": 2, "FailureCount": 0 },
        { "ExportType": "references", "ExportTime": "...", "SuccessCount": 38, "FailureCount": 0 }
      ]
    }
  ],
  "Hmis": ["HMI_1"],
  "HmiExports": [
    {
      "HmiName": "HMI_1",
      "DeviceName": "HMI_RT_1",
      "Results": [
        { "ExportType": "screens", "ExportTime": "...", "SuccessCount": 24, "FailureCount": 0 },
        { "ExportType": "tagtables", "ExportTime": "...", "SuccessCount": 6, "FailureCount": 0 },
        { "ExportType": "alarms", "ExportTime": "...", "SuccessCount": 0, "FailureCount": 0, "Note": "HMI alarms ... are not exportable through Openness for WinCC Comfort. ..." }
      ]
    }
  ]
}
```

## HMI export (WinCC Comfort/Advanced)

`--export-mode hmi` exports every classic WinCC HMI (`HmiTarget`) in the project as SimaticML XML. HMIs inside device groups are found too. WinCC Unified is not handled.

The HMI folders are reached by reflection rather than compiled against, so a member that is missing or renamed in the installed TIA Portal version is skipped and noted in the manifest instead of failing the build. Any other `HmiTarget` member that holds exportable objects is exported as well, under a folder named after the member, with the note "Found by discovery". If something comes back empty, run once with `--hmi-probe` and check `hmi-probe.txt` in the HMI folder for the real member names.

Objects without a name, such as slide-ins, are saved under their type, e.g. `ScreenSlidein_Right.xml`. If two objects of the same kind would get the same file name, a number is added (`_2`, `_3`, ...) so that none is overwritten.

Not exportable through Openness for Comfort, so use the editors' own Excel export instead:

- HMI alarms (discrete, analog, alarm classes, alarm groups). The manifest has an `alarms` entry saying so.
- Recipes, data logs, alarm logs, user administration and scheduled tasks.

## Compiling before export

TIA Portal refuses to export blocks and PLC data types that are inconsistent (for example "Inconsistent blocks and PLC data types (UDT) cannot be exported"). `--compile` compiles each PLC's software before exporting it and logs the result, with every compiler error and warning and the block it belongs to. A failed compile is logged and the export carries on. The project is never saved, so the compile does not change the project file.

## Speeding up cross references

Cross references are usually the slow part of an export: TIA Portal has to be queried once per block and UDT, and a few large objects can take most of the time. The log lists every object that takes 10 s or more, and the 5 slowest per PLC at the end.

- `--skip-references` leaves cross references out completely, even with `--export-mode all`.
- `--reference-skip <REGEX>` keeps cross references but skips the blocks and UDTs whose name matches, for example:

```shell
tia-export.exe --indir D:\Projects --outdir D:\Exports --reference-skip "^UserDiag_"
```

In one project, `UserDiag_DiagnosticsData` and `UserDiag_typeIOSystem` took about 44 of the 54 cross reference minutes, and `--reference-skip "^UserDiag_"` brought the whole export down from 64 to 11 minutes. Skipped objects have no file in `references/`.

### Incremental cross references

`--previous-export <PATH>` points at the `--outdir` of an earlier export of the same project. Cross references are then queried only for the blocks and UDTs whose references may have changed since, and the other files are copied from the earlier export:

```shell
tia-export.exe --indir D:\Projects --outdir D:\Exports\today --previous-export D:\Exports\yesterday
```

Each export writes `<PlcName>/references-index.json` with the modified date, folder and number of every block, UDT and tag table. A block or UDT is queried again when it is new or changed, when its earlier query failed, when an object listed in its earlier file changed, was renamed or was deleted, or when a tag table changed and its earlier file lists tags. An export without an index (for example one made with an older version) gives a full cross reference export, which then writes the index.

The previous export can be the output folder itself when `--incremental-update` is given. Without it the output folder is cleared first, so the tool refuses that combination.

Changes that are not in blocks, UDTs or PLC tag tables, such as HMI tags or technology objects, are not detected. Run a full export (without `--previous-export`) now and then, or after such changes.

## Use with --incremental-update

Re-export specific types without clearing previously exported content:

```shell
# Initial full export
tia-export.exe --indir D:\Projects --outdir D:\Exports

# Later: re-export only UDTs, keep blocks/tags/etc. intact
tia-export.exe --indir D:\Projects --outdir D:\Exports --export-mode udt --incremental-update
```

In incremental mode, only the folders/files corresponding to the selected `--export-mode` are replaced; all other export types' output is preserved.

## Exit Codes

| Code | Meaning |
|------|---------|
| 0 | Success |
| 1 | Invalid arguments |
| 2 | Project scan failed |
| 3 | TIA Portal not found |
| 4 | Siemens.Engineering.dll load failed |
| 5 | Project open failed |
| 6 | Export failed |
| 7 | Worker failed |
| 8 | Unexpected error |

## Building from Source

```shell
git clone https://github.com/<your-repo>/tia-exporter.git
cd tia-exporter
dotnet build src/TiaExporter.Cli/TiaExporter.Cli.csproj -c Release
```

The built executable is in `src/TiaExporter.Cli/bin/Release/net48/TiaExporter.Cli.exe`.

## License

This project uses the Siemens TIA Portal Openness API. Ensure you comply with the Siemens license terms when using this tool.