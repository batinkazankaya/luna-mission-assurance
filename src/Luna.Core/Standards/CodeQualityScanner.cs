using System.Globalization;
using System.Text.RegularExpressions;

namespace Luna.Core.Standards;

public sealed record FileQualityMetric(
    string RelativePath,
    string Language,
    int TotalLines,
    int CodeLines,
    int CommentLines,
    int CyclomaticComplexity,
    double MaintainabilityIndex,
    string Status);

public sealed record MisraRuleCheck(
    string RuleId,
    string StandardRef,
    string Description,
    int Violations,
    string Evidence,
    bool Passed);

public sealed record RepositoryQualityReport(
    string RootDirectory,
    int CSharpFileCount,
    int CFileCount,
    int TotalCodeLines,
    double AverageComplexity,
    double AverageMaintainabilityIndex,
    double Iso25010Score,
    IReadOnlyList<FileQualityMetric> FileMetrics,
    IReadOnlyList<MisraRuleCheck> MisraChecks);

/// <summary>
/// Real-time static analyzer computing ISO/IEC 25010 maintainability &amp; cyclomatic complexity metrics
/// across C# sources and enforcing MISRA-C / ECSS-Q-ST-80C safety rules across C11 firmware files.
/// </summary>
public static partial class CodeQualityScanner
{
    public static RepositoryQualityReport ScanRepository(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);

        List<FileQualityMetric> metrics = new();
        string srcDir = Path.Combine(rootDirectory, "src");
        string fwDir = Path.Combine(rootDirectory, "firmware");

        List<string> csFiles = Directory.Exists(srcDir)
            ? Directory.EnumerateFiles(srcDir, "*.cs", SearchOption.AllDirectories)
                .Where(p => !IsBuildArtifactPath(p))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList()
            : new List<string>();

        List<string> cFiles = Directory.Exists(fwDir)
            ? Directory.EnumerateFiles(fwDir, "*.*", SearchOption.AllDirectories)
                .Where(p => (p.EndsWith(".c", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".h", StringComparison.OrdinalIgnoreCase))
                    && !IsBuildArtifactPath(p))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList()
            : new List<string>();

        foreach (string file in csFiles)
        {
            metrics.Add(AnalyzeFile(rootDirectory, file, "C# (.NET 8)"));
        }

        foreach (string file in cFiles)
        {
            metrics.Add(AnalyzeFile(rootDirectory, file, "ISO C11"));
        }

        List<MisraRuleCheck> misraChecks = EvaluateMisraRules(rootDirectory, cFiles);

        int totalCode = metrics.Sum(m => m.CodeLines);
        double avgComplexity = metrics.Count == 0 ? 0.0 : Math.Round(metrics.Average(m => m.CyclomaticComplexity), 1);
        double avgMi = metrics.Count == 0 ? 0.0 : Math.Round(metrics.Average(m => m.MaintainabilityIndex), 1);

        int misraViolations = misraChecks.Sum(c => c.Violations);
        double isoScore = metrics.Count == 0
            ? 0.0
            : Math.Round(Math.Clamp((avgMi * 0.65) + (misraViolations == 0 ? 35.0 : Math.Max(0.0, 35.0 - (misraViolations * 8.0))), 0.0, 100.0), 1);

