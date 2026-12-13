using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Configurar
{
    internal static readonly string Home = AppDomain.CurrentDomain.BaseDirectory;
    internal static readonly string State = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MT80 Bluetooth");
    internal static readonly string Settings = Path.Combine(State, "impresora.txt");
    internal static readonly string Bridge = Path.Combine(Home, "MT80-Bluetooth.exe");

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--auto")
            {
                string address = ReadAddress();
                if (address != null) Start(address);
                return 0;
            }
            if (args.Length == 1 && args[0] == "--stop") { StopOwned(); return 0; }
            if (args.Length == 2 && args[0] == "--validar-direccion")
                return Normalize(args[1]) == null ? 2 : 0;
            if (args.Length == 2 && args[0] == "--conectar")
            {
                string address = Normalize(args[1]);
                if (address == null) return 2;
                Connect(address);
                return 0;
            }
            if (args.Length != 0) return 2;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new PrinterForm());
            return 0;
        }
        catch (Exception ex)
        {
            Directory.CreateDirectory(State);
            File.AppendAllText(Path.Combine(State, "inicio.log"), DateTime.Now.ToString("s") + " " + ex.Message + Environment.NewLine);
            if (args.Length == 0) MessageBox.Show(ex.Message, "MT80", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    internal static string Normalize(string value)
    {
        string address = (value ?? "").Replace(":", "").Replace("-", "").Trim().ToUpperInvariant();
        ulong number;
        return address.Length == 12 && UInt64.TryParse(address, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out number) && number != 0
            ? address : null;
    }
    internal static string ReadAddress()
    {
        return File.Exists(Settings) ? Normalize(File.ReadAllText(Settings)) : null;
    }
    internal static void Connect(string address)
    {
        Command("probe " + address, 70);
        if (ReadAddress() != address) StopOwned();
        Save(address);
        Start(address);
    }
    private static void Save(string address)
    {
        if (Normalize(address) == null) throw new ArgumentException("La dirección Bluetooth no es válida.");
        Directory.CreateDirectory(State);
        string temporary = Settings + ".tmp";
        File.WriteAllText(temporary, address + Environment.NewLine, Encoding.ASCII);
        if (File.Exists(Settings)) File.Replace(temporary, Settings, null);
        else File.Move(temporary, Settings);
    }
    internal static void StopOwned()
    {
        int session = Process.GetCurrentProcess().SessionId;
        foreach (var p in Process.GetProcessesByName("MT80-Bluetooth"))
        using (p)
        {
            try
            {
                if (p.SessionId == session && String.Equals(p.MainModule.FileName, Bridge, StringComparison.OrdinalIgnoreCase))
                { p.Kill(); p.WaitForExit(5000); }
            }
            catch (System.ComponentModel.Win32Exception) { }
            catch (InvalidOperationException) { }
        }
    }
    internal static void Start(string address)
    {
        if (!File.Exists(Bridge)) throw new FileNotFoundException("Falta el programa de impresión. Volvé a ejecutar el instalador.", Bridge);
        // A machine-wide LPR port must have only one listener. An existing
        // listener is left running, including an older manually started bridge.
        using (var socket = new TcpClient())
        {
            bool listening = false;
            try { socket.Connect(IPAddress.Loopback, 515); listening = true; }
            catch (SocketException) { }
            if (listening)
            {
                int session = Process.GetCurrentProcess().SessionId;
                foreach (var process in Process.GetProcessesByName("MT80-Bluetooth"))
                using (process)
                {
                    try
                    {
                        if (process.SessionId == session && String.Equals(process.MainModule.FileName, Bridge, StringComparison.OrdinalIgnoreCase)) return;
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                }
                throw new IOException("Ya hay otro programa de impresión usando la conexión local. Cerrá la instancia anterior del puente MT80 y volvé a conectar. Solo una sesión de Windows puede usar el puente a la vez.");
            }
        }
        var info = new ProcessStartInfo(Bridge, "serve " + address) {
            WorkingDirectory = Home, UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden
        };
        using (var process = Process.Start(info))
        {
            if (process.WaitForExit(1200)) throw new IOException("No se pudo iniciar el puente. Consultá la carpeta de registros.");
        }
    }
    internal static string Command(string arguments, int timeoutSeconds)
    {
        var output = new StringBuilder();
        var info = new ProcessStartInfo(Bridge, arguments) {
            WorkingDirectory = Home, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        using (var p = new Process { StartInfo = info })
        {
            DataReceivedEventHandler append = (s, e) => { if (e.Data != null) lock(output) output.AppendLine(e.Data); };
            p.OutputDataReceived += append; p.ErrorDataReceived += append;
            p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
            if (!p.WaitForExit(timeoutSeconds * 1000)) { p.Kill(); p.WaitForExit(); throw new IOException("La búsqueda o conexión tardó demasiado. Comprobá que Bluetooth esté encendido."); }
            p.WaitForExit();
            if (p.ExitCode != 0) throw new IOException(output.ToString().Trim());
            return output.ToString();
        }
    }
}

internal sealed class PrinterForm : Form
{
    private readonly ListBox printers = new ListBox();
    private readonly TextBox manual = new TextBox();
    private readonly Label status = new Label();
    private readonly Button search = new Button();
    private readonly Button save = new Button();
    private readonly Button logs = new Button();
    private readonly Dictionary<string, string> devices = new Dictionary<string, string>();
    public PrinterForm()
    {
        Text = "MT80 · Conexión Bluetooth"; ClientSize = new Size(620, 405);
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10F); AutoScaleMode = AutoScaleMode.Dpi;
        var title = new Label { Text = "Elegí tu impresora MT80", Font = new Font("Segoe UI", 16F, FontStyle.Bold), AutoSize = true, Location = new Point(22, 18) };
        var help = new Label { Text = "Encendé la impresora y activá Bluetooth en esta PC.\nCerrá la conexión de LuckJingle en el celular si está conectada.", AutoSize = true, Location = new Point(24, 61) };
        search.Text = "Buscar impresoras"; search.SetBounds(24, 113, 175, 34); search.Click += Search;
        printers.SetBounds(24, 158, 572, 94); printers.SelectedIndexChanged += (s,e) => {
            if (printers.SelectedItem != null) manual.Text = devices[(string)printers.SelectedItem];
        };
        var address = new Label { Text = "Dirección Bluetooth (también podés ingresarla manualmente):", AutoSize = true, Location = new Point(24, 264) };
        manual.SetBounds(24, 288, 200, 28); manual.MaxLength = 17;
        string previous = Configurar.ReadAddress(); if (previous != null) manual.Text = previous;
        save.Text = "Guardar y conectar"; save.SetBounds(352, 284, 244, 36); save.Click += Save;
        status.SetBounds(24, 332, 572, 38); status.Text = "Por cable, elegí la cola MT80; por Bluetooth, MT80 Bluetooth.";
        logs.Text = "Abrir registros"; logs.SetBounds(24, 370, 155, 28); logs.Click += (s,e) => {
            Directory.CreateDirectory(Configurar.State); Process.Start("explorer.exe", "\"" + Configurar.State + "\"");
        };
        Controls.AddRange(new Control[] { title, help, search, printers, address, manual, save, status, logs });
    }
    private void Busy(bool value)
    {
        search.Enabled = save.Enabled = printers.Enabled = manual.Enabled = !value;
        UseWaitCursor = value;
    }
    private async void Search(object sender, EventArgs e)
    {
        Busy(true); status.Text = "Buscando durante unos 10 segundos…";
        try
        {
            string found = await Task.Run(() => Configurar.Command("scan", 25));
            devices.Clear(); printers.Items.Clear();
            foreach (Match match in Regex.Matches(found, @"(?m)^([0-9A-Fa-f]{12})\s+(.+?)\s+(-?\d+) dBm\s*$"))
            {
                string label = match.Groups[2].Value + " · " + match.Groups[1].Value;
                devices[label] = match.Groups[1].Value; printers.Items.Add(label);
            }
            if (printers.Items.Count > 0) { printers.SelectedIndex = 0; status.Text = "Seleccioná la impresora y presioná Guardar y conectar."; }
            else status.Text = "No apareció una MT80. Revisá Bluetooth, acercala y volvé a buscar.";
        }
        catch(Exception ex) { status.Text = "No se pudo buscar."; MessageBox.Show(this, ex.Message, "MT80", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { Busy(false); }
    }
    private async void Save(object sender, EventArgs e)
    {
        string address = Configurar.Normalize(manual.Text);
        if (address == null) { MessageBox.Show(this, "Buscá y seleccioná una impresora, o ingresá su dirección de 12 caracteres.", "MT80"); return; }
        Busy(true); status.Text = "Comprobando la impresora sin imprimir…";
        try
        {
            await Task.Run(() => Configurar.Connect(address));
            status.Text = "Lista. Elegí MT80 Bluetooth al imprimir. Podés cerrar esta ventana.";
            MessageBox.Show(this, "La impresora quedó configurada.\nEn Word elegí MT80 Bluetooth.\nPara usar el cable elegí MT80.", "MT80 lista", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch(Exception ex) { status.Text = "No se pudo conectar. Podés volver a intentarlo."; MessageBox.Show(this, ex.Message, "MT80", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        finally { Busy(false); }
    }
}
