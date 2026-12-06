using System.Text;
using Luna.Core.Assurance;
using Luna.Core.Models;
using Luna.Core.Reporting;
using Luna.Core.Simulation;
using Luna.Core.Validation;

namespace Luna.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length >= 2 && string.Equals(args[0], "--generate-samples", StringComparison.OrdinalIgnoreCase))
        {
            GenerateSampleArtifacts(args[1]);
            return;
        }

        ApplicationConfiguration.Initialize();

        if (args.Length >= 2 && string.Equals(args[0], "--screenshots", StringComparison.OrdinalIgnoreCase))
        {
            CaptureUiScreenshots(args[1]);
            return;
        }

        using MissionForm mainForm = new();
        Application.Run(mainForm);
    }

    private static void CaptureUiScreenshots(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        using MissionForm form = new()
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-3000, -3000),
            ShowInTaskbar = false
        };
        form.CreateControl();
        form.Show();
        Application.DoEvents();

        void Snap(string fileName)
        {
            Application.DoEvents();
            using Bitmap bmp = new(form.ClientSize.Width, form.ClientSize.Height);
            form.DrawToBitmap(bmp, new Rectangle(Point.Empty, form.ClientSize));
            bmp.Save(Path.Combine(outputDirectory, fileName), System.Drawing.Imaging.ImageFormat.Png);
        }

        form.NavigateForCapture(0, MissionScenarioPreset.Normal, 10);
        Snap("01-pfd-ascent-nose-up.png");

        form.NavigateForCapture(0, MissionScenarioPreset.Normal, 46);
        Snap("02-pfd-separation-bank.png");

        form.NavigateForCapture(0, MissionScenarioPreset.Normal, 60);
        Snap("03-pfd-recovery-level.png");

        form.Close();
    }

    private static void GenerateSampleArtifacts(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        UTF8Encoding utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

        // Distinct 75-second, 850m apogee STM32 SIL mission profile so loading SIL CSV visibly differs from the 60s/650m simulator
        FaultInjectionConfig silNormalCfg = new()
        {
            DurationSeconds = 75,
            PeakAltitudeM = 850.0,
            IncludeCrc = true,
            ActiveFaults = MissionFaults.None
        };
        IReadOnlyList<TelemetryPacket> normalPackets = MissionSimulator.Simulate(silNormalCfg);
        File.WriteAllText(
            Path.Combine(outputDirectory, "sil_normal_mission.csv"),
            "# Luna STM32 SIL Normal Telemetry Stream (75s / 850m Apogee, ICD-TEL-01 v2.0)\n" + ReplayCsvService.BuildRawTelemetryCsv(normalPackets, includeCrc: true),
            utf8NoBom);

        FaultInjectionConfig silFaultCfg = new()
        {
            DurationSeconds = 75,
            PeakAltitudeM = 850.0,
            TargetPacketIndex = 18,
            IncludeCrc = true,
            ActiveFaults = MissionFaults.PacketLoss
                | MissionFaults.CrcMismatch
                | MissionFaults.TemperatureSensorFault
                | MissionFaults.BaroGpsAltitudeMismatch
                | MissionFaults.BatteryCritical
                | MissionFaults.OnboardErrorFlag
        };
        IReadOnlyList<TelemetryPacket> faultPackets = MissionSimulator.Simulate(silFaultCfg);
        File.WriteAllText(
            Path.Combine(outputDirectory, "sil_fault_mission.csv"),
            "# Luna STM32 SIL Multi-Fault Telemetry Stream (75s / 850m Apogee, ICD-TEL-01 v2.0)\n" + ReplayCsvService.BuildRawTelemetryCsv(faultPackets, includeCrc: true),
            utf8NoBom);

        MissionValidationSummary summary = TelemetryValidator.ValidateMission(faultPackets, "STM32 SIL Çoklu Arıza (75s / 850m)");
        IReadOnlyList<TraceabilityRecord> rtm = VerificationEngine.RunVerificationSuite();
        IReadOnlyList<RiskItem> risks = RiskAndSprManager.GetDefaultFmecaRegister();
        List<SoftwareProblemReport> sprs = RiskAndSprManager.GenerateSprsFromValidation(summary);
        MissionQualityMetrics metrics = MissionScoreCalculator.Calculate(summary, rtm);

        string html = HtmlReportGenerator.Generate(faultPackets, summary, rtm, risks, sprs, metrics);
        File.WriteAllText(Path.Combine(outputDirectory, "luna-sample-verification-report.html"), html, utf8NoBom);

        string json = JsonReportExporter.Serialize(summary, rtm, risks, sprs, metrics);
        File.WriteAllText(Path.Combine(outputDirectory, "luna-sample-audit.json"), json, utf8NoBom);
    }
}
