using System.Globalization;
using System.Net;
using System.Text;
using Luna.Core.Assurance;
using Luna.Core.Models;

namespace Luna.Core.Reporting;

/// <summary>
/// Generates a standalone, print-to-PDF-ready HTML ECSS/ISO Mission Verification &amp; Quality Assurance Report.
/// </summary>
public static class HtmlReportGenerator
{
    public static string Generate(
        IReadOnlyList<TelemetryPacket> packets,
        MissionValidationSummary summary,
        IReadOnlyList<TraceabilityRecord> rtmRecords,
        IReadOnlyList<RiskItem> risks,
        IReadOnlyList<SoftwareProblemReport> sprs,
        MissionQualityMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(packets);
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentNullException.ThrowIfNull(rtmRecords);
        ArgumentNullException.ThrowIfNull(risks);
        ArgumentNullException.ThrowIfNull(sprs);
        ArgumentNullException.ThrowIfNull(metrics);

        StringBuilder sb = new(16384);
        string generatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"tr\">");
        sb.AppendLine("<head>");
        sb.AppendLine("  <meta charset=\"UTF-8\">");
        sb.AppendLine("  <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
        sb.AppendLine("  <title>Luna | ECSS Görev Güvence ve Doğrulama Raporu</title>");
        sb.AppendLine("  <style>");
        sb.AppendLine("    :root { --bg:#090a0f; --card:#12151e; --border:#232838; --ink:#f8fafc; --muted:#9ca3af; --accent:#3b82f6; --accent-soft:#60a5fa; --warn:#f59e0b; --err:#f43f5e; --ok:#10b981; }");
        sb.AppendLine("    * { box-sizing:border-box; }");
        sb.AppendLine("    body { margin:0; padding:32px; font-family:'Segoe UI',system-ui,sans-serif; background:var(--bg); color:var(--ink); line-height:1.5; }");
        sb.AppendLine("    .container { max-width:1120px; margin:0 auto; }");
        sb.AppendLine("    header { background:var(--card); border:1px solid var(--border); border-radius:12px; padding:24px 28px; margin-bottom:24px; display:flex; justify-content:space-between; align-items:center; flex-wrap:wrap; gap:16px; }");
        sb.AppendLine("    .eyebrow { color:var(--accent); font-size:12px; letter-spacing:2px; font-weight:700; text-transform:uppercase; }");
        sb.AppendLine("    h1 { margin:4px 0 6px; font-size:24px; }");
        sb.AppendLine("    h2 { margin:28px 0 12px; font-size:18px; border-left:4px solid var(--accent); padding-left:10px; }");
        sb.AppendLine("    .meta { color:var(--muted); font-size:13px; }");
        sb.AppendLine("    .score-pill { background:rgba(59,130,246,0.14); border:1px solid var(--accent); color:var(--accent-soft); padding:12px 20px; border-radius:10px; text-align:center; }");
        sb.AppendLine("    .score-pill strong { display:block; font-size:28px; line-height:1.1; }");
        sb.AppendLine("    .grid { display:grid; grid-template-columns:repeat(auto-fit,minmax(170px,1fr)); gap:12px; margin-bottom:20px; }");
        sb.AppendLine("    .kpi { background:var(--card); border:1px solid var(--border); border-radius:10px; padding:14px 16px; }");
        sb.AppendLine("    .kpi .label { color:var(--muted); font-size:12px; text-transform:uppercase; }");
        sb.AppendLine("    .kpi .val { font-size:22px; font-weight:700; margin-top:4px; }");
        sb.AppendLine("    .chart-box { background:var(--card); border:1px solid var(--border); border-radius:10px; padding:16px; margin-bottom:20px; }");
        sb.AppendLine("    table { width:100%; border-collapse:collapse; background:var(--card); border:1px solid var(--border); border-radius:10px; overflow:hidden; font-size:13px; margin-bottom:20px; }");
        sb.AppendLine("    th, td { padding:10px 12px; text-align:left; border-bottom:1px solid var(--border); }");
        sb.AppendLine("    th { background:#1a1e2b; color:var(--muted); font-weight:600; }");
        sb.AppendLine("    .badge { display:inline-block; padding:2px 8px; border-radius:999px; font-size:11px; font-weight:700; }");
        sb.AppendLine("    .pass { background:rgba(34,197,94,0.16); color:#4ade80; }");
        sb.AppendLine("    .fail { background:rgba(239,68,68,0.18); color:#f87171; }");
        sb.AppendLine("    .warn { background:rgba(245,158,11,0.18); color:#fbbf24; }");
        sb.AppendLine("    .footer { margin-top:32px; color:var(--muted); font-size:12px; text-align:center; border-top:1px solid var(--border); padding-top:16px; }");
        sb.AppendLine("    @media print { body { background:#fff; color:#111; padding:12px; } header,.kpi,.chart-box,table { background:#fff; color:#111; border-color:#ccc; } th { background:#eef2f7; color:#111; } .meta,.kpi .label,.footer { color:#444; } .score-pill { color:#065f46; border-color:#065f46; } }");
        sb.AppendLine("  </style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine("<div class=\"container\">");

        sb.AppendLine("  <header>");
        sb.AppendLine("    <div>");
        sb.AppendLine("      <div class=\"eyebrow\">LUNA SPACE MISSION ASSURANCE PLATFORM · ECSS-E-ST-40C / ECSS-Q-ST-80C</div>");
        sb.AppendLine("      <h1>Görev Doğrulama ve Yazılım Kalite Güvence Raporu</h1>");
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"      <div class=\"meta\">Senaryo: <strong>{Encode(summary.ScenarioName)}</strong> · Tarih: {generatedAt} · Standartlar: ECSS-E-ST-40C, ECSS-Q-ST-80C, ISO 29148, ISO 29119, ISO 25010</div>");
        sb.AppendLine("    </div>");
        sb.AppendLine("    <div class=\"score-pill\">");
        sb.AppendLine(CultureInfo.InvariantCulture, $"      <strong>{metrics.OverallAssuranceScore:F1} / 100</strong>");
        sb.AppendLine(CultureInfo.InvariantCulture, $"      <span>{Encode(metrics.Grade)}</span>");
        sb.AppendLine("    </div>");
        sb.AppendLine("  </header>");

