using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Foundation;
using Windows.Storage.Streams;

internal sealed class BlePrinter : IDisposable
{
    private static readonly Guid PrinterService = AssignedUuid("ff00");
    private static readonly Guid NotifyChannel = AssignedUuid("ff01");
    private static readonly Guid WriteChannel = AssignedUuid("ff02");
    private static readonly Guid FlowChannel = AssignedUuid("ff03");
    // Larger writes were accepted by Windows but corrupted the Word image
    // on this MT80. Twenty-byte writes were confirmed legible on paper.
    private const int RasterPacketLimit = 20;
    private const int RasterPacketDelayMs = 25;
    private BluetoothLEDevice device;
    private GattDeviceService service;
    private GattSession session;
    private GattCharacteristic writer;
    private GattCharacteristic notifier;
    private GattCharacteristic flow;
    private readonly object flowLock = new object();
    private int credits;
    private int printerPayloadLimit;
    private bool disconnected;
    private readonly object responseLock = new object();
    private TaskCompletionSource<byte[]> response;
    private Func<byte[], bool> acceptsResponse;
    private bool receivingCompletion;

    private BlePrinter() { }

    public static ulong ParseAddress(string address)
    {
        ulong value;
        string normalized = address.Replace(":", "").Replace("-", "");
        if (normalized.Length != 12 ||
            !UInt64.TryParse(normalized, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value))
            throw new ArgumentException("La direccion Bluetooth debe tener 12 digitos hexadecimales.");
        return value;
    }

    public static void Scan()
    {
        ScanForPrinter(null);
    }

    public static BlePrinter Connect(ulong address)
    {
        var printer = new BlePrinter();
        try
        {
            printer.device = Await(BluetoothLEDevice.FromBluetoothAddressAsync(address), 10);
            if (printer.device == null)
            {
                ScanForPrinter(address);
                printer.device = Await(BluetoothLEDevice.FromBluetoothAddressAsync(address), 10);
            }
            if (printer.device == null)
                throw new IOException("No se encontro la MT80. Encendela y desconectala de la app del celular.");

            var found = Await(printer.device.GetGattServicesAsync(BluetoothCacheMode.Uncached), 20);
            RequireSuccess(found.Status, "buscar el servicio Bluetooth de impresion");
            foreach (var candidate in found.Services)
            {
                if (candidate.Uuid == PrinterService && printer.service == null)
                    printer.service = candidate;
                else
                    candidate.Dispose();
            }
            if (printer.service == null)
                throw new IOException("La impresora no ofrece el servicio ff00.");
            printer.session = printer.service.Session;
            if (printer.session.CanMaintainConnection) printer.session.MaintainConnection = true;
            printer.session.SessionStatusChanged += printer.OnSessionStatus;
            var characteristics = Await(printer.service.GetCharacteristicsAsync(BluetoothCacheMode.Uncached), 15);
            RequireSuccess(characteristics.Status, "leer los canales GATT");
            foreach (var characteristic in characteristics.Characteristics)
            {
                if (characteristic.Uuid == WriteChannel) printer.writer = characteristic;
                if (characteristic.Uuid == NotifyChannel) printer.notifier = characteristic;
                if (characteristic.Uuid == FlowChannel) printer.flow = characteristic;
            }
            if (printer.writer == null || printer.notifier == null || printer.flow == null ||
                (printer.writer.CharacteristicProperties & GattCharacteristicProperties.WriteWithoutResponse) == 0)
                throw new IOException("Faltan los canales Bluetooth de datos, estado o control de flujo de la MT80.");

            printer.notifier.ValueChanged += printer.OnNotification;
            RequireSuccess(Await(printer.notifier.WriteClientCharacteristicConfigurationDescriptorAsync(
                GattClientCharacteristicConfigurationDescriptorValue.Notify), 12), "activar notificaciones");
            printer.flow.ValueChanged += printer.OnFlow;
            RequireSuccess(Await(printer.flow.WriteClientCharacteristicConfigurationDescriptorAsync(
                GattClientCharacteristicConfigurationDescriptorValue.Notify), 12), "activar el control de flujo");
            printer.WaitForFlow(false);
            var identification = printer.Query(new byte[] { 0x10, 0xff, 0x20, 0xf0 },
                bytes => bytes.Length >= 4 && bytes.Length <= 64, 6);
            string model = Encoding.ASCII.GetString(identification).TrimEnd('\0', '\r', '\n');
            if (!model.StartsWith("MT80", StringComparison.OrdinalIgnoreCase) &&
                !model.StartsWith("D80PRO", StringComparison.OrdinalIgnoreCase))
                throw new IOException("El dispositivo no se identifico como MT80 o D80PRO: " + model);
            Log.Write("Bluetooth conectado: " + printer.device.Name + " (" + model + "), " +
                printer.PayloadSize + " bytes por paquete con control de flujo y pausa de " + RasterPacketDelayMs + " ms.");
            Log.Write("Enlace BLE: PDU Windows=" + printer.session.MaxPduSize + ", carga anunciada=" +
                printer.printerPayloadLimit + ", creditos=" + printer.credits + ", escritura=" + printer.writer.CharacteristicProperties + ".");
            return printer;
        }
        catch
        {
            printer.Dispose();
            throw;
        }
    }

