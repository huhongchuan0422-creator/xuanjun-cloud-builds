using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;
using WinRT;

/// <summary>Opens one camera only when the caller explicitly starts local video.</summary>
internal sealed class MeetingCameraSource : IAsyncDisposable
{
    public const int Width = 320, Height = 240, FramesPerSecond = 30;
    private static readonly long FrameInterval = TimeSpan.TicksPerSecond / FramesPerSecond;
    private readonly MediaCapture capture;
    private readonly MediaFrameReader reader;
    private readonly Action<byte[], long> onNv12;
    private readonly Action<Exception> onFailure;
    private readonly object callbacks = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private long lastFrame = -FrameInterval;
    private bool stopped;
    private bool started;
    private Task? shutdown;

    private MeetingCameraSource(MediaCapture capture, MediaFrameReader reader,
        Action<byte[], long> onNv12, Action<Exception> onFailure)
    {
        this.capture = capture;
        this.reader = reader;
        this.onNv12 = onNv12;
        this.onFailure = onFailure;
        reader.FrameArrived += FrameArrived;
        capture.Failed += CaptureFailed;
    }

    internal static MediaFrameSourceGroup SelectCamera(IEnumerable<MediaFrameSourceGroup> groups) =>
        groups.FirstOrDefault(group => group.SourceInfos.Any(source =>
            source.SourceKind == MediaFrameSourceKind.Color &&
            (source.MediaStreamType == MediaStreamType.VideoPreview ||
             source.MediaStreamType == MediaStreamType.VideoRecord)))
        ?? throw new InvalidOperationException("No color camera is available.");

    public static async Task<MeetingCameraSource> OpenAsync(Action<byte[], long> onNv12,
        Action<Exception> onFailure, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onNv12);
        ArgumentNullException.ThrowIfNull(onFailure);
        cancellationToken.ThrowIfCancellationRequested();
        var groups = await MediaFrameSourceGroup.FindAllAsync().AsTask(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var group = SelectCamera(groups);
        var capture = new MediaCapture();
        MediaFrameReader? reader = null;
        MeetingCameraSource? source = null;
        try
        {
            await capture.InitializeAsync(new MediaCaptureInitializationSettings
            {
                SourceGroup = group,
                StreamingCaptureMode = StreamingCaptureMode.Video,
                MemoryPreference = MediaCaptureMemoryPreference.Cpu,
                SharingMode = MediaCaptureSharingMode.SharedReadOnly
            }).AsTask(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var color = capture.FrameSources.Values
                .Where(item => item.Info.SourceKind == MediaFrameSourceKind.Color &&
                    (item.Info.MediaStreamType == MediaStreamType.VideoPreview ||
                     item.Info.MediaStreamType == MediaStreamType.VideoRecord))
                .OrderBy(item => item.Info.MediaStreamType != MediaStreamType.VideoPreview)
                .FirstOrDefault() ?? throw new InvalidOperationException("No color camera stream is available.");
            reader = await capture.CreateFrameReaderAsync(color, MediaEncodingSubtypes.Nv12,
                new BitmapSize { Width = Width, Height = Height }).AsTask(cancellationToken);
            reader.AcquisitionMode = MediaFrameReaderAcquisitionMode.Realtime;
            cancellationToken.ThrowIfCancellationRequested();
            source = new MeetingCameraSource(capture, reader, onNv12, onFailure);
            var status = await reader.StartAsync().AsTask(cancellationToken);
            if (status != MediaFrameReaderStartStatus.Success)
                throw new InvalidOperationException("Camera reader could not start: " + status);
            lock (source.callbacks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (source.stopped) throw new InvalidOperationException("Camera stopped during startup.");
                source.started = true;
            }
            return source;
        }
        catch
        {
            if (source != null)
                await source.DisposeAsync();
            else
            {
                reader?.Dispose();
                capture.Dispose();
            }
            throw;
        }
    }

    private void FrameArrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
    {
        lock (callbacks)
        {
            if (stopped || !started) return;
            long timestamp = clock.Elapsed.Ticks;
            if (timestamp - lastFrame < FrameInterval) return;
            try
            {
                using var frame = sender.TryAcquireLatestFrame();
                using var bitmap = frame?.VideoMediaFrame?.SoftwareBitmap;
                if (bitmap == null) return;
                var data = CopyNv12(bitmap);
                lastFrame = timestamp;
                onNv12(data, timestamp);
            }
            catch (Exception error) { Fail(error); }
        }
    }

    private void CaptureFailed(MediaCapture sender, MediaCaptureFailedEventArgs args) =>
        Fail(new InvalidOperationException($"Camera capture failed (0x{args.Code:x8})."));

    private void Fail(Exception error)
    {
        lock (callbacks)
        {
            if (stopped) return;
            stopped = true;
            try { onFailure(error); }
            finally { shutdown ??= Task.Run(CloseAsync); }
        }
    }

    public ValueTask DisposeAsync()
    {
        lock (callbacks)
        {
            stopped = true;
            return new ValueTask(shutdown ??= Task.Run(CloseAsync));
        }
    }

    private async Task CloseAsync()
    {
        reader.FrameArrived -= FrameArrived;
        capture.Failed -= CaptureFailed;
        try { await reader.StopAsync(); }
        finally
        {
            try { reader.Dispose(); }
            finally { capture.Dispose(); }
        }
    }

    [ComImport]
    [Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IBufferBytes
    {
        void GetBuffer(out IntPtr data, out uint size);
    }

    private static byte[] CopyNv12(SoftwareBitmap bitmap)
    {
        if (bitmap.BitmapPixelFormat != BitmapPixelFormat.Nv12 ||
            bitmap.PixelWidth != Width || bitmap.PixelHeight != Height)
            throw new InvalidOperationException("Unexpected camera frame format or dimensions.");
        using var buffer = bitmap.LockBuffer(BitmapBufferAccessMode.Read);
        using var reference = buffer.CreateReference();
        reference.As<IBufferBytes>().GetBuffer(out var origin, out var capacity);
        if (origin == IntPtr.Zero || buffer.GetPlaneCount() != 2)
            throw new InvalidOperationException("An NV12 camera frame requires two planes.");
        var packed = new byte[Width * Height * 3 / 2];
        CopyPlane(buffer.GetPlaneDescription(0), origin, capacity, Height, packed, 0);
        CopyPlane(buffer.GetPlaneDescription(1), origin, capacity, Height / 2, packed, Width * Height);
        return packed;
    }

    private static void CopyPlane(BitmapPlaneDescription plane, IntPtr origin, uint capacity,
        int rows, byte[] packed, int destination)
    {
        if (plane.Height < rows || Math.Abs((long)plane.Stride) < Width)
            throw new InvalidOperationException("Invalid camera plane dimensions.");
        for (int row = 0; row < rows; row++)
        {
            long offset = (long)plane.StartIndex + (long)row * plane.Stride;
            if (offset < 0 || offset > int.MaxValue || offset + Width > capacity)
                throw new InvalidOperationException("Camera frame plane exceeds its buffer.");
            Marshal.Copy(IntPtr.Add(origin, (int)offset), packed, destination + row * Width, Width);
        }
    }
}
