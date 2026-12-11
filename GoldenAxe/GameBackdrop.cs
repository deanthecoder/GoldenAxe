using System;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace GoldenAxe;

internal sealed class GameBackdrop : Image, IDisposable
{
    private const int Block = 16;
    private const int Columns = ArcadeData.Width / Block;
    private const int Rows = ArcadeData.Height / Block;
    private readonly int[] m_colours = new int[Columns * Rows];
    private readonly WriteableBitmap m_bitmap = new(new PixelSize(Columns, Rows),
        new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);

    public GameBackdrop()
    {
        Source = m_bitmap;
        Stretch = Stretch.Fill;
        Opacity = 0.55;
        IsHitTestVisible = false;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.LowQuality);
    }

    public void Update(int[] frame, Size window)
    {
        if (Math.Abs(window.Width - window.Height * ArcadeData.Width / ArcadeData.Height) < 1)
            return;

        // Average 8 x 8 samples in each block. Linear magnification blends adjacent blocks.
        for (int row = 0; row < Rows; row++)
        for (int column = 0; column < Columns; column++)
        {
            int red = 0, green = 0, blue = 0;
            for (int y = 1; y < Block; y += 2)
            {
                int start = (row * Block + y) * ArcadeData.Width + column * Block;
                for (int x = 1; x < Block; x += 2)
                {
                    int pixel = frame[start + x];
                    red += (pixel >> 16) & 255;
                    green += (pixel >> 8) & 255;
                    blue += pixel & 255;
                }
            }
            m_colours[row * Columns + column] = unchecked((int)0xff000000) |
                ((red / 64) << 16) | ((green / 64) << 8) | (blue / 64);
        }

        using (var surface = m_bitmap.Lock())
        {
            for (int row = 0; row < Rows; row++)
                Marshal.Copy(m_colours, row * Columns, surface.Address + row * surface.RowBytes, Columns);
        }
        InvalidateVisual();
    }

    public void Dispose() => m_bitmap.Dispose();
}