    public void CheckReady()
    {
        byte status = Query(new byte[] { 0x10, 0xff, 0x40 }, bytes => bytes.Length == 1, 5)[0];
        if ((status & 0x02) != 0) throw new IOException("La tapa de la MT80 esta abierta.");
        if ((status & 0x04) != 0) throw new IOException("La MT80 no tiene papel.");
        if ((status & 0x01) != 0) throw new IOException("La MT80 esta ocupada.");
    }

    public void ReadInfo()
    {
        byte[] battery = Query(new byte[] { 0x10, 0xff, 0x50, 0xf1 }, bytes => bytes.Length > 0, 6);
        Log.Write("Bateria MT80 (respuesta): " + BitConverter.ToString(battery) + ".");
        byte[] firmware = Query(new byte[] { 0x10, 0xff, 0x20, 0xf1 }, bytes => bytes.Length > 0, 6);
        Log.Write("Firmware MT80: " + Encoding.ASCII.GetString(firmware).TrimEnd('\0', '\r', '\n') + ".");
    }

    public void Send(FileStream job)
    {
        // The Windows filter emits GS v 0 raw rasters. The MT80 Android SDK
        // sends those same pixels in a zlib/1 KiB-window 1F 10 frame.
        var boundaries = new System.Collections.Generic.SortedSet<long>();
        using (var converted = Mt80Raster.Encode(job, boundaries))
        {
            long dataEnd = converted.Length;
            if (dataEnd < 1) throw new InvalidDataException("La conversion de imagen produjo un trabajo vacio.");
            Log.Write("Imagen MT80: " + job.Length.ToString("N0") + " bytes de Windows convertidos a " + dataEnd.ToString("N0") + " bytes Bluetooth.");
            byte[] chunk = new byte[PayloadSize];
            converted.Position = 0;
            long bytesAccepted = 0;
            try
            {
                foreach (long end in boundaries)
                {
                    long size = end - converted.Position;
                    if (size == 4 || size == 5)
                    {
                        byte[] control = new byte[(int)size];
                        converted.Read(control, 0, control.Length);
                        bool paper = size == 4 && control[0] == 0x1f && control[1] == 0x80;
                        bool density = size == 5 && control[0] == 0x10 && control[1] == 0xff && control[2] == 0x10;
                        if (paper || density)
                        {
                            Query(control, b => b.Length >= 2 && b[0] == 'O' && b[1] == 'K', 6);
                            bytesAccepted += size;
                            Log.Write(paper ? "Tipo de papel confirmado." : "Densidad confirmada.");
                            continue;
                        }
                        converted.Position -= size;
                    }
                    while (converted.Position < end)
                    {
                        int capacity = Math.Min(chunk.Length, PayloadSize);
                        int count = converted.Read(chunk, 0, (int)Math.Min(capacity, end - converted.Position));
                        if (count == 0) throw new EndOfStreamException();
                        Write(chunk, count);
                        bytesAccepted += count;
                        // A credit confirms that the radio accepted the packet. Allow the
                        // printer's controller to consume it before filling the next slot.
                        Thread.Sleep(RasterPacketDelayMs);
                    }
                }
                Log.Write("Windows acepto " + bytesAccepted.ToString("N0") +
                    " bytes para el envio Bluetooth. Esperando el cierre de la impresora.");
                Query(new byte[] { 0x10, 0xff, 0xf1, 0x45 }, bytes =>
                    (bytes.Length == 1 && bytes[0] == 0xaa) ||
                    (bytes.Length >= 2 && bytes[0] == 'O' && bytes[1] == 'K'), 90, true);
            }
            catch (Exception error)
            {
                throw new IOException(String.Format("Envio interrumpido tras {0:N0} de {1:N0} bytes de datos: {2}",
                    bytesAccepted, dataEnd, error.GetBaseException().Message), error);
            }
        }
    }

