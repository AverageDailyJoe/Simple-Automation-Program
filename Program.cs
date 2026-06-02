using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;

class Program
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new AutomationGuiForm());
    }
}

public class AutomationGuiForm : Form
{
    private Button btnStart;
    private Button btnStop;
    private RichTextBox txtLog;
    private Process currentProcess;
    private string workingDirectory = @"C:\Users\User\Desktop\pf biztrip bot"; // Sesuaikan folder kerja Anda

    public AutomationGuiForm()
    {
        // ==========================================
        // CONFIGURASI WINDOWS UTAMA (GUI)
        // ==========================================
        this.Text = "PF Biztrip Bot Automation Pro v1.0";
        this.Size = new Size(650, 450);
        this.StartPosition = FormStartPosition.CenterScreen;
        this.BackColor = Color.FromArgb(240, 240, 240);
        if (File.Exists("appicon.ico"))
        {
            this.Icon = new Icon("appicon.ico");
        }
        
        // Tombol START
        btnStart = new Button();
        btnStart.Text = "▶ START PROCESS";
        btnStart.Location = new Point(20, 20);
        btnStart.Size = new Size(150, 40);
        btnStart.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        btnStart.BackColor = Color.FromArgb(40, 167, 69); // Hijau
        btnStart.ForeColor = Color.White;
        btnStart.FlatStyle = FlatStyle.Flat;
        btnStart.Click += new EventHandler(BtnStart_Click);

        // Tombol STOP
        btnStop = new Button();
        btnStop.Text = "⏹ STOP";
        btnStop.Location = new Point(180, 20);
        btnStop.Size = new Size(120, 40);
        btnStop.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        btnStop.BackColor = Color.FromArgb(220, 53, 69); // Merah
        btnStop.ForeColor = Color.White;
        btnStop.FlatStyle = FlatStyle.Flat;
        btnStop.Enabled = false; // Disable di awal, aktif saat proses jalan
        btnStop.Click += new EventHandler(BtnStop_Click);

        // Monitor Log (RichTextBox bergaya Terminal)
        txtLog = new RichTextBox();
        txtLog.Location = new Point(20, 80);
        txtLog.Size = new Size(590, 310);
        txtLog.ReadOnly = true;
        txtLog.BackColor = Color.FromArgb(30, 30, 30); // Hitam Konsol
        txtLog.ForeColor = Color.FromArgb(240, 240, 240);
        txtLog.Font = new Font("Consolas", 10, FontStyle.Regular);

        // Pasang komponen ke Form/Aplikasi
        this.Controls.Add(btnStart);
        this.Controls.Add(btnStop);
        this.Controls.Add(txtLog);
        this.Shown += async (s, e) =>
        {
            Log("Menunggu sinkronisasi sistem (2 detik)...", Color.Orange);
            await Task.Delay(2000);
            BtnStart_Click(this, EventArgs.Empty);
        };

        Log("Aplikasi siap digunakan. Klik START untuk memulai.", Color.Cyan);
    }

    // ==========================================
    // LOGIKA TOMBOL START (ASYNCHRONOUS)
    // ==========================================
    private async void BtnStart_Click(object sender, EventArgs e)
    {
        string envFilePath = Path.Combine(workingDirectory, "command.txt");
        string batchFilePath = Path.Combine(workingDirectory, "bootstrap.bat");

        // Validasi File Utama
        if (!File.Exists(envFilePath) || !File.Exists(batchFilePath))
        {
            Log($"[ERROR] File tidak ditemukan di {workingDirectory}", Color.Red);
            Log($"Pastikan 'command.txt' dan 'bootstrap.bat' sudah ada di folder tersebut.", Color.Orange);
            return;
        }

        // Atur status tombol saat aplikasi berjalan (Biar anti-lag)
        btnStart.Enabled = false;
        btnStop.Enabled = true;
        txtLog.Clear();

        Log("=== MEMULAI PROSES OTOMATISASI ===", Color.Yellow);

        // 1. Membaca & Menyuntikkan ENV ke Memori RAM
        Log("[1/2] Membaca file command.txt...", Color.Lime);
        string[] envLines = File.ReadAllLines(envFilePath);
        foreach (string line in envLines)
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;

            int equalIndex = line.IndexOf('=');
            if (equalIndex > 0)
            {
                string key = line.Substring(0, equalIndex).Trim();
                string value = line.Substring(equalIndex + 1).Trim();
                Environment.SetEnvironmentVariable(key, value, EnvironmentVariableTarget.Process);
                Log($"   -> Load Env: {key} = {value}", Color.Gray);
            }
        }

        // 2. Menjalankan Batch File secara Asynchronous (Background Thread)
        Log("[2/2] Menjalankan file bootstrap.bat...", Color.Lime);

        await Task.Run(() =>
        {
            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = batchFilePath,
                    WorkingDirectory = workingDirectory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                currentProcess = new Process { StartInfo = startInfo };

                // Event handler untuk menangkap log standar
                currentProcess.OutputDataReceived += (s, args) =>
                {
                    if (args.Data != null) Invoke(new Action(() => Log(args.Data, Color.White)));
                };

                // Event handler untuk menangkap log error
                currentProcess.ErrorDataReceived += (s, args) =>
                {
                    if (args.Data != null) Invoke(new Action(() => Log($"[BAT-ERROR] {args.Data}", Color.Red)));
                };

                currentProcess.Start();

                // WAJIB DIPANGGIL KEDUANYA SETELAH START
                currentProcess.BeginOutputReadLine();
                currentProcess.BeginErrorReadLine();

                currentProcess.WaitForExit();
            }
            catch (Exception ex)
            {
                Invoke(new Action(() => Log($"[CRASH] {ex.Message}", Color.Red)));
            }
        });

        Log("=== PROSES SELESAI ===", Color.Yellow);

        // Kembalikan status tombol seperti semula
        btnStart.Enabled = true;
        btnStop.Enabled = false;
        currentProcess = null;
    }

    // ==========================================
    // LOGIKA TOMBOL STOP (FORCE KILL)
    // ==========================================
    private void BtnStop_Click(object sender, EventArgs e)
    {
        if (currentProcess != null && !currentProcess.HasExited)
        {
            try
            {
                // Kill proses .bat beserta seluruh sub-proses di dalamnya (seperti PowerShell internal)
                currentProcess.Kill(true);
                Log("\n[WARNING] Proses dihentikan paksa oleh pengguna!", Color.Orange);
            }
            catch (Exception ex)
            {
                Log($"[ERROR] Gagal menghentikan proses: {ex.Message}", Color.Red);
            }
        }
    }

    // Helper untuk mencetak teks warna-warni ke layar monitor hitam (GUI Log)
    private void Log(string message, Color color)
    {
        txtLog.SelectionStart = txtLog.TextLength;
        txtLog.SelectionLength = 0;
        txtLog.SelectionColor = color;
        txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\r\n");
        txtLog.SelectionColor = txtLog.ForeColor;

        // Auto scroll ke baris paling bawah
        txtLog.ScrollToCaret();
    }
}