using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using CatKeyboard.Models;

namespace CatKeyboard.Services
{
    public static class IconFactory
    {
        public static Icon CreateCatIcon(CatVariant variant)
        {
            bool isBlue = (variant == CatVariant.Black);
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                Color fur = isBlue ? Color.FromArgb(118, 129, 148) : Color.FromArgb(245, 233, 216);
                Color earColor = isBlue ? Color.FromArgb(102, 113, 132) : Color.FromArgb(74, 52, 44);
                Color outline = isBlue ? Color.FromArgb(34, 38, 52) : Color.FromArgb(64, 46, 40);
                Color innerEar = isBlue ? Color.FromArgb(166, 134, 152) : Color.FromArgb(216, 152, 150);
                Color eye = isBlue ? Color.FromArgb(248, 178, 58) : Color.FromArgb(62, 156, 238);

                Point[] leftEar = new Point[] { new Point(5, 14), new Point(7, 3), new Point(15, 9) };
                Point[] rightEar = new Point[] { new Point(27, 14), new Point(25, 3), new Point(17, 9) };

                using (Brush earBrush = new SolidBrush(earColor))
                using (Brush furBrush = new SolidBrush(fur))
                using (Brush innerBrush = new SolidBrush(innerEar))
                using (Pen outPen = new Pen(outline, 2.1f))
                {
                    outPen.LineJoin = LineJoin.Round;
                    g.FillPolygon(earBrush, leftEar);
                    g.DrawPolygon(outPen, leftEar);
                    g.FillPolygon(earBrush, rightEar);
                    g.DrawPolygon(outPen, rightEar);

                    Point[] leftIn = new Point[] { new Point(8, 12), new Point(9, 6), new Point(13, 10) };
                    Point[] rightIn = new Point[] { new Point(24, 12), new Point(23, 6), new Point(19, 10) };
                    g.FillPolygon(innerBrush, leftIn);
                    g.FillPolygon(innerBrush, rightIn);

                    g.FillEllipse(furBrush, 4, 8, 24, 21);
                    g.DrawEllipse(outPen, 4, 8, 24, 21);
                }

                // Siamese seal-point face mask
                if (!isBlue)
                {
                    using (Brush maskBrush = new SolidBrush(Color.FromArgb(210, 76, 52, 42)))
                    {
                        g.FillEllipse(maskBrush, 8, 13, 16, 12);
                    }
                }

                // Eyes
                using (Brush eyeBrush = new SolidBrush(eye))
                using (Brush pupil = new SolidBrush(Color.FromArgb(22, 22, 32)))
                {
                    g.FillEllipse(eyeBrush, 9.2f, 14.5f, 4.6f, 4.8f);
                    g.FillEllipse(eyeBrush, 18.2f, 14.5f, 4.6f, 4.8f);
                    g.FillEllipse(pupil, 10.8f, 15.5f, 1.8f, 3.0f);
                    g.FillEllipse(pupil, 19.8f, 15.5f, 1.8f, 3.0f);
                }
                using (Brush shine = new SolidBrush(Color.White))
                {
                    g.FillEllipse(shine, 10.2f, 15.2f, 1.5f, 1.5f);
                    g.FillEllipse(shine, 19.2f, 15.2f, 1.5f, 1.5f);
                }

                using (Pen mouthPen = new Pen(isBlue ? outline : Color.FromArgb(236, 218, 200), 1.5f))
                {
                    mouthPen.StartCap = LineCap.Round;
                    mouthPen.EndCap = LineCap.Round;
                    g.DrawArc(mouthPen, 12.6f, 19.5f, 3.4f, 3.0f, 10, 160);
                    g.DrawArc(mouthPen, 16.0f, 19.5f, 3.4f, 3.0f, 10, 160);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }
    }
}