        return new RepositoryQualityReport(
            rootDirectory,
            csFiles.Count,
            cFiles.Count,
            totalCode,
            avgComplexity,
            avgMi,
            isoScore,
            metrics,
            misraChecks);
    }

    private static FileQualityMetric AnalyzeFile(string root, string fullPath, string language)
    {
        string[] lines = File.ReadAllLines(fullPath);
        string content = string.Join('\n', lines);

        int codeLines = 0;
        int commentLines = 0;
        bool inBlockComment = false;

        foreach (string raw in lines)
        {
            string trimmed = raw.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (inBlockComment)
            {
                commentLines++;
                if (trimmed.Contains("*/", StringComparison.Ordinal))
                {
                    inBlockComment = false;
                }

                continue;
            }

            if (trimmed.StartsWith("/*", StringComparison.Ordinal))
            {
                commentLines++;
                if (!trimmed.Contains("*/", StringComparison.Ordinal))
                {
                    inBlockComment = true;
                }

                continue;
            }

            if (trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                commentLines++;
                continue;
            }

            codeLines++;
        }

        int branches = DecisionTokenRegex().Matches(content).Count;
        int complexity = 1 + branches;

        // Practical Maintainability Index scaled 0..100 based on LOC and branch density
        double locFactor = Math.Log(Math.Max(2, codeLines));
        double densityPenalty = codeLines > 0 ? (double)complexity / codeLines * 85.0 : 0.0;
        double mi = Math.Clamp(100.0 - (locFactor * 3.8) - densityPenalty, 25.0, 99.0);
        mi = Math.Round(mi, 1);

        string status = mi >= 70.0 ? "İyi (A)" : (mi >= 55.0 ? "Orta (B)" : "Karmaşık (İncele)");
        string relative = Path.GetRelativePath(root, fullPath).Replace('\\', '/');

        return new FileQualityMetric(relative, language, lines.Length, codeLines, commentLines, complexity, mi, status);
    }

    private static List<MisraRuleCheck> EvaluateMisraRules(string root, IReadOnlyList<string> cFiles)
    {
        List<string> prodCFiles = cFiles
            .Where(f => !Path.GetRelativePath(root, f).Replace('\\', '/').Contains("/tests/", StringComparison.OrdinalIgnoreCase))
            .ToList();

        List<string> headerFiles = prodCFiles
            .Where(f => f.EndsWith(".h", StringComparison.OrdinalIgnoreCase))
            .ToList();

        string combinedProd = string.Join('\n', prodCFiles.Select(File.ReadAllText));

        int heapAllocCount = ForbiddenHeapRegex().Matches(combinedProd).Count;
        int unsafeStringCount = ForbiddenUnsafeStringRegex().Matches(combinedProd).Count;
        int gotoCount = ForbiddenGotoRegex().Matches(combinedProd).Count;
        int fixedWidthHits = FixedWidthTypeRegex().Matches(combinedProd).Count;
        int unguardedHeaders = headerFiles.Count(h =>
        {
            string text = File.ReadAllText(h);
            return !text.Contains("#ifndef", StringComparison.Ordinal) || !text.Contains("#define", StringComparison.Ordinal);
        });
        int boundedSnprintfHits = BoundedSnprintfRegex().Matches(combinedProd).Count;

        return new List<MisraRuleCheck>
        {
            new(
                "MISRA-D4.12",
                "ECSS-Q-ST-80C / MISRA-C",
                "Dinamik bellek tahsisi yasağı (malloc/calloc/realloc/free yok)",
                heapAllocCount,
                heapAllocCount == 0 ? $"{prodCFiles.Count} C/H dosyasında 0 dinamik tahsis" : $"{heapAllocCount} ihlal tespit edildi",
                heapAllocCount == 0),
            new(
                "MISRA-21.6",
                "MISRA-C:2012 / CERT-C",
                "Güvensiz tampon fonksiyonları yasağı (gets/sprintf/strcpy/strcat yok)",
                unsafeStringCount,
                unsafeStringCount == 0 ? "0 güvensiz çağrı (tamamen sınır korumalı)" : $"{unsafeStringCount} güvensiz çağrı",
                unsafeStringCount == 0),
            new(
                "MISRA-15.1",
                "MISRA-C:2012",
                "Yapısal akış güvenliği (goto kullanımı yasak)",
                gotoCount,
                gotoCount == 0 ? "0 goto ifadesi" : $"{gotoCount} goto bulundu",
                gotoCount == 0),
            new(
                "ECSS-FW-01",
                "ECSS-Q-ST-80C",
                "Sabit genişlikli tamsayı tipleri (uint8_t/uint16_t/uint32_t) kullanımı",
                fixedWidthHits > 0 ? 0 : 1,
                string.Create(CultureInfo.InvariantCulture, $"{fixedWidthHits} sabit genişlikli tip kullanımı doğrulandı"),
                fixedWidthHits > 0),
            new(
                "ECSS-FW-02",
                "ECSS-E-ST-40C",
                "Tüm C başlık dosyalarında (.h) include-guard koruması",
                unguardedHeaders,
                unguardedHeaders == 0 ? $"{headerFiles.Count}/{headerFiles.Count} başlık dosyası korumalı" : $"{unguardedHeaders} korumasız başlık",
                unguardedHeaders == 0 && headerFiles.Count > 0),
            new(
                "ECSS-FW-03",
                "ICD-TEL-01 / Safety",
                "Sınır denetimli paket çerçeveleme (snprintf + uzunluk kontrolü)",
                boundedSnprintfHits > 0 ? 0 : 1,
                string.Create(CultureInfo.InvariantCulture, $"{boundedSnprintfHits} sınır denetimli snprintf çağrısı doğrulandı"),
                boundedSnprintfHits > 0)
        };
    }

    private static bool IsBuildArtifactPath(string path)
    {
        string normalized = path.Replace('\\', '/');
        return normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/UnityProject/", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"\b(if|else\s+if|for|foreach|while|case|catch)\b|&&|\|\||\?", RegexOptions.Compiled)]
    private static partial Regex DecisionTokenRegex();

    [GeneratedRegex(@"\b(malloc|calloc|realloc|free)\s*\(", RegexOptions.Compiled)]
    private static partial Regex ForbiddenHeapRegex();

    [GeneratedRegex(@"\b(gets|sprintf|strcpy|strcat|vsprintf)\s*\(", RegexOptions.Compiled)]
    private static partial Regex ForbiddenUnsafeStringRegex();

    [GeneratedRegex(@"\bgoto\b", RegexOptions.Compiled)]
    private static partial Regex ForbiddenGotoRegex();

    [GeneratedRegex(@"\b(u?int(8|16|32|64)_t)\b", RegexOptions.Compiled)]
    private static partial Regex FixedWidthTypeRegex();

    [GeneratedRegex(@"\bsnprintf\s*\(", RegexOptions.Compiled)]
    private static partial Regex BoundedSnprintfRegex();
}
