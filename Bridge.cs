using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

internal static class Bridge
{
    private const string Queue = "MT80";
    private const int LprPort = 515;
    private const long MaxJobSize = 64 * 1024 * 1024;
    private static readonly AutoResetEvent JobsAvailable = new AutoResetEvent(false);
    private static string spoolDirectory;

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "scan")
            {
                BlePrinter.Scan();
                return 0;
            }
            if (args.Length == 2 && args[0] == "probe")
            {
                using (var printer = BlePrinter.Connect(BlePrinter.ParseAddress(args[1])))
                {
                    printer.CheckReady();
                    printer.ReadInfo();
                }
                return 0;
            }
            if (args.Length == 2 && args[0] == "serve")
            {
                Serve(BlePrinter.ParseAddress(args[1]));
                return 0;
            }
            if (args.Length == 3 && args[0] == "print-file")
            {
                using (var file = File.OpenRead(args[2]))
                {
                    BlePrinter.ValidateJob(file);
                    using (var printer = BlePrinter.Connect(BlePrinter.ParseAddress(args[1])))
                    {
                        printer.CheckReady();
                        printer.Send(file);
                    }
                }
                return 0;
            }
            Console.Error.WriteLine("Uso: MT80-Bluetooth.exe scan | probe DIRECCION | serve DIRECCION | print-file DIRECCION ARCHIVO.prn");
            return 2;
        }
        catch (Exception error)
        {
            Log.Write(error.GetBaseException().Message);
            return 1;
        }
    }

    private static void Serve(ulong address)
    {
        string state = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MT80 Bluetooth");
        spoolDirectory = Directory.CreateDirectory(Path.Combine(state, "cola")).FullName;
        Log.FilePath = Path.Combine(state, "puente.log");

        var listener = new TcpListener(IPAddress.Loopback, LprPort);
        listener.Server.ExclusiveAddressUse = true;
        listener.Start();
        Log.Write("Puente activo en 127.0.0.1:515 para " + address.ToString("X12") + ".");
        if (Directory.EnumerateFiles(spoolDirectory, "*.enviando").Any())
            Log.Write("Hay trabajos sin confirmacion de una sesion anterior. Revisa la impresora antes de reenviarlos.");

        var worker = new Thread(() => ProcessJobs(address)) { IsBackground = true };
        worker.Start();
        try
        {
            while (true)
            using (var client = listener.AcceptTcpClient())
            {
                client.ReceiveTimeout = 30000;
                client.SendTimeout = 30000;
                using (var stream = client.GetStream())
                {
                    try { ReceiveJob(stream); }
                    catch (Exception error)
                    {
                        Log.Write("Entrada LPR: " + error.GetBaseException().Message);
                        try { stream.WriteByte(1); } catch (IOException) { }
                    }
                }
            }
        }
        finally { listener.Stop(); }
    }

    private static void ReceiveJob(NetworkStream stream)
    {
        int command = stream.ReadByte();
        if (command == -1) return;
        string request = ReadLine(stream);
        if (!String.Equals(request.Split(' ')[0], Queue, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Cola LPR desconocida.");
        if (command == 3 || command == 4)
        {
            var message = Encoding.ASCII.GetBytes("Puente Bluetooth MT80 activo.\n");
            stream.Write(message, 0, message.Length);
            return;
        }
        if (command == 1)
        {
            JobsAvailable.Set();
            return;
        }
        if (command != 2)
            throw new InvalidDataException("Operacion LPR no soportada.");

        stream.WriteByte(0);
        string jobId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss.fffffff", CultureInfo.InvariantCulture) +
            "-" + Guid.NewGuid().ToString("N");
        string temporaryPath = Path.Combine(spoolDirectory, jobId + ".recibiendo");
        bool hasControl = false;
        bool hasData = false;
        try
        {
            while (!(hasControl && hasData))
            {
                int part = stream.ReadByte();
                if (part == -1 || part == 1) return;
                var header = ReadLine(stream);
                long size;
                if (((part != 2 || hasControl) && (part != 3 || hasData)) ||
                    !Int64.TryParse(header.Split(' ')[0], NumberStyles.None, CultureInfo.InvariantCulture, out size) ||
                    size <= 0 || size > (part == 2 ? 65536 : MaxJobSize))
                    throw new InvalidDataException("Archivo LPR invalido o demasiado grande.");
                stream.WriteByte(0);

                if (part == 2)
                {
                    CopyExact(stream, Stream.Null, size);
                    hasControl = true;
                }
                else
                {
                    using (var file = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                    {
                        CopyExact(stream, file, size);
                        BlePrinter.ValidateJob(file);
                        file.Flush(true);
                    }
                    hasData = true;
                }

                if (stream.ReadByte() != 0) throw new InvalidDataException("El trabajo LPR llego incompleto.");
                if (hasControl && hasData)
                {
                    File.Move(temporaryPath, Path.ChangeExtension(temporaryPath, ".pendiente"));
                    Log.Write("Trabajo recibido: " + jobId + ".");
                    JobsAvailable.Set();
                }
                stream.WriteByte(0);
            }
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    private static void ProcessJobs(ulong address)
    {
        string lastError = null;
        while (true)
        {
            string sending = null;
            try
            {
                string next = Directory.EnumerateFiles(spoolDirectory, "*.pendiente")
                    .OrderBy(path => path, StringComparer.Ordinal).FirstOrDefault();
                if (next == null)
                {
                    JobsAvailable.WaitOne();
                    continue;
                }
                using (var printer = BlePrinter.Connect(address))
                {
                    printer.CheckReady();
                    string target = Path.ChangeExtension(next, ".enviando");
                    File.Move(next, target);
                    sending = target;
                    using (var file = File.OpenRead(sending))
                    {
                        Log.Write("Enviando " + file.Length.ToString("N0") + " bytes a la MT80.");
                        printer.Send(file);
                    }
                    File.Delete(sending);
                    Log.Write("La MT80 confirmo el trabajo " + Path.GetFileNameWithoutExtension(sending) + ".");
                    lastError = null;
                }
            }
            catch (Exception error)
            {
                string message = error.Message;
                if (sending != null)
                {
                    Log.Write("Envio sin confirmacion (" + Path.GetFileName(sending) + "): " + message +
                        " Revisa si la hoja salio antes de volver a imprimir.");
                    lastError = null;
                }
                else if (!String.Equals(message, lastError, StringComparison.Ordinal))
                {
                    Log.Write("Trabajo en espera: " + message);
                    lastError = message;
                }
                Thread.Sleep(5000);
            }
        }
    }

    private static string ReadLine(Stream stream)
    {
        var line = new StringBuilder();
        for (int i = 0; i < 1024; i++)
        {
            int value = stream.ReadByte();
            if (value == '\n') return line.ToString();
            if (value < 32 || value > 126) break;
            line.Append((char)value);
        }
        throw new InvalidDataException("Encabezado LPR invalido.");
    }

    private static void CopyExact(Stream input, Stream output, long remaining)
    {
        var buffer = new byte[65536];
        while (remaining > 0)
        {
            int count = input.Read(buffer, 0, (int)Math.Min(remaining, buffer.Length));
            if (count == 0) throw new EndOfStreamException("Windows cerro un envio LPR incompleto.");
            output.Write(buffer, 0, count);
            remaining -= count;
        }
    }
}

internal static class Log
{
    private static readonly object Gate = new object();
    public static string FilePath;

    public static void Write(string message)
    {
        string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message;
        lock (Gate)
        {
            Console.WriteLine(line);
            if (FilePath == null) return;
            try
            {
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 1024 * 1024)
                    File.WriteAllText(FilePath, "");
                File.AppendAllText(FilePath, line + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