    public static void ValidateJob(FileStream file)
    {
        if (file.Length < 12) throw new InvalidDataException("Trabajo MT80 vacio o incompleto.");
        file.Position = 0;
        if (file.ReadByte() != 0x10 || file.ReadByte() != 0xff)
            throw new InvalidDataException("El archivo no tiene un encabezado del controlador MT80.");
        file.Position = file.Length - 4;
        if (file.ReadByte() != 0x10 || file.ReadByte() != 0xff ||
            file.ReadByte() != 0xf1 || file.ReadByte() != 0x45)
            throw new InvalidDataException("Falta el final de trabajo del controlador MT80.");
        file.Position = 0;
    }

    public void Dispose()
    {
        if (flow != null) flow.ValueChanged -= OnFlow;
        if (notifier != null) notifier.ValueChanged -= OnNotification;
        if (session != null)
        {
            session.SessionStatusChanged -= OnSessionStatus;
            session.Dispose();
        }
        if (service != null) service.Dispose();
        if (device != null) device.Dispose();
    }

    private int PayloadSize
    {
        get
        {
            // ff03 reports payload bytes; MaxPduSize includes the ATT header.
            lock (flowLock) return Math.Min(Math.Min((int)session.MaxPduSize - 3, printerPayloadLimit), RasterPacketLimit);
        }
    }

    private void OnFlow(GattCharacteristic sender, GattValueChangedEventArgs eventArgs)
    {
        using (var reader = DataReader.FromBuffer(eventArgs.CharacteristicValue))
        {
            if (reader.UnconsumedBufferLength < 2) return;
            byte kind = reader.ReadByte();
            lock (flowLock)
            {
                if (kind == 1 && reader.UnconsumedBufferLength == 1)
                    credits = Math.Min(credits + reader.ReadByte(), 255);
                else if (kind == 2 && reader.UnconsumedBufferLength == 2)
                {
                    int announced = reader.ReadByte() + (reader.ReadByte() << 8);
                    if (announced >= 20 && announced <= 512) printerPayloadLimit = announced;
                }
                Monitor.PulseAll(flowLock);
            }
        }
    }

    private void OnSessionStatus(GattSession sender, GattSessionStatusChangedEventArgs eventArgs)
    {
        if (eventArgs.Status != GattSessionStatus.Closed) return;
        lock (flowLock)
        {
            disconnected = true;
            Monitor.PulseAll(flowLock);
        }
        lock (responseLock)
        {
            if (response != null)
                response.TrySetException(new IOException("Se cerro la sesion Bluetooth: " + eventArgs.Error + "."));
        }
    }