        sb.AppendLine("  <div class=\"grid\">");
        AppendKpi(sb, "Toplam Paket", summary.TotalPackets.ToString(CultureInfo.InvariantCulture));
        AppendKpi(sb, "Anomalili Paket", summary.AnomalousPackets.ToString(CultureInfo.InvariantCulture));
        AppendKpi(sb, "Kayıp Paket", summary.MissingPacketCount.ToString(CultureInfo.InvariantCulture));
        AppendKpi(sb, "CRC-16 Hatası", summary.CrcErrorCount.ToString(CultureInfo.InvariantCulture));
        AppendKpi(sb, "Azami İrtifa", string.Create(CultureInfo.InvariantCulture, $"{summary.MaxAltitudeM:F1} m"));
        AppendKpi(sb, "En Düşük Pil", string.Create(CultureInfo.InvariantCulture, $"{summary.MinBatteryVoltageV:F2} V"));
        sb.AppendLine("  </div>");

        sb.AppendLine("  <h2>1. ISO/IEC 25010 &amp; ECSS-Q-ST-80C Kalite Skorlaması</h2>");
        sb.AppendLine("  <div class=\"grid\">");
        AppendKpi(sb, "Güvenilirlik (Reliability)", string.Create(CultureInfo.InvariantCulture, $"%{metrics.ReliabilityScore:F1}"));
        AppendKpi(sb, "Veri Bütünlüğü (Integrity)", string.Create(CultureInfo.InvariantCulture, $"%{metrics.IntegrityScore:F1}"));
        AppendKpi(sb, "Zamanlama (Timeliness)", string.Create(CultureInfo.InvariantCulture, $"%{metrics.TimelinessScore:F1}"));
        AppendKpi(sb, "Sensör Tutarlılığı", string.Create(CultureInfo.InvariantCulture, $"%{metrics.SensorPlausibilityScore:F1}"));
        AppendKpi(sb, "Doğrulama Kapsamı (RTM)", string.Create(CultureInfo.InvariantCulture, $"%{metrics.VerificationCoveragePercent:F1}"));
        sb.AppendLine("  </div>");

        sb.AppendLine("  <h2>2. Telemetri Uçuş Profili (Barometrik İrtifa vs. GPS İrtifa)</h2>");
        sb.AppendLine("  <div class=\"chart-box\">");
        sb.AppendLine(BuildAltitudeSvg(packets));
        sb.AppendLine("  </div>");

