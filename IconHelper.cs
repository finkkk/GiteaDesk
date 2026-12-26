using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace GiteaDesk
{
    public enum TrayIconState
    {
        Running,
        Starting,
        Stopped
    }

    public static class IconHelper
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static Bitmap DrawLogoBitmap(int size, TrayIconState state)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.Transparent);

                float s = size;
                Color bgTop;
                Color bgBottom;
                if (state == TrayIconState.Running)
                {
                    bgTop = Color.FromArgb(118, 178, 52);
                    bgBottom = Color.FromArgb(78, 134, 26);
                }
                else if (state == TrayIconState.Starting)
                {
                    bgTop = Color.FromArgb(245, 174, 46);
                    bgBottom = Color.FromArgb(217, 119, 6);
                }
                else
                {
                    bgTop = Color.FromArgb(156, 163, 175);
                    bgBottom = Color.FromArgb(107, 114, 128);
                }

                // Rounded square background badge
                float pad = s * 0.04f;
                float badgeSize = s - pad * 2f;
                float corner = badgeSize * 0.26f;
                using (GraphicsPath badge = CreateRoundedRect(pad, pad, badgeSize, badgeSize, corner))
                using (LinearGradientBrush brush = new LinearGradientBrush(
                    new RectangleF(pad, pad, badgeSize, badgeSize),
                    bgTop, bgBottom, 60f))
                {
                    g.FillPath(brush, badge);
                }

                // Minimalist Gitea-inspired white teacup body
                using (SolidBrush whiteBrush = new SolidBrush(Color.White))
                {
                    // Cup handle (left side like Gitea logo)
                    float penW = Math.Max(1.4f, s * 0.075f);
                    using (Pen handlePen = new Pen(Color.White, penW))
                    {
                        handlePen.StartCap = LineCap.Round;
                        handlePen.EndCap = LineCap.Round;
                        g.DrawArc(handlePen, s * 0.18f, s * 0.34f, s * 0.24f, s * 0.32f, 80f, 200f);
                    }

                    // Cup body (slightly rounded bottom)
                    using (GraphicsPath cup = new GraphicsPath())
                    {
                        float cx = s * 0.29f;
                        float cy = s * 0.27f;
                        float cw = s * 0.54f;
                        float ch = s * 0.50f;
                        float rTop = s * 0.04f;
                        float rBot = s * 0.18f;

                        cup.AddArc(cx, cy, rTop * 2f, rTop * 2f, 180f, 90f);
                        cup.AddArc(cx + cw - rTop * 2f, cy, rTop * 2f, rTop * 2f, 270f, 90f);
                        cup.AddArc(cx + cw - rBot * 2f, cy + ch - rBot * 2f, rBot * 2f, rBot * 2f, 0f, 90f);
                        cup.AddArc(cx, cy + ch - rBot * 2f, rBot * 2f, rBot * 2f, 90f, 90f);
                        cup.CloseFigure();
                        g.FillPath(whiteBrush, cup);
                    }
                }

                // Tiny tilted git node mark inside the cup (only clear at >= 16px)
                Color markColor = Color.FromArgb(
                    state == TrayIconState.Running ? 78 : (state == TrayIconState.Starting ? 200 : 107),
                    state == TrayIconState.Running ? 134 : (state == TrayIconState.Starting ? 110 : 114),
                    state == TrayIconState.Running ? 26 : (state == TrayIconState.Starting ? 10 : 128));

                float gitPenW = Math.Max(1.0f, s * 0.048f);
                using (Pen mp = new Pen(markColor, gitPenW))
                using (SolidBrush mb = new SolidBrush(markColor))
                {
                    mp.StartCap = LineCap.Round;
                    mp.EndCap = LineCap.Round;
                    // Rotated git tag diamond stem
                    float n1x = s * 0.47f, n1y = s * 0.42f;
                    float n2x = s * 0.56f, n2y = s * 0.62f;
                    float n3x = s * 0.65f, n3y = s * 0.46f;
                    g.DrawLine(mp, n1x, n1y, n2x, n2y);
                    g.DrawLine(mp, n1x + s * 0.03f, n1y + s * 0.07f, n3x, n3y);

                    float nr = Math.Max(1.0f, s * 0.052f);
                    g.FillEllipse(mb, n1x - nr, n1y - nr, nr * 2f, nr * 2f);
                    g.FillEllipse(mb, n2x - nr, n2y - nr, nr * 2f, nr * 2f);
                    g.FillEllipse(mb, n3x - nr, n3y - nr, nr * 2f, nr * 2f);
                }

                // Tea saucer/subtle bottom shine line
                if (size >= 24)
                {
                    using (Pen sp = new Pen(Color.FromArgb(180, 255, 255, 255), Math.Max(1.0f, s * 0.035f)))
                    {
                        sp.StartCap = LineCap.Round;
                        sp.EndCap = LineCap.Round;
                        g.DrawLine(sp, s * 0.33f, s * 0.83f, s * 0.79f, s * 0.83f);
                    }
                }
            }
            return bmp;
        }

        public static Icon CreateIcon(int size, TrayIconState state)
        {
            using (Bitmap bmp = DrawLogoBitmap(size, state))
            {
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)tmp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        public static void SaveMultiSizeIco(string path, TrayIconState state)
        {
            int[] sizes = new int[] { 16, 24, 32, 48, 64, 256 };
            List<byte[]> images = new List<byte[]>();
            foreach (int sz in sizes)
            {
                using (Bitmap bmp = DrawLogoBitmap(sz, state))
                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    images.Add(ms.ToArray());
                }
            }

            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                // ICONDIR header
                bw.Write((ushort)0);
                bw.Write((ushort)1);
                bw.Write((ushort)sizes.Length);

                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    int sz = sizes[i];
                    byte dim = sz >= 256 ? (byte)0 : (byte)sz;
                    bw.Write(dim); // width
                    bw.Write(dim); // height
                    bw.Write((byte)0); // colors
                    bw.Write((byte)0); // reserved
                    bw.Write((ushort)1); // planes
                    bw.Write((ushort)32); // bpp
                    bw.Write((uint)images[i].Length);
                    bw.Write((uint)offset);
                    offset += images[i].Length;
                }

                for (int i = 0; i < images.Count; i++)
                {
                    bw.Write(images[i]);
                }
            }
        }

        private static GraphicsPath CreateRoundedRect(float x, float y, float w, float h, float r)
        {
            GraphicsPath path = new GraphicsPath();
            float d = r * 2f;
            path.AddArc(x, y, d, d, 180f, 90f);
            path.AddArc(x + w - d, y, d, d, 270f, 90f);
            path.AddArc(x + w - d, y + h - d, d, d, 0f, 90f);
            path.AddArc(x, y + h - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }
    }
}