    private void WaitForFlow(bool consume)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        TimeSpan timeout = TimeSpan.FromSeconds(consume ? 30 : 5);
        lock (flowLock)
        {
            while (!disconnected && (credits == 0 || printerPayloadLimit == 0))
            {
                TimeSpan remaining = timeout - elapsed.Elapsed;
                if (remaining <= TimeSpan.Zero)
                    throw new IOException("La impresora no habilito el siguiente paquete Bluetooth (ff03).");
                Monitor.Wait(flowLock, remaining);
            }
            if (disconnected) throw new IOException("Se cerro la sesion Bluetooth antes del siguiente paquete.");
            if (consume) credits--;
        }
    }

    private void OnNotification(GattCharacteristic sender, GattValueChangedEventArgs eventArgs)
    {
        using (var reader = DataReader.FromBuffer(eventArgs.CharacteristicValue))
        {
            var data = new byte[reader.UnconsumedBufferLength];
            reader.ReadBytes(data);
            if (data.Length <= 16) Log.Write("Respuesta ff01: " + BitConverter.ToString(data) + ".");
            lock (responseLock)
            {
                if (response == null) return;
                if (receivingCompletion && data.Length <= 12)
                    Log.Write("Respuesta ff01 al cierre: " + BitConverter.ToString(data) + ".");
                if (acceptsResponse(data)) response.TrySetResult(data);
            }
        }
    }

    private byte[] Query(byte[] command, Func<byte[], bool> accepts, int seconds, bool completion = false)
    {
        var pending = new TaskCompletionSource<byte[]>();
        lock (responseLock)
        {
            response = pending;
            acceptsResponse = accepts;
            receivingCompletion = completion;
        }
        try
        {
            Write(command, command.Length);
            if (Task.WhenAny(pending.Task, Task.Delay(TimeSpan.FromSeconds(seconds))).Result != pending.Task)
                throw new IOException("La MT80 no confirmo el comando " + BitConverter.ToString(command) + ".");
            return pending.Task.GetAwaiter().GetResult();
        }
        finally
        {
            lock (responseLock)
            {
                response = null;
                acceptsResponse = null;
                receivingCompletion = false;
            }
        }
    }

    private void Write(byte[] bytes, int count)
    {
        WaitForFlow(true);
        if (count != bytes.Length) Array.Resize(ref bytes, count);
        using (var buffer = new DataWriter())
        {
            buffer.WriteBytes(bytes);
            RequireSuccess(Await(writer.WriteValueAsync(buffer.DetachBuffer(), GattWriteOption.WriteWithoutResponse), 12),
                "enviar datos por Bluetooth");
        }
    }

    private static void ScanForPrinter(ulong? address)
    {
        var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
        var finished = new TaskCompletionSource<bool>();
        BluetoothError stopped = BluetoothError.Success;
        var names = new System.Collections.Generic.HashSet<ulong>();
        watcher.Stopped += (sender, e) => { stopped = e.Error; finished.TrySetResult(false); };
        watcher.Received += (sender, e) =>
        {
            string name = e.Advertisement.LocalName;
            if (address.HasValue)
            {
                if (e.BluetoothAddress == address.Value) finished.TrySetResult(true);
                return;
            }
            if (name != null && (name.StartsWith("MT80", StringComparison.OrdinalIgnoreCase) ||
                                name.StartsWith("D80PRO", StringComparison.OrdinalIgnoreCase)))
            {
                lock (names)
                    if (names.Add(e.BluetoothAddress))
                        Console.WriteLine("{0:X12}  {1}  {2} dBm", e.BluetoothAddress, name, e.RawSignalStrengthInDBm);
            }
        };
        watcher.Start();
        try { finished.Task.Wait(TimeSpan.FromSeconds(10)); }
        finally { watcher.Stop(); }
        if (stopped != BluetoothError.Success) throw new IOException("Windows bloqueo la busqueda Bluetooth: " + stopped);
        if (!address.HasValue && names.Count == 0) Console.WriteLine("No aparecio ninguna MT80 encendida.");
    }

    private static T Await<T>(IAsyncOperation<T> operation, int timeoutSeconds)
    {
        var task = operation.AsTask();
        if (Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(timeoutSeconds))).Result != task)
        {
            operation.Cancel();
            throw new IOException("Bluetooth no respondio dentro del plazo.");
        }
        return task.GetAwaiter().GetResult();
    }

    private static void RequireSuccess(GattCommunicationStatus status, string action)
    {
        if (status != GattCommunicationStatus.Success)
            throw new IOException("No se pudo " + action + ": " + status + ".");
    }

    private static Guid AssignedUuid(string shortId)
    {
        return Guid.Parse("0000" + shortId + "-0000-1000-8000-00805f9b34fb");
    }
}
