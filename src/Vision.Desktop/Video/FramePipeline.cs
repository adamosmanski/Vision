using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace Vision.Desktop.Video;

public sealed class FramePipeline : IDisposable
{
    private readonly FrameComposer _composer = new();
    private readonly byte[] _output = new byte[OutputFormat.BufferSize];
    private int _busy;
    private int _userRotation;
    private volatile bool _mirror;

    public event Action<byte[]>? FrameReady;

    public double ProcessingMs { get; private set; }

    public void RotateClockwise() => Interlocked.Exchange(ref _userRotation, (_userRotation + 90) % 360);

    public void ToggleMirror() => _mirror = !_mirror;

    public void Submit(byte[] jpeg, int deviceRotation)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;

        _ = Task.Run(() =>
        {
            try
            {
                var started = Stopwatch.GetTimestamp();
                var rotation = (deviceRotation + Volatile.Read(ref _userRotation)) % 360;

                if (_composer.Compose(jpeg, rotation, _mirror, _output))
                {
                    ProcessingMs = ProcessingMs * 0.9 + Stopwatch.GetElapsedTime(started).TotalMilliseconds * 0.1;
                    FrameReady?.Invoke(_output);
                }
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        });
    }

    public void Dispose() => _composer.Dispose();
}