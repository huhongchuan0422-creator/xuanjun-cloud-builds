using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

sealed class EnterpriseWindowCapture : IDisposable
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr hwnd, out uint affinity);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out ScreenBounds bounds);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out ScreenBounds bounds);
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr item, int index, StringBuilder content, uint size, out uint needed);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name, int length);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindow visit, IntPtr parameter);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPhysicalPoint(NativePoint point);
    [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformation(IntPtr server, int session, int info, out IntPtr data, out int length);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr data);
    [DllImport("dwmapi.dll")] static extern int DwmIsCompositionEnabled(out bool enabled);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int what, out int value, int size);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Dib info, uint mode, out IntPtr pixels, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr bitmap);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr bitmap);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dc, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, uint operation);
    delegate bool EnumWindow(IntPtr hwnd, IntPtr parameter);

    [StructLayout(LayoutKind.Sequential)]
    struct NativePoint { public int X, Y; }

    struct DisplayedWindow
    {
        public IntPtr Handle;
        public int Process;
        public ScreenBounds Bounds;
        public long Started;

        public bool Same(DisplayedWindow other)
        {
            return Handle == other.Handle && Process == other.Process && Started == other.Started && Bounds.Same(other.Bounds);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ScreenBounds
    {
        public int Left, Top, Right, Bottom;
        public int Width { get { return Right - Left; } }
        public int Height { get { return Bottom - Top; } }
        public bool Same(ScreenBounds other)
        {
            return Left == other.Left && Top == other.Top && Right == other.Right && Bottom == other.Bottom;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Dib
    {
        public int Size, Width, Height;
        public ushort Planes, Bits;
        public int Compression, Length, X, Y, Used, Important;
    }

    static readonly SemaphoreSlim captureSlot = new SemaphoreSlim(1, 1);
    static readonly SemaphoreSlim desktopSlot = new SemaphoreSlim(1, 1);
    readonly CancellationTokenSource stop = new CancellationTokenSource();
    int disposed;

    public static bool Matches(IntPtr hwnd, int pid, long processStartTicks)
    {
        int current;
        if (hwnd == IntPtr.Zero || pid <= 0 || GetAncestor(hwnd, 2) != hwnd ||
            GetWindowThreadProcessId(hwnd, out current) == 0 || current != pid) return false;
        try {
            using (var process = Process.GetProcessById(pid))
                return !process.HasExited && process.StartTime.ToUniversalTime().Ticks == processStartTicks;
        } catch (ArgumentException) {}
        catch (InvalidOperationException) {}
        catch (System.ComponentModel.Win32Exception) {}
        return false;
    }

    public static bool Active(IntPtr hwnd, int pid, long ticks)
    {
        return IsWindowVisible(hwnd) && !IsIconic(hwnd) && Matches(hwnd, pid, ticks) && hwnd == GetForegroundWindow();
    }

    internal static bool PhysicalBounds(IntPtr hwnd, out ScreenBounds bounds)
    {
        bounds = new ScreenBounds();
        IntPtr previous;
        try { previous = SetThreadDpiAwarenessContext(new IntPtr(-4)); }
        catch (EntryPointNotFoundException) { return false; }
        if (previous == IntPtr.Zero) return false;
        try {
            return GetWindowRect(hwnd, out bounds) && bounds.Width > 0 && bounds.Height > 0
                && bounds.Width <= 16384 && bounds.Height <= 16384 && (long)bounds.Width * bounds.Height <= 33554432;
        } finally { SetThreadDpiAwarenessContext(previous); }
    }

    internal static bool DesktopBounds(out ScreenBounds bounds)
    {
        bounds = new ScreenBounds();
        IntPtr previous;
        try { previous = SetThreadDpiAwarenessContext(new IntPtr(-4)); }
        catch (EntryPointNotFoundException) { return false; }
        if (previous == IntPtr.Zero) return false;
        try {
            int width = GetSystemMetrics(78), height = GetSystemMetrics(79);
            if (width <= 0 || height <= 0 || width > 16384 || height > 16384 || (long)width * height > 33554432)
                return false;
            bounds.Left = GetSystemMetrics(76);
            bounds.Top = GetSystemMetrics(77);
            bounds.Right = bounds.Left + width;
            bounds.Bottom = bounds.Top + height;
            return true;
        } finally { SetThreadDpiAwarenessContext(previous); }
    }

    public static IntPtr TargetAt(int x, int y, int width, int height)
    {
        ScreenBounds bounds;
        if (!OrdinaryDesktop() || !DesktopBounds(out bounds) || width != bounds.Width || height != bounds.Height ||
            x < 0 || x >= width || y < 0 || y >= height) return IntPtr.Zero;
        var at = WindowFromPhysicalPoint(new NativePoint { X = bounds.Left + x, Y = bounds.Top + y });
        var top = GetAncestor(at, 2);
        int pid;
        using (var self = Process.GetCurrentProcess()) {
            if (top == IntPtr.Zero || GetWindowThreadProcessId(top, out pid) == 0 || pid == self.Id ||
                !AvailableWindow(top)) return IntPtr.Zero;
        }
        return top;
    }

    // The desktop image is for the local preview only. Do not hand this image
    // to OCR, a model, a log, or the per-window action resolver.
    internal static Task<BitmapSource> LocalDesktopAsync(IntPtr window, int pid, long started, CancellationToken token)
    {
        return Task.Run(() => {
            if (token.IsCancellationRequested || !Active(window, pid, started)) return null;
            var image = CaptureDesktop(token);
            return token.IsCancellationRequested || !Active(window, pid, started) ? null : image;
        });
    }

    public static BitmapSource CaptureDesktop()
    {
        return CaptureDesktop(CancellationToken.None);
    }

    public static BitmapSource CaptureDesktop(CancellationToken token)
    {
        if (token.IsCancellationRequested || !OrdinaryDesktop() || !desktopSlot.Wait(0)) return null;
        var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        var combined = CancellationTokenSource.CreateLinkedTokenSource(token, deadline.Token);
        var worker = Task.Run(() => {
            try { return AtPhysicalDpi(() => CaptureDesktopCore(combined.Token)); }
            catch (OperationCanceledException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (ExternalException) { return null; }
            catch (ArgumentException) { return null; }
            finally { desktopSlot.Release(); }
        });
        bool completed;
        try { completed = worker.Wait(6000, token); }
        catch (OperationCanceledException) { completed = false; }
        catch (AggregateException) {
            combined.Dispose();
            deadline.Dispose();
            return null;
        }
        if (!completed) {
            combined.Cancel();
            worker.ContinueWith(_ => { combined.Dispose(); deadline.Dispose(); }, TaskScheduler.Default);
            return null;
        }
        bool cancelled = combined.IsCancellationRequested;
        combined.Dispose();
        deadline.Dispose();
        return cancelled || token.IsCancellationRequested || !OrdinaryDesktop() ? null : worker.Result;
    }

    static BitmapSource CaptureDesktopCore(CancellationToken token)
    {
        ScreenBounds bounds, current;
        if (token.IsCancellationRequested || !OrdinaryDesktop() || !DesktopBounds(out bounds)) return null;
        var foreground = GetForegroundWindow();
        var before = DesktopWindows(bounds, token, true);
        var checkedWindows = DesktopWindows(bounds, token, false);
        if (!SameWindows(before, checkedWindows) || foreground == IntPtr.Zero || GetForegroundWindow() != foreground
            || token.IsCancellationRequested || !OrdinaryDesktop() || !DesktopBounds(out current) || !bounds.Same(current))
            return null;

        var source = GetDC(IntPtr.Zero);
        if (source == IntPtr.Zero) return null;
        int width = bounds.Width, height = bounds.Height, stride = width * 4;
        var dc = CreateCompatibleDC(source);
        IntPtr bitmap = IntPtr.Zero, previous = IntPtr.Zero, pixels;
        try {
            if (dc == IntPtr.Zero) return null;
            var info = new Dib { Size = 40, Width = width, Height = -height, Planes = 1, Bits = 32 };
            bitmap = CreateDIBSection(dc, ref info, 0, out pixels, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero || pixels == IntPtr.Zero) return null;
            previous = SelectObject(dc, bitmap);
            if (previous == IntPtr.Zero || previous == new IntPtr(-1) || token.IsCancellationRequested
                || !OrdinaryDesktop() || !BitBlt(dc, 0, 0, width, height, source, bounds.Left, bounds.Top, 0x40CC0020)
                || !GdiFlush()) return null;
            var bytes = new byte[stride * height];
            Marshal.Copy(pixels, bytes, 0, bytes.Length);
            if (!HasPixels(bytes) || token.IsCancellationRequested || !OrdinaryDesktop() ||
                GetForegroundWindow() != foreground || !DesktopBounds(out current) || !bounds.Same(current) ||
                !SameWindows(before, DesktopWindows(bounds, token, true))) return null;
            var frame = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, bytes, stride);
            frame.Freeze();
            return token.IsCancellationRequested ? null : frame;
        } finally {
            if (previous != IntPtr.Zero && previous != new IntPtr(-1)) SelectObject(dc, previous);
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            if (dc != IntPtr.Zero) DeleteDC(dc);
            ReleaseDC(IntPtr.Zero, source);
        }
    }

    static List<DisplayedWindow> DesktopWindows(ScreenBounds screen, CancellationToken token, bool inspect)
    {
        var windows = new List<DisplayedWindow>();
        var shell = GetShellWindow();
        int shellPid;
        GetWindowThreadProcessId(shell, out shellPid);
        bool valid = EnumWindows((window, unused) => {
            if (token.IsCancellationRequested || windows.Count >= 64) return false;
            if (!IsWindowVisible(window) || IsIconic(window)) return true;
            ScreenBounds bounds;
            if (!GetWindowRect(window, out bounds)) return false;
            if (bounds.Width <= 0 || bounds.Height <= 0) return true;
            if (bounds.Right <= screen.Left || bounds.Left >= screen.Right || bounds.Bottom <= screen.Top || bounds.Top >= screen.Bottom)
                return true;
            int cloaked;
            if (DwmGetWindowAttribute(window, 14, out cloaked, 4) != 0) return false;
            if (cloaked != 0) return true;
            int pid;
            if (GetWindowThreadProcessId(window, out pid) == 0 || !AvailableWindow(window)) return false;
            var type = new StringBuilder(128);
            GetClassName(window, type, type.Capacity);
            bool shellBackground = shellPid > 0 && pid == shellPid &&
                (window == shell || type.ToString() == "WorkerW" || type.ToString() == "Progman");
            if (inspect && !shellBackground && !EnterpriseWindowActions.FrameSurfaceSafe(window, pid, token))
                return false;
            long started = WindowStart(pid);
            if (started == 0) return false;
            windows.Add(new DisplayedWindow { Handle = window, Process = pid, Started = started, Bounds = bounds });
            return true;
        }, IntPtr.Zero);
        return valid && !token.IsCancellationRequested ? windows : null;
    }

    static bool SameWindows(List<DisplayedWindow> before, List<DisplayedWindow> after)
    {
        return before != null && after != null && before.Count == after.Count &&
            before.Select((window, i) => window.Same(after[i])).All(same => same);
    }

    internal static bool AvailableWindow(IntPtr window)
    {
        uint affinity;
        int cloaked;
        return IsWindowVisible(window) && !IsIconic(window) && !IsHungAppWindow(window)
            && DwmGetWindowAttribute(window, 14, out cloaked, 4) == 0 && cloaked == 0
            && GetWindowDisplayAffinity(window, out affinity) && affinity == 0;
    }

    internal static long WindowStart(int pid)
    {
        try { using (var process = Process.GetProcessById(pid)) return process.StartTime.ToUniversalTime().Ticks; }
        catch (ArgumentException) { return 0; }
        catch (InvalidOperationException) { return 0; }
        catch (System.ComponentModel.Win32Exception) { return 0; }
    }

    static bool OrdinaryDesktop()
    {
        bool composition;
        if (DwmIsCompositionEnabled(out composition) != 0 || !composition) return false;
        int session;
        using (var process = Process.GetCurrentProcess()) session = process.SessionId;
        IntPtr state;
        int length;
        if (session == 0 || !WTSQuerySessionInformation(IntPtr.Zero, session, 8, out state, out length)) return false;
        try { if (length < sizeof(int) || Marshal.ReadInt32(state) != 0) return false; }
        finally { WTSFreeMemory(state); }
        var input = OpenInputDesktop(0, false, 1);
        if (input == IntPtr.Zero) return false;
        try { return IsDefaultDesktop(input) && IsDefaultDesktop(GetThreadDesktop(GetCurrentThreadId())); }
        finally { CloseDesktop(input); }
    }

    static bool IsDefaultDesktop(IntPtr desktop)
    {
        var name = new StringBuilder(128);
        uint needed;
        return desktop != IntPtr.Zero && GetUserObjectInformation(desktop, 2, name, 256, out needed)
            && String.Equals(name.ToString(), "Default", StringComparison.OrdinalIgnoreCase);
    }

    static bool HasPixels(byte[] bytes)
    {
        for (int i = 0; i < bytes.Length; i += 4)
            if (bytes[i] != 0 || bytes[i + 1] != 0 || bytes[i + 2] != 0) return true;
        return false;
    }

    static BitmapSource AtPhysicalDpi(Func<BitmapSource> action)
    {
        IntPtr previous;
        try { previous = SetThreadDpiAwarenessContext(new IntPtr(-4)); }
        catch (EntryPointNotFoundException) { return null; }
        if (previous == IntPtr.Zero) return null;
        try { return action(); }
        finally { SetThreadDpiAwarenessContext(previous); }
    }

    public Task<BitmapSource> CaptureAsync(IntPtr hwnd, int pid, long processStartTicks)
    {
        return CaptureBoundAsync(hwnd, pid, processStartTicks, false);
    }

    // The assistant's confirmation dialog can remain in front. PrintWindow renders
    // the selected client surface directly, without sampling the composited desktop.
    internal Task<BitmapSource> CaptureClientAsync(IntPtr hwnd, int pid, long processStartTicks)
    {
        return CaptureBoundAsync(hwnd, pid, processStartTicks, true);
    }

    async Task<BitmapSource> CaptureBoundAsync(IntPtr hwnd, int pid, long processStartTicks, bool clientOnly)
    {
        if (!Printable(hwnd, pid, processStartTicks, clientOnly) || !captureSlot.Wait(0))
            return null;
        // A hung PrintWindow call keeps the sole native slot until it exits; no endless background queue.
        var work = Task.Run(() => {
            try { return AtPhysicalDpi(() => RenderBoundWindow(hwnd, pid, processStartTicks, clientOnly)); }
            catch (InvalidOperationException) { return null; }
            catch (ArgumentException) { return null; }
            catch (ExternalException) { return null; }
            finally { captureSlot.Release(); }
        });
        var deadline = Task.Delay(TimeSpan.FromSeconds(2), stop.Token);
        if (await Task.WhenAny(work, deadline).ConfigureAwait(false) != work) return null;
        var frame = await work.ConfigureAwait(false);
        return Printable(hwnd, pid, processStartTicks, clientOnly) ? frame : null;
    }

    bool Printable(IntPtr hwnd, int pid, long ticks, bool clientOnly)
    {
        uint affinity;
        int cloaked;
        bool enabled;
        var popup = GetLastActivePopup(hwnd);
        return Volatile.Read(ref disposed) == 0 && IsWindowEnabled(hwnd)
            && (clientOnly ? OrdinaryDesktop() && Matches(hwnd, pid, ticks) && IsWindowVisible(hwnd) && !IsIconic(hwnd)
                           : Active(hwnd, pid, ticks))
            && (popup == hwnd || popup == IntPtr.Zero || !IsWindowVisible(popup)) && !IsHungAppWindow(hwnd)
            && DwmIsCompositionEnabled(out enabled) == 0 && enabled
            && DwmGetWindowAttribute(hwnd, 14, out cloaked, 4) == 0 && cloaked == 0
            && GetWindowDisplayAffinity(hwnd, out affinity) && affinity == 0;
    }

    static bool RenderBounds(IntPtr hwnd, bool clientOnly, out ScreenBounds bounds)
    {
        if (!clientOnly) return PhysicalBounds(hwnd, out bounds);
        return GetClientRect(hwnd, out bounds) && bounds.Width > 0 && bounds.Height > 0;
    }

    BitmapSource RenderBoundWindow(IntPtr hwnd, int pid, long ticks, bool clientOnly)
    {
        ScreenBounds bounds, after;
        if (!Printable(hwnd, pid, ticks, clientOnly) || !RenderBounds(hwnd, clientOnly, out bounds)) return null;
        int width = bounds.Width, height = bounds.Height, stride = width * 4;
        if (width > 8192 || height > 8192 || (long)width * height > 16777216) return null;
        var info = new Dib { Size = 40, Width = width, Height = -height, Planes = 1, Bits = 32 };
        var dc = CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero) return null;
        IntPtr bitmap = IntPtr.Zero, previous = IntPtr.Zero, pixels;
        try {
            bitmap = CreateDIBSection(dc, ref info, 0, out pixels, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero || pixels == IntPtr.Zero) return null;
            previous = SelectObject(dc, bitmap);
            const uint renderFullContent = 2, clientArea = 1;
            if (previous == IntPtr.Zero || previous == new IntPtr(-1) || !Printable(hwnd, pid, ticks, clientOnly)
                || !PrintWindow(hwnd, dc, clientOnly ? renderFullContent | clientArea : renderFullContent)
                || !GdiFlush() || !Printable(hwnd, pid, ticks, clientOnly)
                || !RenderBounds(hwnd, clientOnly, out after) || !bounds.Same(after)) return null;
            var bytes = new byte[stride * height];
            Marshal.Copy(pixels, bytes, 0, bytes.Length);
            if (!HasPixels(bytes) || !Printable(hwnd, pid, ticks, clientOnly)) return null;
            var frame = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, bytes, stride);
            frame.Freeze();
            return frame;
        } finally {
            if (previous != IntPtr.Zero && previous != new IntPtr(-1)) SelectObject(dc, previous);
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0) stop.Cancel();
    }
}
