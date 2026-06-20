using Siemens.Engineering.SW.Blocks;
using TiaExporter.Core.Enums;
using TiaExporter.Core.Models;

namespace TiaExporter.Openness.Helpers;

/// <summary>
/// Classified block type for directory organization.
/// </summary>
internal enum BlockCategory
{
    Ob,
    Fb,
    Fc,
    Db,
    SafetyOb,
    SafetyFb,
    SafetyFc,
    SafetyDb,
    InstanceDb,
    Unknown
}

/// <summary>
/// Classifies PlcBlock instances into categories based on type and programming language.
/// </summary>
internal static class BlockTypeClassifier
{
    public static BlockCategory Classify(PlcBlock block)
    {
        var isSafety = IsSafetyBlock(block);

        if (block is OB)
            return isSafety ? BlockCategory.SafetyOb : BlockCategory.Ob;
        if (block is FB)
            return isSafety ? BlockCategory.SafetyFb : BlockCategory.Fb;
        if (block is FC)
            return isSafety ? BlockCategory.SafetyFc : BlockCategory.Fc;
        if (block is DataBlock db)
        {
            if (db is InstanceDB)
                return BlockCategory.InstanceDb;
            return isSafety ? BlockCategory.SafetyDb : BlockCategory.Db;
        }

        return BlockCategory.Unknown;
    }

    public static bool IsSafetyBlock(PlcBlock block)
    {
        var lang = block.ProgrammingLanguage;
        return lang == ProgrammingLanguage.F_STL
            || lang == ProgrammingLanguage.F_LAD
            || lang == ProgrammingLanguage.F_FBD
            || lang == ProgrammingLanguage.F_DB
            || lang == ProgrammingLanguage.F_CALL;
    }

    /// <summary>
    /// Maps a BlockCategory to its output subdirectory name.
    /// </summary>
    public static string GetSubDirectoryName(BlockCategory category) => category switch
    {
        BlockCategory.Ob => "ob",
        BlockCategory.Fb => "fb",
        BlockCategory.Fc => "fc",
        BlockCategory.Db => "db",
        BlockCategory.SafetyOb => "safety-ob",
        BlockCategory.SafetyFb => "safety-fb",
        BlockCategory.SafetyFc => "safety-fc",
        BlockCategory.SafetyDb => "safety-db",
        BlockCategory.InstanceDb => "db", // Instance DBs go into the db/ directory
        _ => "other"
    };

    /// <summary>
    /// Determines the appropriate export format enum for a block based on its category.
    /// </summary>
    public static SclFormat GetSclFormat(BlockCategory category, BlockExportOptions options) => category switch
    {
        BlockCategory.SafetyOb or BlockCategory.SafetyFb or BlockCategory.SafetyFc
            => SclFormat.SimaticML, // Safety blocks use SimaticML per spec default
        _ => options.SclFormat
    };
}