using System;
using System.IO;
using System.Collections.Generic;

// Converts the Windows LuckJingle GS v 0 raster into the zlib-wrapped,
// 1 KiB-window raster frame used by the MT80 Android SDK (RFC 1950/1951).
internal static class Mt80Raster
{
    private const int Mt80A4WidthDots = 1616;
    private const int Mt80A4HeightDots = 2300;

    public static MemoryStream Encode(FileStream job, SortedSet<long> boundaries)
    {
        if (job.Length > Int32.MaxValue) throw new InvalidDataException("Trabajo MT80 demasiado grande para convertir.");
        var input = new byte[(int)job.Length];
        job.Position = 0;
        int read, offset = 0;
        while (offset < input.Length && (read = job.Read(input, offset, input.Length - offset)) > 0) offset += read;
        if (offset != input.Length) throw new EndOfStreamException();
        int end = input.Length - 4;
        using (var output = new MemoryStream(input.Length / 3))
        {
            int pos = 0, frames = 0;
            while (pos < end)
            {
                if (pos + 4 <= end && input[pos] == 0x1d && input[pos + 1] == 0x76 && input[pos + 2] == 0x30)
                {
                    if (input[pos + 3] != 0) throw new InvalidDataException("Modo de raster GS v 0 no compatible.");
                    if (pos + 8 > end) throw new InvalidDataException("Encabezado raster incompleto.");
                    int widthBytes = input[pos + 4] | input[pos + 5] << 8;
                    int height = input[pos + 6] | input[pos + 7] << 8;
                    long length = (long)widthBytes * height;
                    if (widthBytes < 1 || widthBytes > 512 || height < 1 || length > end - (pos + 8))
                        throw new InvalidDataException("Dimensiones raster invalidas o imagen truncada.");
                    int rasterWidthBytes = widthBytes;
                    int rasterHeight = Math.Min(height, Mt80A4HeightDots);
                    byte[] raster;
                    if (widthBytes * 8 > Mt80A4WidthDots || height > Mt80A4HeightDots)
                    {
                        int rasterWidthDots = Math.Min(widthBytes * 8, Mt80A4WidthDots);
                        rasterWidthBytes = (rasterWidthDots + 7) / 8;
                        raster = FitA4Size(input, pos + 8, widthBytes, height, rasterWidthDots, rasterHeight);
                    }
                    else
                    {
                        raster = new byte[(int)length];
                        Buffer.BlockCopy(input, pos + 8, raster, 0, raster.Length);
                    }
                    byte[] compressed = ZlibNative.Compress(raster);
                    boundaries.Add(output.Position);
                    output.Write(new byte[] { 0x1f, 0x10, (byte)(rasterWidthBytes >> 8), (byte)rasterWidthBytes,
                        (byte)(rasterHeight >> 8), (byte)rasterHeight, (byte)(compressed.Length >> 24),
                        (byte)(compressed.Length >> 16), (byte)(compressed.Length >> 8), (byte)compressed.Length }, 0, 10);
                    output.Write(compressed, 0, compressed.Length);
                    boundaries.Add(output.Position);
                    pos += 8 + (int)length;
                    frames++;
                    continue;
                }
                int commandSize = ControlSize(input, pos, end);
                if (commandSize > 0)
                {
                    boundaries.Add(output.Position);
                    output.Write(input, pos, commandSize);
                    pos += commandSize;
                    boundaries.Add(output.Position);
                }
                else output.WriteByte(input[pos++]);
            }
            if (frames == 0) throw new InvalidDataException("El trabajo no contiene imagen raster GS v 0.");
            boundaries.Add(output.Position);
            output.Position = 0;
            return new MemoryStream(output.ToArray(), false);
        }
    }

    private static int ControlSize(byte[] data, int p, int end)
    {
        int left = end - p;
        if (left >= 5 && data[p] == 0x10 && data[p+1] == 0xff && data[p+2] == 0x10) return 5;
        if (left >= 8 && data[p] == 0xfc && data[p+1] == 0xff && data[p+2] == 0 && data[p+3] == 2) return 8;
        if (left >= 4 && data[p] == 0x10 && data[p+1] == 0xff && data[p+2] == 0xf1) return 4;
        if (left >= 4 && data[p] == 0x1f && data[p+1] == 0x80) return 4;
        return 0;
    }

    private static byte[] FitA4Size(byte[] source, int start, int sourceWidthBytes, int sourceHeight,
        int targetWidthDots, int targetHeight)
    {
        int sourceWidthDots = sourceWidthBytes * 8;
        int targetWidthBytes = (targetWidthDots + 7) / 8;
        byte[] target = new byte[targetWidthBytes * targetHeight];
        // Each source dot belongs to one output cell. OR dots that share
        // a cell so a one-dot vertical stroke survives width reduction.
        int[] targetColumn = new int[sourceWidthDots];
        for (int x = 0; x < sourceWidthDots; x++)
            targetColumn[x] = x * targetWidthDots / sourceWidthDots;
        for (int y = 0; y < sourceHeight; y++)
        {
            int sourceRow = start + y * sourceWidthBytes;
            int targetRow = (int)((long)y * targetHeight / sourceHeight) * targetWidthBytes;
            for (int x = 0; x < sourceWidthDots; x++)
            {
                if ((source[sourceRow + (x >> 3)] & (0x80 >> (x & 7))) == 0) continue;
                int column = targetColumn[x];
                target[targetRow + (column >> 3)] |= (byte)(0x80 >> (column & 7));
            }
        }
        return target;
    }
}
