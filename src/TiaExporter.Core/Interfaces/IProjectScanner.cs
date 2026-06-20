using System.Collections.Generic;
using TiaExporter.Core.Models;

namespace TiaExporter.Core.Interfaces;

public interface IProjectScanner
{
    IReadOnlyList<ProjectInfo> Scan(string inputDirectory, string? projectFilter);
}