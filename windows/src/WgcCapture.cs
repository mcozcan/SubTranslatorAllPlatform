// Oyun penceresini Windows.Graphics.Capture ile okur.
// GDI CopyFromScreen ve SetWindowDisplayAffinity'nin yerine geçer: yalnızca oyun penceresinin
// kendi içeriğini yakalar, bu yüzden üstteki çeviri penceresi görüntüye girmez ve NVIDIA
// Anında Yeniden Oynatma (ShadowPlay) ile çakışan masaüstü/DWM yakalama hileleri gerekmez.

using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace GameSubtitleTranslator;

sealed unsafe class WgcCapture : IDisposable
{
    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IGraphicsCaptureItemInterop
    {
        IntPtr CreateForWindow(IntPtr window, ref Guid iid);
        IntPtr CreateForMonitor(IntPtr monitor, ref Guid iid);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Tex2DDesc
    {
        public uint Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality, Usage, BindFlags, CpuAccess, Misc;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Mapped { public IntPtr Data; public uint RowPitch, DepthPitch; }

    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(IntPtr adapter, uint driverType, IntPtr software, uint flags, IntPtr levels, uint nLevels,
        uint sdk, out IntPtr device, out uint level, out IntPtr context);
    [DllImport("d3d11.dll")]
    static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr inspectable);
    [DllImport("combase.dll")]
    static extern int RoGetActivationFactory(IntPtr className, ref Guid iid, out IntPtr factory);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)]
    static extern int WindowsCreateString(string src, int length, out IntPtr hstring);
    [DllImport("combase.dll")]
    static extern int WindowsDeleteString(IntPtr hstring);

    static IntPtr V(IntPtr obj, int index) => ((IntPtr*)*(IntPtr*)obj)[index];

    static readonly Guid IidDxgiDevice = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
    static readonly Guid IidTexture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
    static readonly Guid IidDxgiAccess = new("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1");
    static readonly Guid IidItem = new("79C3F95B-31F7-4EC2-A464-632EF5D30760");
    static readonly Guid IidSession3 = new("F2CDD966-22AE-5EA1-9596-3A289344C3BE");
    static readonly Guid IidItemInterop = new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");

    public IntPtr Hwnd { get; }
    public bool Closed { get; private set; }
    readonly GraphicsCaptureItem item;
    readonly IDirect3DDevice d3dDevice;
    readonly Direct3D11CaptureFramePool pool;
    readonly GraphicsCaptureSession session;
    IntPtr dev, ctx, staging;
    uint stW, stH;
    Windows.Graphics.SizeInt32 poolSize;
    readonly object gate = new();
    Direct3D11CaptureFrame? pending;   // newest frame not yet copied
    bool disposed;

    public WgcCapture(IntPtr hwnd)
    {
        Hwnd = hwnd;
        // 1) Pencere için yakalama öğesi
        var name = "Windows.Graphics.Capture.GraphicsCaptureItem";
        Marshal.ThrowExceptionForHR(WindowsCreateString(name, name.Length, out var hs));
        IntPtr factory;
        try { var iid = IidItemInterop; Marshal.ThrowExceptionForHR(RoGetActivationFactory(hs, ref iid, out factory)); }
        finally { WindowsDeleteString(hs); }
        var interop = (IGraphicsCaptureItemInterop)Marshal.GetObjectForIUnknown(factory);
        Marshal.Release(factory);
        var iidItem = IidItem;
        var itemPtr = interop.CreateForWindow(hwnd, ref iidItem);
        item = GraphicsCaptureItem.FromAbi(itemPtr);
        Marshal.Release(itemPtr);
        item.Closed += (_, _) => Closed = true;

        // 2) D3D11 aygıtı
        Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, out _, out ctx));
        // ctx, CreateDevice'tan geliyor; yine de aygıttan alalım (aynı nesne).
        var iidDxgi = IidDxgiDevice;
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(dev, ref iidDxgi, out var dxgi));
        try
        {
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out var insp));
            d3dDevice = MarshalInterface<IDirect3DDevice>.FromAbi(insp);
            Marshal.Release(insp);
        }
        finally { Marshal.Release(dxgi); }

        // 3) Kare havuzu ve oturum (serbest iş parçacıklı: dispatcher gerekmez)
        poolSize = item.Size;
        pool = Direct3D11CaptureFramePool.CreateFreeThreaded(d3dDevice, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, poolSize);
        pool.FrameArrived += (p, _) => OnFrame(p);
        session = pool.CreateCaptureSession(item);
        try { session.IsCursorCaptureEnabled = false; } catch { }
        TryDisableBorder();
        session.StartCapture();
    }

    // Win11'de sarı yakalama çerçevesini kapatmayı dener; olmazsa sessizce geçer.
    void TryDisableBorder()
    {
        try
        {
            var self = ((IWinRTObject)session).NativeObject.ThisPtr;
            var iid = IidSession3;
            if (Marshal.QueryInterface(self, ref iid, out var s3) != 0) return;
            try { ((delegate* unmanaged<IntPtr, byte, int>)V(s3, 7))(s3, 0); }
            finally { Marshal.Release(s3); }
        }
        catch { }
    }

    // Runs on a pool thread for every game frame. It only keeps the newest frame (releasing the older
    // one back to the pool), so the pool never fills up and drops fresh frames, and the image read at
    // the next tick is the latest one, not a stale one.
    void OnFrame(Direct3D11CaptureFramePool p)
    {
        try
        {
            Direct3D11CaptureFrame? newest = null;
            while (true)
            {
                var f = p.TryGetNextFrame();
                if (f == null) break;
                newest?.Dispose();
                newest = f;
            }
            if (newest == null) return;
            lock (gate)
            {
                if (disposed) { newest.Dispose(); return; }
                pending?.Dispose();
                pending = newest;
            }
        }
        catch { }
    }

    // Caller holds gate.
    void CopyPending()
    {
        var last = pending;
        if (last == null) return;
        pending = null;
        try
        {
            if (last.ContentSize.Width != poolSize.Width || last.ContentSize.Height != poolSize.Height)
            {
                poolSize = last.ContentSize;
                pool.Recreate(d3dDevice, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, poolSize);
            }
            CopyToStaging(last);
        }
        finally { last.Dispose(); }
    }

    void CopyToStaging(Direct3D11CaptureFrame frame)
    {
        var surf = MarshalInterface<IDirect3DSurface>.FromManaged(frame.Surface);
        IntPtr access = IntPtr.Zero, tex = IntPtr.Zero;
        try
        {
            var iidAcc = IidDxgiAccess;
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(surf, ref iidAcc, out access));
            var iidTex = IidTexture2D;
            Marshal.ThrowExceptionForHR(((delegate* unmanaged<IntPtr, Guid*, IntPtr*, int>)V(access, 3))(access, &iidTex, &tex));
            Tex2DDesc desc;
            ((delegate* unmanaged<IntPtr, Tex2DDesc*, void>)V(tex, 10))(tex, &desc);
            if (staging == IntPtr.Zero || desc.Width != stW || desc.Height != stH)
            {
                if (staging != IntPtr.Zero) { Marshal.Release(staging); staging = IntPtr.Zero; }
                var sd = desc;
                sd.Usage = 3; sd.BindFlags = 0; sd.CpuAccess = 0x20000; sd.Misc = 0; sd.MipLevels = 1; sd.ArraySize = 1;
                IntPtr st;
                Marshal.ThrowExceptionForHR(((delegate* unmanaged<IntPtr, Tex2DDesc*, IntPtr, IntPtr*, int>)V(dev, 5))(dev, &sd, IntPtr.Zero, &st));
                staging = st; stW = desc.Width; stH = desc.Height;
            }
            ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, void>)V(ctx, 47))(ctx, staging, tex);
        }
        finally
        {
            if (tex != IntPtr.Zero) Marshal.Release(tex);
            if (access != IntPtr.Zero) Marshal.Release(access);
            Marshal.Release(surf);
        }
    }

    /// <summary>
    /// Yakalanan pencerenin <paramref name="crop"/> bölgesini (pencere görüntüsüne göre) bitmap'e yazar.
    /// İlk kare henüz gelmediyse false döner.
    /// </summary>
    public bool Grab(Rectangle crop, Bitmap dest)
    {
        lock (gate)
        {
            if (disposed) return false;
            CopyPending();
            if (staging == IntPtr.Zero) return false;   // first frame not here yet; never block the UI
            return ReadStaging(crop, dest);
        }
    }

    bool ReadStaging(Rectangle crop, Bitmap dest)
    {
        Mapped m;
        if (((delegate* unmanaged<IntPtr, IntPtr, uint, uint, uint, Mapped*, int>)V(ctx, 14))(ctx, staging, 0, 1, 0, &m) < 0) return false;
        var bd = dest.LockBits(new Rectangle(0, 0, dest.Width, dest.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            int x0 = Math.Max(0, crop.X), y0 = Math.Max(0, crop.Y);
            int x1 = Math.Min((int)stW, crop.Right), y1 = Math.Min((int)stH, crop.Bottom);
            for (int y = 0; y < dest.Height; y++)
            {
                var row = (uint*)((byte*)bd.Scan0 + y * bd.Stride);
                int sy = crop.Y + y;
                for (int x = 0; x < dest.Width; x++) row[x] = 0xFF000000;
                if (sy < y0 || sy >= y1 || x1 <= x0) continue;
                var src = (uint*)((byte*)m.Data + (long)sy * m.RowPitch);
                for (int sx = x0; sx < x1; sx++) row[sx - crop.X] = src[sx] | 0xFF000000;
            }
        }
        finally
        {
            dest.UnlockBits(bd);
            ((delegate* unmanaged<IntPtr, IntPtr, uint, void>)V(ctx, 15))(ctx, staging, 0);
        }
        return true;
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            try { session.Dispose(); } catch { }
            pending?.Dispose(); pending = null;
            try { pool.Dispose(); } catch { }
            if (staging != IntPtr.Zero) Marshal.Release(staging);
            if (ctx != IntPtr.Zero) Marshal.Release(ctx);
            if (dev != IntPtr.Zero) Marshal.Release(dev);
            staging = ctx = dev = IntPtr.Zero;
        }
    }
}
