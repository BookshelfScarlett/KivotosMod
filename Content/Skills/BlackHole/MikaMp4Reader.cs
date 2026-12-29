using System;
using System.IO;
using System.Runtime.InteropServices;

namespace KivotosMod.Content.Skills.BlackHole;

// Windows Media Foundation source reader. Created, read and released on one MTA decoder thread.
// The tmod stays self-contained, with no temp files, external players, or codec installation.
internal sealed class MikaMp4Reader : IDisposable
{
    internal const int Width = 1120, Height = 736, FrameBytes = Width * Height * 3 / 2;
    private const uint VideoStream = 0xfffffffc, AllStreams = 0xfffffffe;
    private nint _stream, _bytes, _reader, _format;
    private bool _mf, _com;
    private readonly ReadSample _read;

    [DllImport("ole32.dll")] private static extern int CoInitializeEx(nint reserved, uint mode);
    [DllImport("ole32.dll")] private static extern void CoUninitialize();
    [DllImport("mfplat.dll")] private static extern int MFStartup(uint version, uint flags);
    [DllImport("mfplat.dll")] private static extern int MFShutdown();
    [DllImport("shlwapi.dll")] private static extern nint SHCreateMemStream(byte[] data, uint length);
    [DllImport("mfplat.dll")] private static extern int MFCreateMFByteStreamOnStream(nint stream, out nint bytes);
    [DllImport("mfplat.dll")] private static extern int MFCreateMediaType(out nint format);
    [DllImport("mfreadwrite.dll")] private static extern int MFCreateSourceReaderFromByteStream(nint stream, nint attributes, out nint reader);

    // COM slots from the Windows SDK's mfreadwrite.h and mfobjects.h, including IUnknown.
    private delegate int SelectStream(nint self, uint stream, int enabled);
    private delegate int SetGuid(nint self, in Guid key, in Guid value);
    private delegate int SelectFormat(nint self, uint stream, nint reserved, nint type);
    private delegate int ReadSample(nint self, uint stream, uint options, out uint index, out uint flags, out long timestamp, out nint sample);
    private delegate int Contiguous(nint self, out nint buffer);
    private delegate int LockBuffer(nint self, out nint data, out uint capacity, out uint length);
    private delegate int UnlockBuffer(nint self);
    private static T Method<T>(nint instance, int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size));
    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    internal MikaMp4Reader(byte[] movie)
    {
        try
        {
            Check(CoInitializeEx(0, 0)); _com = true;
            Check(MFStartup(0x20070, 0)); _mf = true;
            _stream = SHCreateMemStream(movie, (uint)movie.Length);
            if (_stream == 0) throw new OutOfMemoryException();
            Check(MFCreateMFByteStreamOnStream(_stream, out _bytes));
            Check(MFCreateSourceReaderFromByteStream(_bytes, 0, out _reader));
            var select = Method<SelectStream>(_reader, 4);
            Check(select(_reader, AllStreams, 0));
            Check(select(_reader, VideoStream, 1));
            Check(MFCreateMediaType(out _format));
            var set = Method<SetGuid>(_format, 24);
            Check(set(_format, new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), new Guid("73646976-0000-0010-8000-00aa00389b71")));
            Check(set(_format, new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), new Guid("3231564e-0000-0010-8000-00aa00389b71")));
            Check(Method<SelectFormat>(_reader, 7)(_reader, VideoStream, 0, _format));
            _read = Method<ReadSample>(_reader, 9);
        }
        catch { Dispose(); throw; }
    }

    internal void Read(byte[] destination)
    {
        if (destination.Length < FrameBytes) throw new ArgumentException(nameof(destination));
        while (true)
        {
            Check(_read(_reader, VideoStream, 0, out _, out uint flags, out _, out nint sample));
            if (sample == 0)
            {
                if ((flags & 3) != 0) throw new EndOfStreamException();
                continue;
            }
            nint buffer = 0;
            try
            {
                Check(Method<Contiguous>(sample, 41)(sample, out buffer));
                Check(Method<LockBuffer>(buffer, 3)(buffer, out nint data, out _, out uint size));
                try
                {
                    if (size != FrameBytes) throw new InvalidDataException($"Unexpected NV12 frame size {size}");
                    Marshal.Copy(data, destination, 0, FrameBytes);
                }
                finally { Method<UnlockBuffer>(buffer, 4)(buffer); }
            }
            finally
            {
                if (buffer != 0) Marshal.Release(buffer);
                Marshal.Release(sample);
            }
            return;
        }
    }

    public void Dispose()
    {
        if (_reader != 0) Marshal.Release(_reader);
        if (_format != 0) Marshal.Release(_format);
        if (_bytes != 0) Marshal.Release(_bytes);
        if (_stream != 0) Marshal.Release(_stream);
        _reader = _format = _bytes = _stream = 0;
        if (_mf) MFShutdown();
        if (_com) CoUninitialize();
        _mf = _com = false;
    }
}
