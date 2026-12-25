// 生成 MD3 风格应用图标：蓝色圆角方块 + 白色圆头下载箭头 → app-icon.png
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

static class GenIcon
{
    static int Main()
    {
        int size = 256;
        using (var bmp = new Bitmap(size, size))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            // 背景：圆角方块，primary 垂直渐变
            var rect = new Rectangle(16, 16, 224, 224);
            using (var path = Rounded(rect, 58))
            using (var brush = new LinearGradientBrush(rect,
                Color.FromArgb(255, 59, 105, 226),   // 下：#3B69E2
                Color.FromArgb(255, 43, 92, 215),    // 上：#2B5CD7
                LinearGradientMode.Vertical))
                g.FillPath(brush, path);

            // 白色下载箭头：竖线 + 两翼 + 托盘，圆头粗线条（MD3 filled icon 风格）
            using (var pen = new Pen(Color.White, 18f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            })
            {
                g.DrawLine(pen, 128, 70, 128, 136);
                g.DrawLines(pen, new[] { new Point(93, 113), new Point(128, 151), new Point(163, 113) });
                g.DrawLine(pen, 76, 164, 180, 164);
            }

            bmp.Save("app-icon.png", ImageFormat.Png);
        }
        Console.WriteLine("app-icon.png saved");
        return 0;
    }

    static GraphicsPath Rounded(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        int d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
