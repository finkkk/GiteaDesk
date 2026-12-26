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

    /// <summary>
    /// 使用 GDI+ 动态绘制 GiteaDesk 状态图标，并打包多尺寸 PNG 压缩的 Windows ICO 文件。
    /// </summary>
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
                    bgTop = Color.FromArgb(100, 170, 44);
                    bgBottom = Color.FromArgb(74, 136, 28);
                }
                else if (state == TrayIconState.Starting)
                {
                    bgTop = Color.FromArgb(245, 168, 36);
                    bgBottom = Color.FromArgb(217, 119, 6);
                }
                else
                {
                    bgTop = Color.FromArgb(161, 161, 170);
                    bgBottom = Color.FromArgb(113, 113, 122);
                }

                // Fill nearly edge-to-edge so taskbar visual weight matches Unity / Steam / Office
                float pad = s * 0.02f;
                float badgeSize = s - pad * 2f;
                float corner = badgeSize * 0.24f;
                using (GraphicsPath badge = CreateRoundedRect(pad, pad, badgeSize, badgeSize, corner))
                using (LinearGradientBrush brush = new LinearGradientBrush(
                    new RectangleF(pad, pad, badgeSize, badgeSize),
                    bgTop, bgBottom, 60f))
                {
                    g.FillPath(brush, badge);
                }

                // Crisp, bold Gitea-inspired white teacup
                using (SolidBrush whiteBrush = new SolidBrush(Color.White))
                {
                    float penW = Math.Max(1.6f, s * 0.082f);
                    using (Pen handlePen = new Pen(Color.White, penW))
                    {
                        handlePen.StartCap = LineCap.Round;
                        handlePen.EndCap = LineCap.Round;
                        g.DrawArc(handlePen, s * 0.145f, s * 0.32f, s * 0.26f, s * 0.34f, 80f, 200f);
                    }

                    using (GraphicsPath cup = new GraphicsPath())
                    {
                        float cx = s * 0.27f;
                        float cy = s * 0.25f;
                        float cw = s * 0.57f;
                        float ch = s * 0.53f;
                        float rTop = s * 0.045f;
                        float rBot = s * 0.19f;

                        cup.AddArc(cx, cy, rTop * 2f, rTop * 2f, 180f, 90f);
                        cup.AddArc(cx + cw - rTop * 2f, cy, rTop * 2f, rTop * 2f, 270f, 90f);
                        cup.AddArc(cx + cw - rBot * 2f, cy + ch - rBot * 2f, rBot * 2f, rBot * 2f, 0f, 90f);
                        cup.AddArc(cx, cy + ch - rBot * 2f, rBot * 2f, rBot * 2f, 90f, 90f);
                        cup.CloseFigure();
                        g.FillPath(whiteBrush, cup);
                    }
                }

                // Git branch mark inside cup
                Color markColor = Color.FromArgb(
                    state == TrayIconState.Running ? 74 : (state == TrayIconState.Starting ? 200 : 113),
                    state == TrayIconState.Running ? 136 : (state == TrayIconState.Starting ? 110 : 113),
                    state == TrayIconState.Running ? 28 : (state == TrayIconState.Starting ? 10 : 122));

                float gitPenW = Math.Max(1.1f, s * 0.052f);
                using (Pen mp = new Pen(markColor, gitPenW))
                using (SolidBrush mb = new SolidBrush(markColor))
                {
                    mp.StartCap = LineCap.Round;
                    mp.EndCap = LineCap.Round;
                    float n1x = s * 0.46f, n1y = s * 0.405f;
                    float n2x = s * 0.555f, n2y = s * 0.62f;
                    float n3x = s * 0.65f, n3y = s * 0.455f;
                    g.DrawLine(mp, n1x, n1y, n2x, n2y);
                    g.DrawLine(mp, n1x + s * 0.032f, n1y + s * 0.075f, n3x, n3y);

                    float nr = Math.Max(1.1f, s * 0.056f);
                    g.FillEllipse(mb, n1x - nr, n1y - nr, nr * 2f, nr * 2f);
                    g.FillEllipse(mb, n2x - nr, n2y - nr, nr * 2f, nr * 2f);
                    g.FillEllipse(mb, n3x - nr, n3y - nr, nr * 2f, nr * 2f);
                }

                if (size >= 24)
                {
                    using (Pen sp = new Pen(Color.FromArgb(190, 255, 255, 255), Math.Max(1.2f, s * 0.038f)))
                    {
                        sp.StartCap = LineCap.Round;
                        sp.EndCap = LineCap.Round;
                        g.DrawLine(sp, s * 0.31f, s * 0.845f, s * 0.80f, s * 0.845f);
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
            // Include 20 & 40 for pixel-exact 125% DPI Windows 11 taskbar & shell rendering
            int[] sizes = new int[] { 16, 20, 24, 32, 40, 48, 64, 256 };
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
                bw.Write((ushort)0);
                bw.Write((ushort)1);
                bw.Write((ushort)sizes.Length);

                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    int sz = sizes[i];
                    byte dim = sz >= 256 ? (byte)0 : (byte)sz;
                    bw.Write(dim);
                    bw.Write(dim);
                    bw.Write((byte)0);
                    bw.Write((byte)0);
                    bw.Write((ushort)1);
                    bw.Write((ushort)32);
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
