using System.IO.Ports;

namespace Luna.App.Controls;

/// <summary>
/// Clean dark modal dialog for optional STM32/LoRa physical COM port connection,
/// keeping the main dashboard completely clutter-free during SIL / Simulation workflows.
/// </summary>
internal sealed class SerialConnectionDialog : Form
{
    private readonly DarkComboBox portBox = new();
    private readonly DarkComboBox baudBox = new();
    private readonly Label hintLabel = new();

    public string? SelectedPort => portBox.SelectedItem as string;
    public int SelectedBaud => baudBox.SelectedItem is int b ? b : 115200;

    public SerialConnectionDialog(string? activePort)
    {
        Text = "STM32 / LoRa Seri Port Bağlantısı";
        Size = new Size(420, 250);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = ModernTheme.BgWindow;
        ForeColor = ModernTheme.TextPrimary;
        Font = new Font("Segoe UI", 9.5f);

        Label title = new()
        {
            Text = "Fiziksel STM32 / LoRa COM Bağlantısı",
            Location = new Point(22, 18),
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 11.5f),
            ForeColor = ModernTheme.TextPrimary
        };

        Label portLabel = new() { Text = "COM Port", Location = new Point(22, 58), AutoSize = true, ForeColor = ModernTheme.TextSecondary };
        portBox.Location = new Point(22, 80);
        portBox.Width = 170;

        Label baudLabel = new() { Text = "Baud Hızı (8N1)", Location = new Point(210, 58), AutoSize = true, ForeColor = ModernTheme.TextSecondary };
        baudBox.Location = new Point(210, 80);
        baudBox.Width = 170;
        baudBox.Items.AddRange(new object[] { 9600, 19200, 38400, 57600, 115200, 230400 });
        baudBox.SelectedItem = 115200;

        hintLabel.Location = new Point(22, 122);
        hintLabel.Size = new Size(360, 34);
        hintLabel.ForeColor = ModernTheme.TextMuted;
        hintLabel.Font = new Font("Segoe UI", 8.5f);

        ModernButton refreshBtn = new()
        {
            Text = "Yenile",
            Location = new Point(22, 166),
            Size = new Size(90, 34),
            Variant = ButtonVariant.Secondary
        };
        refreshBtn.Click += (_, _) => PopulatePorts(activePort);

        ModernButton cancelBtn = new()
        {
            Text = "Vazgeç",
            Location = new Point(196, 166),
            Size = new Size(88, 34),
            Variant = ButtonVariant.Secondary
        };
        cancelBtn.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        ModernButton connectBtn = new()
        {
            Text = "Bağlan",
            Location = new Point(292, 166),
            Size = new Size(90, 34),
            Variant = ButtonVariant.Primary
        };
        connectBtn.Click += (_, _) =>
        {
            if (SelectedPort == null)
            {
                hintLabel.Text = "Bağlı COM port bulunamadı. Ana ekrandan SIL CSV veya Simülasyon kullanabilirsiniz.";
                hintLabel.ForeColor = ModernTheme.AccentAmber;
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        };

        Controls.AddRange(new Control[] { title, portLabel, portBox, baudLabel, baudBox, hintLabel, refreshBtn, cancelBtn, connectBtn });
        PopulatePorts(activePort);
    }

    private void PopulatePorts(string? preferred)
    {
        portBox.Items.Clear();
        string[] ports = SerialPort.GetPortNames().OrderBy(n => n, StringComparer.Ordinal).ToArray();
        portBox.Items.AddRange(ports);
        if (preferred != null && portBox.Items.Contains(preferred))
        {
            portBox.SelectedItem = preferred;
        }
        else if (portBox.Items.Count > 0)
        {
            portBox.SelectedIndex = 0;
        }

        hintLabel.ForeColor = ModernTheme.TextMuted;
        hintLabel.Text = ports.Length == 0
            ? "Sistemde takılı COM port bulunamadı (ECSS SIL / Simülasyon modu kullanılabilir)."
            : $"{ports.Length} seri port algılandı · Protokol: ICD-TEL-01 (17 alan + CRC-16).";
    }
}
