using System;

namespace TiaExporter.Core.Enums;

[Flags]
public enum ExportMode
{
    None = 0,
    Hardware = 1,
    Block = 2,
    Tag = 4,
    Udt = 8,
    WatchTable = 16,
    Reference = 32,
    Hmi = 64,
    All = Hardware | Block | Tag | Udt | WatchTable | Reference | Hmi
}
