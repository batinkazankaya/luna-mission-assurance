using System.Globalization;
using Luna.Core.Models;

namespace Luna.Core.Assurance;

/// <summary>
/// Manages ECSS-Q-ST-80C FMECA Risk Register and Software Problem Reports (SPR / NCR).
/// </summary>
public static class RiskAndSprManager
{
    public static IReadOnlyList<RiskItem> GetDefaultFmecaRegister()
    {
        return new List<RiskItem>
        {
            new(
                "RSK-001",
                "LoRa Telemetri",
                "Uçuş sırasında kablosuz paket kaybı nedeniyle kritik irtifa veya ayrılma bilgisinin kaçırılması",
                CriticalityCategory.CategoryC,
                4,
                4,
                "Sıra numarası boşluk tespiti (VAL-01), paket kaybı sayacı ve görev sonu yeniden oynatma kaydı",
                "REQ-VAL-001"),
            new(
                "RSK-002",
                "Seri / LoRa Bağlantı",
                "RF gürültüsü kaynaklı bit bozulmasının yanlış sensör verisi olarak işlenmesi",
                CriticalityCategory.CategoryB,
                3,
                5,
                "STM32 ve yer istasyonunda ortak CRC-16/CCITT-FALSE (0x1021) doğrulaması (VAL-05)",
                "REQ-VAL-005"),
            new(
                "RSK-003",
                "BMP280 Barometre",
                "Sıcaklık veya basınç sensörü arızası ile hatalı irtifa hesaplanması",
                CriticalityCategory.CategoryB,
                3,
                4,
                "Sensör çalışma aralığı denetimi (VAL-06/07) ve GPS irtifası ile çapraz doğrulama (VAL-08)",
                "REQ-VAL-008"),
            new(
                "RSK-004",
                "Güç Alt Sistemi",
                "2S LiPo pil geriliminin kritik eşiğin (<6.0 V) altına düşerek STM32 resetine yol açması",
                CriticalityCategory.CategoryB,
                2,
                5,
                "İki kademeli gerilim uyarısı (6.6 V uyarı / 6.0 V kritik) ve anlık alarm (VAL-10)",
                "REQ-VAL-010"),
            new(
                "RSK-005",
                "İletişim Zamanlama",
                "Yüksek telemetri gecikmesi (>500 ms) nedeniyle dijital ikizin gerçek zamanlı takibi kaybetmesi",
                CriticalityCategory.CategoryC,
                3,
                3,
                "Paket varış gecikme eşiği denetimi (VAL-03) ve zaman damgalı yeniden oynatma tamponu",
                "REQ-VAL-003"),
            new(
                "RSK-006",
                "Ayrıştırıcı Güvenliği",
                "Hatalı biçimlendirilmiş veya aşırı uzun seri satırların yer istasyonunu kilitlemesi",
                CriticalityCategory.CategoryC,
                3,
                4,
                "Maksimum satır sınırı (2048 bayt), NaN/Infinity filtresi ve güvenli TryParse koruması (VAL-04)",
                "REQ-VAL-004"),
            new(
                "RSK-007",
                "Uçuş Yazılımı (STM32)",
                "Gömülü sensör başlatma veya görev yükü ayrılma hatasının yer istasyonuna bildirilmemesi",
                CriticalityCategory.CategoryB,
                2,
                4,
                "STM32 HataKodu bayrağının her pakette izlenmesi ve otomatik SPR kaydı üretimi (VAL-11)",
                "REQ-VAL-011"),
            new(
                "RSK-008",
                "Dijital İkiz (Unity)",
                "Unity 3B oynatıcısının beklenmedik kapanması veya bozuk yönelim verisi alması",
                CriticalityCategory.CategoryD,
                2,
                2,
                "Bağımsız alt süreç izolasyonu, geçersiz paketlerin 3B sahneye iletilmemesi ve 2B yedek profil",
                "REQ-TWN-001")
        };
    }

    public static List<SoftwareProblemReport> GenerateSprsFromValidation(MissionValidationSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);

        List<SoftwareProblemReport> reports = new();
        int counter = 1;

        foreach (PacketValidationResult packetResult in summary.PacketResults)
        {
            foreach (ValidationIssue issue in packetResult.Issues)
            {
                reports.Add(new SoftwareProblemReport
                {
                    SprId = string.Create(CultureInfo.InvariantCulture, $"SPR-{counter:000}"),
                    DetectedAtUtc = DateTimeOffset.UtcNow,
                    PacketNumber = packetResult.PacketNumber,
                    RuleId = issue.RuleId,
                    RequirementId = issue.RequirementId,
                    Severity = issue.Severity,
                    Description = string.Create(
                        CultureInfo.InvariantCulture,
                        $"Paket #{packetResult.PacketNumber} ({packetResult.TimeSeconds} sn): {issue.Message}"),
                    CorrectiveAction = RecommendAction(issue.RuleId),
                    Status = SprStatus.Open
                });
                counter++;
            }
        }

        return reports;
    }

    public static bool AdvanceStatus(SoftwareProblemReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        if (report.Status == SprStatus.VerifiedClosed)
        {
            return false;
        }

        report.Status = report.Status switch
        {
            SprStatus.Open => SprStatus.Investigating,
            SprStatus.Investigating => SprStatus.Resolved,
            SprStatus.Resolved => SprStatus.VerifiedClosed,
            _ => SprStatus.VerifiedClosed
        };

        return true;
    }

    public static string GetStatusLabel(SprStatus status)
    {
        return status switch
        {
            SprStatus.Open => "Açık",
            SprStatus.Investigating => "İnceleniyor",
            SprStatus.Resolved => "Çözüldü",
            SprStatus.VerifiedClosed => "Doğrulandı / Kapalı",
            _ => "Bilinmiyor"
        };
    }

    private static string RecommendAction(string ruleId)
    {
        return ruleId switch
        {
            "VAL-01" => "LoRa anten kazancını, RSSI/SNR değerlerini ve paket tekrar iletim aralığını kontrol edin.",
            "VAL-02" => "Alıcı tampon sıralama mekanizmasını ve UART kesme önceliklerini doğrulayın.",
            "VAL-03" => "LoRa yayılma faktörünü (SF) ve seri port okuma periyodunu optimize edin.",
            "VAL-04" => "UART baud hızı eşleşmesini (115200 8N1) ve hat sonu çerçevelemesini kontrol edin.",
            "VAL-05" => "RF parazit kaynağını inceleyin; bozuk çerçeveyi 3B ikiz ve kayıttan izole edin.",
            "VAL-06" => "BMP280 I2C bağlantısını ve sıcaklık kalibrasyon katsayılarını doğrulayın.",
            "VAL-07" => "BMP280 basınç sensörü port tıkanıklığını ve kalibrasyon verilerini kontrol edin.",
            "VAL-08" => "GPS uydu kilidini (HDOP) ve barometrik QNH sıfırlama referansını kontrol edin.",
            "VAL-09" => "İrtifa türev filtresini (Kalman/medyan) ve sensör örnekleme frekansını doğrulayın.",
            "VAL-10" => "2S LiPo pil hücre gerilimlerini ölçün; görev öncesi tam şarjlı bataryaya geçin.",
            "VAL-11" => "STM32 gömülü hata kodu bitlerini ICD-TEL-01 tablosuna göre inceleyin.",
            _ => "Anomaliyi inceleyip ilgili gereksinim doğrulama testini tekrarlayın."
        };
    }
}
