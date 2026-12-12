using System;
using System.IO;
using System.Collections.Generic;

// Converts the Windows LuckJingle GS v 0 raster into the zlib-wrapped,
// 1 KiB-window raster frame used by the MT80 Android SDK (RFC 1950/1951).
internal static class Mt80Raster
{
    private const int Mt80A4WidthDots = 1616;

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
                    byte[] raster;
                    if (widthBytes * 8 > Mt80A4WidthDots)
                    {
                        rasterWidthBytes = (Mt80A4WidthDots + 7) / 8;
                        raster = FitA4Width(input, pos + 8, widthBytes, height, Mt80A4WidthDots);
                    }
                    else
                    {
                        raster = new byte[(int)length];
                        Buffer.BlockCopy(input, pos + 8, raster, 0, raster.Length);
                    }
                    byte[] compressed = Zlib1K.Compress(raster, 0, raster.Length);
                    boundaries.Add(output.Position);
                    output.Write(new byte[] { 0x1f, 0x10, (byte)(rasterWidthBytes >> 8), (byte)rasterWidthBytes,
                        (byte)(height >> 8), (byte)height, (byte)(compressed.Length >> 24),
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

    private static byte[] FitA4Width(byte[] source, int start, int sourceWidthBytes, int height, int targetWidthDots)
    {
        int sourceWidthDots = sourceWidthBytes * 8;
        int targetWidthBytes = (targetWidthDots + 7) / 8;
        byte[] target = new byte[targetWidthBytes * height];
        // Each source dot belongs to one output cell. OR dots that share
        // a cell so a one-dot vertical stroke survives width reduction.
        int[] targetColumn = new int[sourceWidthDots];
        for (int x = 0; x < sourceWidthDots; x++)
            targetColumn[x] = x * targetWidthDots / sourceWidthDots;
        for (int y = 0; y < height; y++)
        {
            int sourceRow = start + y * sourceWidthBytes;
            int targetRow = y * targetWidthBytes;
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

// Small managed DEFLATE encoder. The fixed-Huffman block is valid RFC 1951;
// every match is limited to 1024 bytes, as in LuckJingle's deflateInit2 call.
internal sealed class ZlibBitWriter
{
    private readonly MemoryStream output = new MemoryStream();
    private uint bits; private int count;
    public void Put(int value, int length)
    {
        bits |= (uint)value << count; count += length;
        while (count >= 8) { output.WriteByte((byte)bits); bits >>= 8; count -= 8; }
    }
    public void Huff(int code, int length)
    {
        int reversed = 0;
        for (int i = 0; i < length; i++) { reversed = (reversed << 1) | (code & 1); code >>= 1; }
        Put(reversed, length);
    }
    public byte[] Finish()
    {
        if (count > 0) output.WriteByte((byte)bits);
        return output.ToArray();
    }
}

internal static class Zlib1K
{
    private static readonly int[] LBase = { 3,4,5,6,7,8,9,10,11,13,15,17,19,23,27,31,35,43,51,59,67,83,99,115,131,163,195,227,258 };
    private static readonly int[] LExtra = { 0,0,0,0,0,0,0,0,1,1,1,1,2,2,2,2,3,3,3,3,4,4,4,4,5,5,5,5,0 };
    private static readonly int[] DBase = { 1,2,3,4,5,7,9,13,17,25,33,49,65,97,129,193,257,385,513,769 };
    private static readonly int[] DExtra = { 0,0,0,0,1,1,2,2,3,3,4,4,5,5,6,6,7,7,8,8 };
    private static void Symbol(ZlibBitWriter w, int s)
    {
        if (s <= 143) w.Huff(0x30 + s, 8);
        else if (s <= 255) w.Huff(0x190 + s - 144, 9);
        else if (s <= 279) w.Huff(s - 256, 7);
        else w.Huff(0xc0 + s - 280, 8);
    }
    private static int Hash(byte[] b, int p) { return ((b[p] * 251 + b[p + 1]) * 251 + b[p + 2]) & 65535; }
    public static byte[] Compress(byte[] src, int start, int length)
    {
        var w = new ZlibBitWriter();
        w.Put(1, 1); w.Put(1, 2); // final fixed Huffman block
        int[] head = new int[65536]; int[] previous = new int[1024];
        for (int i = 0; i < head.Length; i++) head[i] = -1;
        for (int i = 0; i < previous.Length; i++) previous[i] = -1;
        int p = 0;
        while (p < length)
        {
            int bestLength = 0, bestDistance = 0;
            if (p + 2 < length)
            {
                int h = Hash(src, start + p), candidate = head[h], attempts = 0;
                while (candidate >= 0 && p - candidate <= 1024 && attempts++ < 48)
                {
                    int max = Math.Min(258, length - p), n = 0;
                    while (n < max && src[start + candidate + n] == src[start + p + n]) n++;
                    if (n > bestLength && n >= 3) { bestLength = n; bestDistance = p - candidate; if (n == max) break; }
                    int next = previous[candidate & 1023];
                    if (next >= candidate) break;
                    candidate = next;
                }
            }
            if (bestLength >= 3)
            {
                int li = 0; while (li + 1 < LBase.Length && LBase[li + 1] <= bestLength) li++;
                Symbol(w, 257 + li); w.Put(bestLength - LBase[li], LExtra[li]);
                int di = 0; while (di + 1 < DBase.Length && DBase[di + 1] <= bestDistance) di++;
                w.Huff(di, 5); w.Put(bestDistance - DBase[di], DExtra[di]);
                for (int k = 0; k < bestLength; k++) Insert(src, start, length, p + k, head, previous);
                p += bestLength;
            }
            else { Symbol(w, src[start + p]); Insert(src, start, length, p, head, previous); p++; }
        }
        Symbol(w, 256);
        byte[] deflate = w.Finish();
        using (var z = new MemoryStream(deflate.Length + 6))
        {
            z.WriteByte(0x28); z.WriteByte(0x91); z.Write(deflate, 0, deflate.Length);
            uint a = 1, b = 0;
            for (int i = 0; i < length; i++) { a = (a + src[start + i]) % 65521; b = (b + a) % 65521; }
            uint adler = (b << 16) | a;
            z.WriteByte((byte)(adler >> 24)); z.WriteByte((byte)(adler >> 16));
            z.WriteByte((byte)(adler >> 8)); z.WriteByte((byte)adler);
            return z.ToArray();
        }
    }
    private static void Insert(byte[] src, int start, int length, int p, int[] head, int[] previous)
    {
        if (p + 2 >= length) return;
        int h = Hash(src, start + p); previous[p & 1023] = head[h]; head[h] = p;
    }
}
