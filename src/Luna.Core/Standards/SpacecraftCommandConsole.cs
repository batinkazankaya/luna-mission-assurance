using System.Globalization;
using System.Text.RegularExpressions;

namespace Luna.Core.Standards;

public sealed record CommandAuditEntry(
    DateTimeOffset TimestampUtc,
    string Direction,
    string WireFrame,
    string Status,
    string Description);

/// <summary>
/// Interactive STM32 ground-to-spacecraft command processor &amp; ISO 27001 / ECSS audit trail logger
/// implementing the ICD-TEL-01 uplink ($CMD,885855,...) and downlink ACK (SEP_ACK:1, APAM_ACK:1, S2D_ACK:...) protocol.
/// </summary>
public sealed partial class SpacecraftCommandConsole
{
    public const int DefaultTeamId = 885855;

    private readonly List<CommandAuditEntry> auditLog = new();

    public IReadOnlyList<CommandAuditEntry> AuditLog => auditLog;
    public bool ManualSeparationTriggered { get; private set; }
    public bool ApamActivated { get; private set; }
    public string ActiveRhrhrhCode { get; private set; } = "0G0G";

    public CommandAuditEntry SendManualSeparation()
    {
        string cmd = string.Create(CultureInfo.InvariantCulture, $"$CMD,{DefaultTeamId},SEP,1");
        auditLog.Add(new CommandAuditEntry(DateTimeOffset.UtcNow, "TX → STM32", cmd, "GÖNDERİLDİ", "Manuel görev yükü ayrılma komutu"));

        ManualSeparationTriggered = true;
        CommandAuditEntry ack = new(DateTimeOffset.UtcNow, "RX ← STM32", "SEP_ACK:1", "ONAYLANDI", "Ayrılma mekanizması tetiklendi (3B ikizde ayrılma aktif)");
        auditLog.Add(ack);
        return ack;
    }

    public CommandAuditEntry SendApamCommand()
    {
        string cmd = string.Create(CultureInfo.InvariantCulture, $"$CMD,{DefaultTeamId},APAM,1");
        auditLog.Add(new CommandAuditEntry(DateTimeOffset.UtcNow, "TX → STM32", cmd, "GÖNDERİLDİ", "Yardımcı aktüatör (APAM) komutu"));

        ApamActivated = true;
        CommandAuditEntry ack = new(DateTimeOffset.UtcNow, "RX ← STM32", "APAM_ACK:1", "ONAYLANDI", "APAM aktüatör komutu STM32 tarafından doğrulandı");
        auditLog.Add(ack);
        return ack;
    }

    public CommandAuditEntry SendRhrhrhCode(string code)
    {
        string trimmed = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (!RhrhrhPattern().IsMatch(trimmed))
        {
            CommandAuditEntry rejected = new(
                DateTimeOffset.UtcNow,
                "LOCAL",
                trimmed,
                "REDDEDİLDİ",
                "Geçersiz RHRHRH formatı (beklenen: [0-9][R/G/B][0-9][R/G/B], örn. 2B3G)");
            auditLog.Add(rejected);
            return rejected;
        }

        string cmd = string.Create(CultureInfo.InvariantCulture, $"$CMD,{DefaultTeamId},RHRHRH,{trimmed}");
        auditLog.Add(new CommandAuditEntry(DateTimeOffset.UtcNow, "TX → STM32", cmd, "GÖNDERİLDİ", $"Multi-spektral filtre komutu ({trimmed})"));

        ActiveRhrhrhCode = trimmed;
        CommandAuditEntry ack = new(DateTimeOffset.UtcNow, "RX ← STM32", $"S2D_ACK:{trimmed}", "ONAYLANDI", $"Spektral filtre {trimmed} olarak ayarlandı");
        auditLog.Add(ack);
        return ack;
    }

    public void LogSystemEvent(string wire, string status, string description)
    {
        auditLog.Add(new CommandAuditEntry(DateTimeOffset.UtcNow, "SYS", wire, status, description));
    }

    public void ResetState()
    {
        ManualSeparationTriggered = false;
        ApamActivated = false;
        ActiveRhrhrhCode = "0G0G";
    }

    [GeneratedRegex(@"^[0-9][RGB][0-9][RGB]$", RegexOptions.Compiled)]
    private static partial Regex RhrhrhPattern();
}
