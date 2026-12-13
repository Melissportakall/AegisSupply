using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace AegisSupply.LocalTestRunner;

internal static class SyntheticBenchmarkReportViewer
{
    private const string ReportPlaceholder = "__REPORT_JSON_STRING__";

    public static async Task OpenLatestAsync()
    {
        var diagnosticsDirectory = Path.Combine(FindSolutionDirectory(), ".local-diagnostics");
        var reportPath = Directory.Exists(diagnosticsDirectory)
            ? Directory.EnumerateFiles(diagnosticsDirectory, "synthetic-agent-benchmark-*.json")
                .OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
                .FirstOrDefault()
            : null;
        if (reportPath is null)
            throw new FileNotFoundException(
                "No synthetic benchmark report was found. Run a synthetic benchmark first.");

        var reportJson = await File.ReadAllTextAsync(reportPath);
        using var _ = JsonDocument.Parse(reportJson);
        var templatePath = Path.Combine(AppContext.BaseDirectory, "SyntheticBenchmarkViewer.html");
        var template = await File.ReadAllTextAsync(templatePath);
        if (!template.Contains(ReportPlaceholder, StringComparison.Ordinal))
            throw new InvalidDataException("The benchmark viewer template is missing its report placeholder.");

        var viewerHtml = template.Replace(
            ReportPlaceholder,
            JsonSerializer.Serialize(reportJson),
            StringComparison.Ordinal);
        var viewerPath = Path.Combine(
            diagnosticsDirectory,
            $"synthetic-agent-benchmark-viewer-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmssfff}.html");
        await File.WriteAllTextAsync(viewerPath, viewerHtml, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        var process = Process.Start(new ProcessStartInfo(viewerPath) { UseShellExecute = true });
        if (process is null)
            throw new InvalidOperationException($"Could not open benchmark viewer: {viewerPath}");

        process.Dispose();
        Console.WriteLine($"Opened local report viewer for: {Path.GetFileName(reportPath)}");
        Console.WriteLine($"Viewer file: {viewerPath}");
    }

    private static string FindSolutionDirectory()
    {
        for (var directory = new DirectoryInfo(Environment.CurrentDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "AegisSupply.slnx")))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException(
            "Could not locate AegisSupply.slnx from the current directory; run the viewer from the solution directory.");
    }
}
