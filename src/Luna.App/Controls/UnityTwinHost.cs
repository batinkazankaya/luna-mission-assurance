using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Luna.App.Controls;

/// <summary>
/// Embeds the standalone Unity 3D digital twin executable (Unity3D/LunaTwin.exe)
/// inside a WinForms panel and streams live or saved replay telemetry frames.
/// </summary>
internal sealed class UnityTwinHost : Panel
{
    private delegate bool EnumWindowProc(IntPtr window, IntPtr state);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool EnumChildWindows(IntPtr parent, EnumWindowProc callback, IntPtr state);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool MoveWindow(IntPtr window, int x, int y, int width, int height, bool repaint);

    private readonly System.Windows.Forms.Timer startupTimer = new() { Interval = 150 };
    private readonly Stopwatch startupWatch = new();
    private readonly Label statusLabel = new();

    private Process? playerProcess;
    private IntPtr playerWindow;
    private string? liveFilePath;

    public event Action<bool>? LiveStarted;

    public bool SupportsLive => liveFilePath != null && playerProcess != null;
    public bool IsReady => playerWindow != IntPtr.Zero;

    public UnityTwinHost()
    {
        Dock = DockStyle.Fill;
        BackColor = ModernTheme.BgCard;
        statusLabel.Text = "Unity 3B Dijital İkiz hazır.\nBaşlatmak için 'Unity 3B Başlat' düğmesine tıklayın.";
        statusLabel.ForeColor = ModernTheme.TextSecondary;
        statusLabel.Font = new Font("Segoe UI", 9.5f);
        statusLabel.TextAlign = ContentAlignment.MiddleCenter;
        statusLabel.Dock = DockStyle.Fill;
        Controls.Add(statusLabel);

        startupTimer.Tick += (_, _) => CheckPlayerWindow();
        Resize += (_, _) => ResizePlayerWindow();
        VisibleChanged += (_, _) => ResizePlayerWindow();
    }

    public void StartLive()
    {
        if (SupportsLive)
        {
            return;
        }

        StopPlayer();
        liveFilePath = Path.Combine(Path.GetTempPath(), $"LunaTwin-{Guid.NewGuid():N}.txt");
        StartPlayer($"-lunaLive \"{liveFilePath}\"", isLive: true);
    }

    public void PlaySaved(string csvPath)
    {
        StopPlayer();
        StartPlayer($"-lunaReplay \"{csvPath}\"", isLive: false);
    }

    public void ShowFrame(double time, double altitude, double pitch, double roll, double yaw)
    {
        if (!SupportsLive)
        {
            return;
        }

        string line = string.Create(
            CultureInfo.InvariantCulture,
            $"{time:R},{altitude:R},{pitch:R},{roll:R},{yaw:R}");
        PublishLiveLine(line);
    }

    public void ClearFrame()
    {
        if (!SupportsLive)
        {
            return;
        }

        PublishLiveLine(string.Empty);
    }

    public void StopPlayer()
    {
        startupTimer.Stop();
        startupWatch.Reset();
        playerWindow = IntPtr.Zero;

        Process? running = playerProcess;
        playerProcess = null;

        if (running != null)
        {
            try
            {
                if (!running.HasExited)
                {
                    running.Kill(entireProcessTree: true);
                    running.WaitForExit(1000);
                }
            }
            catch (InvalidOperationException)
            {
                // Already exited.
            }
            catch (Win32Exception)
            {
                // Process handle no longer accessible.
            }
            finally
            {
                running.Dispose();
            }
        }

        DeleteLiveFile();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopPlayer();
            startupTimer.Dispose();
            statusLabel.Dispose();
        }

        base.Dispose(disposing);
    }

    private void StartPlayer(string modeArguments, bool isLive)
    {
        string? executable = FindUnityPlayerPath();
        if (executable == null)
        {
            DeleteLiveFile();
            statusLabel.Text =
                "Unity 3B oynatıcısı (Unity3D\\LunaTwin.exe) bulunamadı.\n" +
                "2B uçuş profili, telemetri doğrulama ve raporlama tam işlevsel olarak çalışır.\n" +
                "3B görünüm için UnityProject/Assets/Scenes/Scene3D.unity sahnesini Unity3D\\LunaTwin.exe olarak derleyin.";
            statusLabel.Visible = true;
            if (isLive)
            {
                LiveStarted?.Invoke(false);
            }

            return;
        }

        statusLabel.Text = "Unity 3B Dijital İkiz yükleniyor...";
        statusLabel.Visible = true;

        try
        {
            playerProcess = Process.Start(new ProcessStartInfo
            {
                FileName = executable,
                Arguments = $"-parentHWND {Handle} {modeArguments}",
                WorkingDirectory = Path.GetDirectoryName(executable) ?? AppContext.BaseDirectory,
                UseShellExecute = false
            });
            startupWatch.Restart();
            startupTimer.Start();
        }
        catch (Exception ex) when (ex is IOException or Win32Exception)
        {
            DeleteLiveFile();
            statusLabel.Text = $"Unity 3B oynatıcı başlatılamadı: {ex.Message}";
            statusLabel.Visible = true;
            if (isLive)
            {
                LiveStarted?.Invoke(false);
            }
        }
    }

    private void CheckPlayerWindow()
    {
        if (playerProcess == null || playerProcess.HasExited)
        {
            StopPlayer();
            statusLabel.Text = "Unity 3B oturumu sona erdi.";
            statusLabel.Visible = true;
            LiveStarted?.Invoke(false);
            return;
        }

        uint targetPid = (uint)playerProcess.Id;
        IntPtr found = IntPtr.Zero;
        EnumChildWindows(Handle, (child, state) =>
        {
            _ = GetWindowThreadProcessId(child, out uint pid);
            if (pid == targetPid)
            {
                found = child;
                return false;
            }

            return true;
        }, IntPtr.Zero);

        if (found != IntPtr.Zero)
        {
            playerWindow = found;
            startupTimer.Stop();
            statusLabel.Visible = false;
            ResizePlayerWindow();
            LiveStarted?.Invoke(true);
            return;
        }

        if (startupWatch.Elapsed.TotalSeconds > 12)
        {
            startupTimer.Stop();
            statusLabel.Text = "Unity 3B penceresi zaman aşımına uğradı.";
            statusLabel.Visible = true;
            LiveStarted?.Invoke(false);
        }
    }

    private void ResizePlayerWindow()
    {
        if (playerWindow != IntPtr.Zero && Visible && Width > 0 && Height > 0)
        {
            _ = MoveWindow(playerWindow, 0, 0, Width, Height, repaint: true);
        }
    }

    private void PublishLiveLine(string line)
    {
        if (string.IsNullOrEmpty(liveFilePath))
        {
            return;
        }

        try
        {
            File.WriteAllText(liveFilePath, line, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (IOException)
        {
            // Unity may briefly lock the file while reading the previous frame.
        }
    }

    private void DeleteLiveFile()
    {
        if (string.IsNullOrEmpty(liveFilePath))
        {
            return;
        }

        try
        {
            if (File.Exists(liveFilePath))
            {
                File.Delete(liveFilePath);
            }
        }
        catch (IOException)
        {
            // Ignore temp cleanup race.
        }

        liveFilePath = null;
    }

    private static string? FindUnityPlayerPath()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        for (int depth = 0; depth < 6 && current != null; depth++)
        {
            string candidate = Path.Combine(current.FullName, "Unity3D", "LunaTwin.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return null;
    }
}
