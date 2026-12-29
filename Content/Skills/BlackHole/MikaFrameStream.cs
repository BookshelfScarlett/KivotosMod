using System;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using Terraria.ModLoader;

namespace KivotosMod.Content.Skills.BlackHole;

// Only the render thread touches the graphics device. Each producer can run at most six frames ahead.
internal sealed class MikaFrameStream : IDisposable
{
    private readonly record struct Frame(int Index, byte[] Bytes, bool Nv12);
    private readonly BlockingCollection<Frame> _ready = new(6);
    private readonly ConcurrentQueue<byte[]> _free = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Mod _mod;
    private readonly string _name;
    private readonly int _last;
    private int _shown = -1;
    internal Texture2D Texture { get; private set; }
    internal bool Nv12 { get; private set; }
    private bool Gather => _name == "Gather";

    internal MikaFrameStream(Mod mod, string name, int last)
    {
        _mod = mod; _name = name; _last = last;
        Task.Factory.StartNew(Decode, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    private Stream Open(string ext) => _mod.GetFileStream("Assets/Skills/MikaFinale/" + _name + ext, true);
    private byte[] Buffer(int size) => _free.TryDequeue(out var b) && b.Length == size ? b : new byte[size];
    private void Decode()
    {
        var token = _stop.Token;
        int index = 0;
        try
        {
            if (!Gather && OperatingSystem.IsWindows())
            {
                try
                {
                    byte[] mp4;
                    using (var file = Open(".mp4"))
                    {
                        // Avoid reserving 32 MB and then copying it to a second array per stream.
                        if (file.CanSeek)
                        {
                            if (file.Length is <= 0 or > 32 * 1024 * 1024) throw new InvalidDataException("Invalid EX movie");
                            mp4 = GC.AllocateUninitializedArray<byte>((int)file.Length);
                            file.ReadExactly(mp4);
                        }
                        else
                        {
                            using var reader = new BinaryReader(file);
                            mp4 = reader.ReadBytes(32 * 1024 * 1024);
                        }
                    }
                    token.ThrowIfCancellationRequested();
                    using var decoder = new MikaMp4Reader(mp4);
                    for (; index <= _last; index++)
                    {
                        token.ThrowIfCancellationRequested();
                        var frame = Buffer(MikaMp4Reader.FrameBytes);
                        decoder.Read(frame);
                        _ready.Add(new(index, frame, true), token);
                    }
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _mod.Logger.Warn($"Mika EX {_name} using portable frames from {index}", ex);
                }
            }
            using var fileReader = new BinaryReader(Open(Gather ? ".bin" : ".frames"));
            for (int i = 0; i <= _last; i++)
            {
                token.ThrowIfCancellationRequested();
                int size = fileReader.ReadInt32();
                if (size <= 0 || size > 4 * 1024 * 1024) throw new InvalidDataException("Invalid EX frame");
                byte[] data = fileReader.ReadBytes(size);
                if (i < index) continue;
                using var input = new MemoryStream(data, false);
                byte[] frame;
                if (Gather)
                {
                    frame = Buffer(1008 * 652 * 4);
                    using var z = new ZLibStream(input, CompressionMode.Decompress);
                    z.ReadExactly(frame);
                }
                else Texture2D.TextureDataFromStreamEXT(input, out _, out _, out frame);
                _ready.Add(new(i, frame, false), token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (!token.IsCancellationRequested) _mod.Logger.Error($"Reading {_name} failed", ex); }
        finally { _ready.CompleteAdding(); }
    }

    internal void Show(GraphicsDevice device, int frame)
    {
        Frame next = default;
        while (_shown < frame && _ready.TryTake(out Frame sample))
        {
            if (next.Bytes != null) _free.Enqueue(next.Bytes);
            _shown = sample.Index;
            next = sample;
        }
        if (next.Bytes == null) return; // Keep the previous good frame during I/O jitter.
        if (Texture == null || Nv12 != next.Nv12)
        {
            Texture?.Dispose();
            Nv12 = next.Nv12;
            Texture = Nv12 ? new Texture2D(device,1120,1104,false,SurfaceFormat.Alpha8) :
                new Texture2D(device,Gather ? 1008 : 700,Gather ? 652 : 460);
        }
        Texture.SetData(next.Bytes);
        if (Gather || Nv12) _free.Enqueue(next.Bytes);
    }

    public void Dispose()
    {
        _stop.Cancel();
        Texture?.Dispose();
        Texture = null;
    }
}
