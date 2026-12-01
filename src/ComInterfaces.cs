using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace InfoalMcpAi
{
    [ComImport]
    [Guid("B65AD801-ABAF-11D0-BB8B-00A0C90F2744")]
    [TypeLibType(TypeLibTypeFlags.FDual | TypeLibTypeFlags.FDispatchable)]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    public interface IDTExtensibility2
    {
        [DispId(1)]
        void OnConnection(
            [In, MarshalAs(UnmanagedType.IDispatch)] object application,
            [In] int connectMode,
            [In, MarshalAs(UnmanagedType.IDispatch)] object addInInst,
            [In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);

        [DispId(2)]
        void OnDisconnection(
            [In] int removeMode,
            [In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);

        [DispId(3)]
        void OnAddInsUpdate(
            [In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);

        [DispId(4)]
        void OnStartupComplete(
            [In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);

        [DispId(5)]
        void OnBeginShutdown(
            [In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);
    }

    [ComImport]
    [Guid("000C0396-0000-0000-C000-000000000046")]
    [TypeLibType(TypeLibTypeFlags.FDual | TypeLibTypeFlags.FDispatchable)]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    public interface IRibbonExtensibility
    {
        [DispId(1)]
        [return: MarshalAs(UnmanagedType.BStr)]
        string GetCustomUI([In, MarshalAs(UnmanagedType.BStr)] string ribbonId);
    }

    [ComImport]
    [Guid("000C03A7-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    public interface IRibbonUI
    {
        [DispId(1)]
        void Invalidate();

        [DispId(2)]
        void InvalidateControl(string controlId);
    }

    [ComImport]
    [Guid("000C0395-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    public interface IRibbonControl
    {
        [DispId(1)]
        string Id { get; }

        [DispId(2)]
        object Context
        {
            [return: MarshalAs(UnmanagedType.IDispatch)]
            get;
        }

        [DispId(3)]
        string Tag { get; }
    }

    internal sealed class PictureConverter : AxHost
    {
        private PictureConverter() : base(string.Empty)
        {
        }

        public static object ImageToPictureDisp(Image image)
        {
            return GetIPictureDispFromPicture(image);
        }
    }

    public static class IconFactory
    {
        private static Bitmap _cached32;

        public static Bitmap GetRibbonBitmap32()
        {
            if (_cached32 == null)
            {
                _cached32 = CreateBrandBitmap(32);
            }
            return _cached32;
        }

        public static Icon CreateWindowIcon()
        {
            using (Bitmap bmp = CreateBrandBitmap(32))
            {
                IntPtr hIcon = bmp.GetHicon();
                Icon temp = Icon.FromHandle(hIcon);
                Icon cloned = (Icon)temp.Clone();
                DestroyIcon(hIcon);
                return cloned;
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static Bitmap CreateBrandBitmap(int size)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                float pad = size * 0.06f;
                float boxSize = size - (pad * 2f);
                float radius = size * 0.22f;

                using (GraphicsPath bgPath = RoundedRect(pad, pad, boxSize, boxSize, radius))
                using (LinearGradientBrush bgBrush = new LinearGradientBrush(
                    new PointF(0, 0),
                    new PointF(size, size),
                    Color.FromArgb(37, 99, 235),
                    Color.FromArgb(79, 70, 229)))
                {
                    g.FillPath(bgBrush, bgPath);
                }

                // Sobre blanco
                float envX = size * 0.18f;
                float envY = size * 0.30f;
                float envW = size * 0.60f;
                float envH = size * 0.44f;
                using (GraphicsPath envPath = RoundedRect(envX, envY, envW, envH, size * 0.08f))
                using (SolidBrush whiteBrush = new SolidBrush(Color.FromArgb(248, 255, 255, 255)))
                {
                    g.FillPath(whiteBrush, envPath);
                }

                using (Pen flapPen = new Pen(Color.FromArgb(37, 99, 235), Math.Max(1.6f, size * 0.055f)))
                {
                    flapPen.StartCap = LineCap.Round;
                    flapPen.EndCap = LineCap.Round;
                    flapPen.LineJoin = LineJoin.Round;
                    g.DrawLines(flapPen, new PointF[]
                    {
                        new PointF(envX + size * 0.03f, envY + size * 0.04f),
                        new PointF(envX + envW * 0.5f, envY + envH * 0.58f),
                        new PointF(envX + envW - size * 0.03f, envY + size * 0.04f)
                    });
                }

                // Estrella IA dorada arriba a la derecha
                float cx = size * 0.76f;
                float cy = size * 0.26f;
                float badgeR = size * 0.16f;
                using (SolidBrush darkBadge = new SolidBrush(Color.FromArgb(30, 27, 75)))
                {
                    g.FillEllipse(darkBadge, cx - badgeR, cy - badgeR, badgeR * 2f, badgeR * 2f);
                }

                float outerR = size * 0.12f;
                float innerR = size * 0.04f;
                PointF[] star = new PointF[]
                {
                    new PointF(cx, cy - outerR),
                    new PointF(cx + innerR, cy - innerR),
                    new PointF(cx + outerR, cy),
                    new PointF(cx + innerR, cy + innerR),
                    new PointF(cx, cy + outerR),
                    new PointF(cx - innerR, cy + innerR),
                    new PointF(cx - outerR, cy),
                    new PointF(cx - innerR, cy - innerR)
                };
                using (SolidBrush goldBrush = new SolidBrush(Color.FromArgb(251, 191, 36)))
                {
                    g.FillPolygon(goldBrush, star);
                }
            }
            return bmp;
        }

        private static GraphicsPath RoundedRect(float x, float y, float width, float height, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + width - d, y, d, d, 270, 90);
            path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
            path.AddArc(x, y + height - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
