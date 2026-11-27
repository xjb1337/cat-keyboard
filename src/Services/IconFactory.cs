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
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                Color fur = Color.FromArgb(245, 233, 216);
                Color earColor = Color.FromArgb(74, 52, 44);
                Color outline = Color.FromArgb(64, 46, 40);
                Color innerEar = Color.FromArgb(216, 152, 150);
                Color eye = Color.FromArgb(62, 156, 238);
                Color mouthColor = Color.FromArgb(236, 218, 200);

                if (variant == CatVariant.Black)
                {
                    fur = Color.FromArgb(118, 129, 148);
                    earColor = Color.FromArgb(102, 113, 132);
                    outline = Color.FromArgb(34, 38, 52);
                    innerEar = Color.FromArgb(166, 134, 152);
                    eye = Color.FromArgb(248, 178, 58);
                    mouthColor = outline;
                }
                else if (variant == CatVariant.Orange)
                {
                    fur = Color.FromArgb(242, 172, 92);
                    earColor = Color.FromArgb(216, 132, 54);
                    outline = Color.FromArgb(88, 48, 24);
                    innerEar = Color.FromArgb(242, 176, 168);
                    eye = Color.FromArgb(124, 198, 72);
                    mouthColor = outline;
                }
                else if (variant == CatVariant.Tuxedo)
                {
                    fur = Color.FromArgb(46, 50, 62);
                    earColor = Color.FromArgb(38, 41, 52);
                    outline = Color.FromArgb(22, 24, 34);
                    innerEar = Color.FromArgb(222, 156, 170);
                    eye = Color.FromArgb(74, 212, 136);
                    mouthColor = Color.FromArgb(52, 56, 68);
                }
                else if (variant == CatVariant.Calico)
                {
                    fur = Color.FromArgb(252, 246, 236);
                    earColor = Color.FromArgb(226, 134, 62);
                    outline = Color.FromArgb(66, 48, 40);
                    innerEar = Color.FromArgb(236, 170, 172);
                    eye = Color.FromArgb(218, 156, 54);
                    mouthColor = outline;
                }

                Point[] leftEar = new Point[] { new Point(5, 14), new Point(7, 3), new Point(15, 9) };
                Point[] rightEar = new Point[] { new Point(27, 14), new Point(25, 3), new Point(17, 9) };

                using (Brush earBrush = new SolidBrush(earColor))
                using (Brush rightEarBrush = new SolidBrush(variant == CatVariant.Calico ? Color.FromArgb(82, 58, 48) : earColor))
                using (Brush furBrush = new SolidBrush(fur))
                using (Brush innerBrush = new SolidBrush(innerEar))
                using (Pen outPen = new Pen(outline, 2.1f))
                {
                    outPen.LineJoin = LineJoin.Round;
                    g.FillPolygon(earBrush, leftEar);
                    g.DrawPolygon(outPen, leftEar);
                    g.FillPolygon(rightEarBrush, rightEar);
                    g.DrawPolygon(outPen, rightEar);

                    Point[] leftIn = new Point[] { new Point(8, 12), new Point(9, 6), new Point(13, 10) };
                    Point[] rightIn = new Point[] { new Point(24, 12), new Point(23, 6), new Point(19, 10) };
                    g.FillPolygon(innerBrush, leftIn);
                    g.FillPolygon(innerBrush, rightIn);

                    g.FillEllipse(furBrush, 4, 8, 24, 21);

                    // Breed markings
                    if (variant == CatVariant.White)
                    {
                        using (Brush maskBrush = new SolidBrush(Color.FromArgb(210, 76, 52, 42)))
                        {
                            g.FillEllipse(maskBrush, 8, 13, 16, 12);
                        }
                    }
                    else if (variant == CatVariant.Orange)
                    {
                        using (Pen stripe = new Pen(Color.FromArgb(182, 92, 32), 1.8f))
                        {
                            stripe.StartCap = LineCap.Round;
                            stripe.EndCap = LineCap.Round;
                            g.DrawLine(stripe, 16, 9, 16, 13);
                            g.DrawLine(stripe, 12.5f, 10, 13.5f, 13);
                            g.DrawLine(stripe, 19.5f, 10, 18.5f, 13);
                        }
                    }
                    else if (variant == CatVariant.Tuxedo)
                    {
                        using (Brush muzzle = new SolidBrush(Color.FromArgb(248, 249, 252)))
                        {
                            g.FillEllipse(muzzle, 9, 18, 14, 10);
                        }
                    }
                    else if (variant == CatVariant.Calico)
                    {
                        using (Brush orangePatch = new SolidBrush(Color.FromArgb(228, 138, 66)))
                        using (Brush darkPatch = new SolidBrush(Color.FromArgb(84, 58, 48)))
                        {
                            g.FillEllipse(orangePatch, 6, 9, 10, 8);
                            g.FillEllipse(darkPatch, 17, 10, 9, 7);
                        }
                    }

                    g.DrawEllipse(outPen, 4, 8, 24, 21);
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

                using (Pen mouthPen = new Pen(mouthColor, 1.5f))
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
