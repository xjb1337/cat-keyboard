param(
    [string]$SiameseOpen,
    [string]$SiameseBlink,
    [string]$BlueOpen,
    [string]$BlueBlink,
    [string]$SiamesePaws,
    [string]$BluePaws,
    [string]$OutDir = "e:\keyboard\assets\cats"
)

$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$code = @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class ChromaKeyer
{
    public static Bitmap RemoveGreenScreen(Bitmap src, int lowThresh, int highThresh)
    {
        int w = src.Width;
        int h = src.Height;
        Bitmap dst = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(dst))
        {
            g.DrawImage(src, 0, 0, w, h);
        }

        Rectangle rect = new Rectangle(0, 0, w, h);
        BitmapData data = dst.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int stride = data.Stride;
        byte[] buf = new byte[stride * h];
        Marshal.Copy(data.Scan0, buf, 0, buf.Length);

        // Step 1: Flood-fill background mask from outer borders where green clearly dominates
        bool[] bgReachable = new bool[w * h];
        Queue<int> q = new Queue<int>();

        Action<int, int> trySeed = delegate(int x, int y)
        {
            int idx = y * w + x;
            if (bgReachable[idx]) return;
            int off = y * stride + x * 4;
            int b = buf[off];
            int g = buf[off + 1];
            int r = buf[off + 2];
            int maxRB = r > b ? r : b;
            if (g - maxRB > lowThresh)
            {
                bgReachable[idx] = true;
                q.Enqueue(idx);
            }
        };

        for (int x = 0; x < w; x++) { trySeed(x, 0); trySeed(x, h - 1); }
        for (int y = 0; y < h; y++) { trySeed(0, y); trySeed(w - 1, y); }

        int[] dx = new int[] { -1, 1, 0, 0 };
        int[] dy = new int[] { 0, 0, -1, 1 };
        while (q.Count > 0)
        {
            int cur = q.Dequeue();
            int cx = cur % w;
            int cy = cur / w;
            for (int d = 0; d < 4; d++)
            {
                int nx = cx + dx[d];
                int ny = cy + dy[d];
                if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                int nidx = ny * w + nx;
                if (bgReachable[nidx]) continue;
                int off = ny * stride + nx * 4;
                int b = buf[off];
                int g = buf[off + 1];
                int r = buf[off + 2];
                int maxRB = r > b ? r : b;
                if (g - maxRB > lowThresh)
                {
                    bgReachable[nidx] = true;
                    q.Enqueue(nidx);
                }
            }
        }

        // Step 2: Expand 3px fringe mask around reachable background for smooth edge feather + despill
        bool[] nearBg = new bool[w * h];
        Array.Copy(bgReachable, nearBg, bgReachable.Length);
        for (int pass = 0; pass < 3; pass++)
        {
            bool[] next = new bool[w * h];
            Array.Copy(nearBg, next, nearBg.Length);
            for (int y = 1; y < h - 1; y++)
            {
                int row = y * w;
                for (int x = 1; x < w - 1; x++)
                {
                    int idx = row + x;
                    if (nearBg[idx]) continue;
                    if (nearBg[idx - 1] || nearBg[idx + 1] || nearBg[idx - w] || nearBg[idx + w])
                    {
                        next[idx] = true;
                    }
                }
            }
            nearBg = next;
        }

        // Step 3: Compute soft alpha & green despill
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int idx = y * w + x;
                int off = y * stride + x * 4;
                int b = buf[off];
                int g = buf[off + 1];
                int r = buf[off + 2];
                int maxRB = r > b ? r : b;
                int gExcess = g - maxRB;

                if (bgReachable[idx])
                {
                    if (gExcess >= highThresh)
                    {
                        buf[off] = 0;
                        buf[off + 1] = 0;
                        buf[off + 2] = 0;
                        buf[off + 3] = 0;
                    }
                    else
                    {
                        double t = (double)(gExcess - lowThresh) / (double)(highThresh - lowThresh);
                        if (t < 0) t = 0;
                        if (t > 1) t = 1;
                        // Gamma curve for crisper fur edges without green halo
                        double alpha = Math.Pow(1.0 - t, 1.45);
                        buf[off + 3] = (byte)(alpha * 255.0);
                        // Despill green completely on edge pixels
                        if (g > maxRB)
                        {
                            buf[off + 1] = (byte)((r + b) / 2);
                        }
                    }
                }
                else
                {
                    // Global green-bounce despill across all cat fur (safe for cream/brown/blue-grey fur & blue/copper eyes)
                    if (g > maxRB)
                    {
                        int avgRB = (r + b) / 2;
                        buf[off + 1] = nearBg[idx]
                            ? (byte)Math.Min(g, avgRB)
                            : (byte)Math.Min(g, (maxRB * 2 + avgRB) / 3);
                    }
                }
            }
        }

        Marshal.Copy(buf, 0, data.Scan0, buf.Length);
        dst.UnlockBits(data);
        return dst;
    }

    public static Rectangle FindOpaqueBounds(Bitmap bmp, int alphaThreshold)
    {
        int w = bmp.Width;
        int h = bmp.Height;
        int minX = w, minY = h, maxX = 0, maxY = 0;

        Rectangle rect = new Rectangle(0, 0, w, h);
        BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int stride = data.Stride;
        byte[] buf = new byte[stride * h];
        Marshal.Copy(data.Scan0, buf, 0, buf.Length);
        bmp.UnlockBits(data);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                byte a = buf[y * stride + x * 4 + 3];
                if (a >= alphaThreshold)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX <= minX || maxY <= minY) return new Rectangle(0, 0, w, h);
        return new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    public static Bitmap CropAndResize(Bitmap src, Rectangle crop, int maxWidth, int maxHeight)
    {
        double scale = Math.Min((double)maxWidth / crop.Width, (double)maxHeight / crop.Height);
        int tw = Math.Max(1, (int)Math.Round(crop.Width * scale));
        int th = Math.Max(1, (int)Math.Round(crop.Height * scale));

        Bitmap dst = new Bitmap(tw, th, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(dst))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.DrawImage(src, new Rectangle(0, 0, tw, th), crop, GraphicsUnit.Pixel);
        }
        return dst;
    }
}
"@