        sb.AppendLine("  <h2>3. Tespit Edilen Anomaliler ve Yazılım Problem Kayıtları (ECSS-Q-ST-80C SPR/NCR)</h2>");
        if (sprs.Count == 0)
        {
            sb.AppendLine("  <p><span class=\"badge pass\">TEMİZ</span> Bu görev oturumunda herhangi bir telemetri anomalisi veya uygunsuzluk tespit edilmedi.</p>");
        }
        else
        {
            sb.AppendLine("  <table>");
            sb.AppendLine("    <thead><tr><th>SPR ID</th><th>Kural</th><th>Gereksinim</th><th>Şiddet</th><th>Açıklama</th><th>Önerilen Düzeltici Faaliyet</th><th>Durum</th></tr></thead>");
            sb.AppendLine("    <tbody>");
            foreach (SoftwareProblemReport spr in sprs)
            {
                string badgeClass = spr.Severity >= AnomalySeverity.Major ? "fail" : "warn";
                sb.AppendLine("      <tr>");
                sb.AppendLine(CultureInfo.InvariantCulture, $"        <td><strong>{Encode(spr.SprId)}</strong></td>");
                sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(spr.RuleId)}</td>");
                sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(spr.RequirementId)}</td>");
                sb.AppendLine(CultureInfo.InvariantCulture, $"        <td><span class=\"badge {badgeClass}\">{Encode(spr.Severity.ToString())}</span></td>");
                sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(spr.Description)}</td>");
                sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(spr.CorrectiveAction)}</td>");
                sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(RiskAndSprManager.GetStatusLabel(spr.Status))}</td>");
                sb.AppendLine("      </tr>");
            }

            sb.AppendLine("    </tbody>");
            sb.AppendLine("  </table>");
        }

        sb.AppendLine("  <h2>4. Gereksinim–Test İzlenebilirlik Matrisi (ISO/IEC/IEEE 29148 &amp; 29119 RTM)</h2>");
        sb.AppendLine("  <table>");
        sb.AppendLine("    <thead><tr><th>Gereksinim ID</th><th>Başlık</th><th>Standart</th><th>Test ID</th><th>Yöntem</th><th>Beklenen</th><th>Gözlenen</th><th>Sonuç</th></tr></thead>");
        sb.AppendLine("    <tbody>");
        foreach (TraceabilityRecord rec in rtmRecords)
        {
            string badge = rec.Passed ? "<span class=\"badge pass\">GEÇTİ</span>" : "<span class=\"badge fail\">BAŞARISIZ</span>";
            sb.AppendLine("      <tr>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td><strong>{Encode(rec.RequirementId)}</strong></td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(rec.RequirementTitle)}</td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(rec.StandardReference)}</td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(rec.TestCaseId)}</td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(rec.VerificationMethod)}</td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(rec.ExpectedResult)}</td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(rec.ObservedResult)}</td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{badge}</td>");
            sb.AppendLine("      </tr>");
        }

        sb.AppendLine("    </tbody>");
        sb.AppendLine("  </table>");

        sb.AppendLine("  <h2>5. Yazılım Risk ve Tehlike Analizi Matrisi (ECSS-Q-ST-80C FMECA)</h2>");
        sb.AppendLine("  <table>");
        sb.AppendLine("    <thead><tr><th>Risk ID</th><th>Alt Sistem</th><th>Tehlike Tanımı</th><th>Kritiklik</th><th>Skor</th><th>Azaltma Önlemi</th><th>Gereksinim</th></tr></thead>");
        sb.AppendLine("    <tbody>");
        foreach (RiskItem risk in risks)
        {
            string badgeClass = risk.RiskScore >= 12 ? "fail" : (risk.RiskScore >= 6 ? "warn" : "pass");
            sb.AppendLine("      <tr>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td><strong>{Encode(risk.RiskId)}</strong></td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(risk.Subsystem)}</td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(risk.HazardDescription)}</td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(risk.Criticality.ToString())}</td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td><span class=\"badge {badgeClass}\">{risk.RiskScore} ({Encode(risk.RiskLevel)})</span></td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(risk.MitigationStrategy)}</td>");
            sb.AppendLine(CultureInfo.InvariantCulture, $"        <td>{Encode(risk.LinkedRequirementId)}</td>");
            sb.AppendLine("      </tr>");
        }

        sb.AppendLine("    </tbody>");
        sb.AppendLine("  </table>");

        sb.AppendLine("  <div class=\"footer\">İstanbul Kültür Üniversitesi · Software Development with Standards · Luna Takımı (Huriye Kayadelen, Tuba Nazlı İpekyüz, Kübra Öyküm Aydın, Batın Kazankaya)</div>");
        sb.AppendLine("</div>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");

        return sb.ToString();
    }

    private static void AppendKpi(StringBuilder sb, string label, string value)
    {
        sb.AppendLine("    <div class=\"kpi\">");
        sb.AppendLine(CultureInfo.InvariantCulture, $"      <div class=\"label\">{Encode(label)}</div>");
        sb.AppendLine(CultureInfo.InvariantCulture, $"      <div class=\"val\">{Encode(value)}</div>");
        sb.AppendLine("    </div>");
    }

    private static string BuildAltitudeSvg(IReadOnlyList<TelemetryPacket> packets)
    {
        TelemetryPacket[] valid = packets.Where(p => p.IsStructurallyValid).OrderBy(p => p.TimeSeconds).ToArray();
        if (valid.Length < 2)
        {
            return "<p style=\"color:#9fb4cb\">Grafik için yeterli geçerli telemetri paketi bulunmuyor.</p>";
        }

        const double width = 1040;
        const double height = 220;
        const double padL = 48;
        const double padR = 16;
        const double padT = 16;
        const double padB = 28;
        double plotW = width - padL - padR;
        double plotH = height - padT - padB;

        double minT = valid.First().TimeSeconds;
        double maxT = Math.Max(minT + 1, valid.Last().TimeSeconds);
        double maxAlt = Math.Max(10.0, valid.Max(p => Math.Max(p.AltitudeM, p.GpsAltitudeM)) * 1.1);

        string ToPoints(Func<TelemetryPacket, double> selector)
        {
            return string.Join(" ", valid.Select(p =>
            {
                double x = padL + ((p.TimeSeconds - minT) / (maxT - minT) * plotW);
                double y = padT + plotH - (Math.Clamp(selector(p), 0, maxAlt) / maxAlt * plotH);
                return string.Create(CultureInfo.InvariantCulture, $"{x:F1},{y:F1}");
            }));
        }

        string baroLine = ToPoints(p => p.AltitudeM);
        string gpsLine = ToPoints(p => p.GpsAltitudeM);

        StringBuilder svg = new(2048);
        svg.Append(CultureInfo.InvariantCulture, $"<svg viewBox=\"0 0 {width} {height}\" style=\"width:100%;height:auto;display:block;\">");
        svg.Append(CultureInfo.InvariantCulture, $"<rect x=\"{padL}\" y=\"{padT}\" width=\"{plotW}\" height=\"{plotH}\" fill=\"#0d0f16\" stroke=\"#232838\"/>");
        svg.Append(CultureInfo.InvariantCulture, $"<polyline fill=\"none\" stroke=\"#3b82f6\" stroke-width=\"2.5\" points=\"{baroLine}\"/>");
        svg.Append(CultureInfo.InvariantCulture, $"<polyline fill=\"none\" stroke=\"#818cf8\" stroke-width=\"1.8\" stroke-dasharray=\"5,4\" points=\"{gpsLine}\"/>");
        svg.Append(CultureInfo.InvariantCulture, $"<text x=\"{padL + 8}\" y=\"{padT + 18}\" fill=\"#60a5fa\" font-size=\"12\">— Barometrik İrtifa (BMP280)</text>");
        svg.Append(CultureInfo.InvariantCulture, $"<text x=\"{padL + 210}\" y=\"{padT + 18}\" fill=\"#818cf8\" font-size=\"12\">--- GPS İrtifa</text>");
        svg.Append(CultureInfo.InvariantCulture, $"<text x=\"6\" y=\"{padT + 12}\" fill=\"#9fb4cb\" font-size=\"11\">{maxAlt:F0}m</text>");
        svg.Append(CultureInfo.InvariantCulture, $"<text x=\"18\" y=\"{padT + plotH}\" fill=\"#9fb4cb\" font-size=\"11\">0m</text>");
        svg.Append(CultureInfo.InvariantCulture, $"<text x=\"{padL}\" y=\"{height - 6}\" fill=\"#9fb4cb\" font-size=\"11\">{minT:F0}s</text>");
        svg.Append(CultureInfo.InvariantCulture, $"<text x=\"{width - 42}\" y=\"{height - 6}\" fill=\"#9fb4cb\" font-size=\"11\">{maxT:F0}s</text>");
        svg.Append("</svg>");
        return svg.ToString();
    }

    private static string Encode(string value)
    {
        return WebUtility.HtmlEncode(value ?? string.Empty);
    }
}
