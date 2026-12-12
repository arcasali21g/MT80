using System;
using System.IO;
using System.Runtime.InteropServices;

// LuckJingle's codeESC uses zlib with a 1 KiB window. Dynamic Huffman
// blocks keep document pages substantially smaller than fixed blocks.
internal static class ZlibNative
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ZStream
    {
        public IntPtr NextIn;
        public uint AvailableIn;
        public uint TotalIn;
        public IntPtr NextOut;
        public uint AvailableOut;
        public uint TotalOut;
        public IntPtr Message;
        public IntPtr State;
        public IntPtr Allocate;
        public IntPtr Free;
        public IntPtr Opaque;
        public int DataType;
        public uint Adler;
        public uint Reserved;
    }

    [DllImport("zlib1.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "zlibVersion")]
    private static extern IntPtr Version();

    [DllImport("zlib1.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "deflateInit2_")]
    private static extern int Initialize(ref ZStream stream, int level, int method,
        int windowBits, int memoryLevel, int strategy, IntPtr version, int streamSize);

    [DllImport("zlib1.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "deflateBound")]
    private static extern uint Bound(ref ZStream stream, uint sourceLength);

    [DllImport("zlib1.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "deflate")]
    private static extern int Deflate(ref ZStream stream, int flush);

    [DllImport("zlib1.dll", CallingConvention = CallingConvention.Cdecl, EntryPoint = "deflateEnd")]
    private static extern int End(ref ZStream stream);

    public static byte[] Compress(byte[] input)
    {
        if (input == null || input.Length == 0) throw new ArgumentException("Imagen vacia.");
        var stream = new ZStream();
        int result = Initialize(ref stream, 6, 8, 10, 8, 0, Version(), Marshal.SizeOf(typeof(ZStream)));
        if (result != 0) throw new IOException("zlib no pudo iniciar la compresion MT80: " + result + ".");

        try
        {
            uint capacity = Bound(ref stream, (uint)input.Length);
            if (capacity > Int32.MaxValue) throw new IOException("Imagen MT80 demasiado grande para comprimir.");
            var compressed = new byte[(int)capacity];
            var inputPin = GCHandle.Alloc(input, GCHandleType.Pinned);
            var outputPin = GCHandle.Alloc(compressed, GCHandleType.Pinned);
            try
            {
                stream.NextIn = inputPin.AddrOfPinnedObject();
                stream.AvailableIn = (uint)input.Length;
                stream.NextOut = outputPin.AddrOfPinnedObject();
                stream.AvailableOut = capacity;
                result = Deflate(ref stream, 4);
                if (result != 1 || stream.TotalIn != input.Length)
                    throw new IOException("zlib no pudo terminar la imagen MT80: " + result + ".");
                Array.Resize(ref compressed, (int)stream.TotalOut);
                return compressed;
            }
            finally
            {
                outputPin.Free();
                inputPin.Free();
            }
        }
        finally
        {
            End(ref stream);
        }
    }
}