Add-Type -TypeDefinition $code -ReferencedAssemblies System.Drawing

function Process-Portrait($openPath, $blinkPath, $prefix) {
    $srcOpen = New-Object System.Drawing.Bitmap $openPath
    $keyedOpen = [ChromaKeyer]::RemoveGreenScreen($srcOpen, 14, 58)
    $bounds = [ChromaKeyer]::FindOpaqueBounds($keyedOpen, 25)
    # Add small 6px padding clamped to image bounds
    $x = [Math]::Max(0, $bounds.X - 6)
    $y = [Math]::Max(0, $bounds.Y - 6)
    $right = [Math]::Min($keyedOpen.Width, $bounds.Right + 6)
    $bottom = [Math]::Min($keyedOpen.Height, $bounds.Bottom)
    $crop = New-Object System.Drawing.Rectangle $x, $y, ($right - $x), ($bottom - $y)

    $finalOpen = [ChromaKeyer]::CropAndResize($keyedOpen, $crop, 440, 440)
    $finalOpen.Save((Join-Path $OutDir ($prefix + "_open.png")), [System.Drawing.Imaging.ImageFormat]::Png)
    $finalOpen.Dispose(); $keyedOpen.Dispose(); $srcOpen.Dispose()

    if ($blinkPath -and (Test-Path $blinkPath)) {
        $srcBlink = New-Object System.Drawing.Bitmap $blinkPath
        $keyedBlink = [ChromaKeyer]::RemoveGreenScreen($srcBlink, 14, 58)
        # Use exact same crop rectangle for subpixel alignment!
        $safeCrop = New-Object System.Drawing.Rectangle $x, $y, ([Math]::Min($crop.Width, $keyedBlink.Width - $x)), ([Math]::Min($crop.Height, $keyedBlink.Height - $y))
        $finalBlink = [ChromaKeyer]::CropAndResize($keyedBlink, $safeCrop, 440, 440)
        $finalBlink.Save((Join-Path $OutDir ($prefix + "_blink.png")), [System.Drawing.Imaging.ImageFormat]::Png)
        $finalBlink.Dispose(); $keyedBlink.Dispose(); $srcBlink.Dispose()
    }
}

function Process-Paws($sheetPath, $prefix) {
    $src = New-Object System.Drawing.Bitmap $sheetPath
    $keyed = [ChromaKeyer]::RemoveGreenScreen($src, 14, 56)
    $halfW = [int]($keyed.Width / 2)

    # Left half: raised paw with toe beans
    $leftBmp = $keyed.Clone((New-Object System.Drawing.Rectangle 0, 0, $halfW, $keyed.Height), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $lb = [ChromaKeyer]::FindOpaqueBounds($leftBmp, 25)
    $lx = [Math]::Max(0, $lb.X - 4); $ly = [Math]::Max(0, $lb.Y - 4)
    $lr = [Math]::Min($leftBmp.Width, $lb.Right + 4); $lbt = [Math]::Min($leftBmp.Height, $lb.Bottom + 4)
    $leftFinal = [ChromaKeyer]::CropAndResize($leftBmp, (New-Object System.Drawing.Rectangle $lx, $ly, ($lr - $lx), ($lbt - $ly)), 180, 210)
    $leftFinal.Save((Join-Path $OutDir ($prefix + "_paw_up.png")), [System.Drawing.Imaging.ImageFormat]::Png)
    $leftFinal.Dispose(); $leftBmp.Dispose()

    # Right half: tapping downward paw
    $rightBmp = $keyed.Clone((New-Object System.Drawing.Rectangle $halfW, 0, ($keyed.Width - $halfW), $keyed.Height), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $rb = [ChromaKeyer]::FindOpaqueBounds($rightBmp, 25)
    $rx = [Math]::Max(0, $rb.X - 4); $ry = [Math]::Max(0, $rb.Y - 4)
    $rr = [Math]::Min($rightBmp.Width, $rb.Right + 4); $rbt = [Math]::Min($rightBmp.Height, $rb.Bottom + 4)
    $rightFinal = [ChromaKeyer]::CropAndResize($rightBmp, (New-Object System.Drawing.Rectangle $rx, $ry, ($rr - $rx), ($rbt - $ry)), 190, 190)
    $rightFinal.Save((Join-Path $OutDir ($prefix + "_paw_down.png")), [System.Drawing.Imaging.ImageFormat]::Png)
    $rightFinal.Dispose(); $rightBmp.Dispose()

    $keyed.Dispose(); $src.Dispose()
}

Process-Portrait $SiameseOpen $SiameseBlink "siamese"
Process-Portrait $BlueOpen $BlueBlink "blue"
Process-Paws $SiamesePaws "siamese"
Process-Paws $BluePaws "blue"

Write-Host "Processed all transparent cat assets into $OutDir"
Get-ChildItem $OutDir -Filter "*.png" | Select-Object Name, Length
