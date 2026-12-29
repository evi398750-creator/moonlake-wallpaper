using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;

class IconBuilder
{
    static void Star(Graphics g, Brush fill, float x, float y, float w, float h)
    {
        GraphicsPath shape = new GraphicsPath();
        shape.AddBezier(x, y-h, x+w*.13f, y-h*.23f, x+w*.22f, y-h*.13f, x+w, y);
        shape.AddBezier(x+w, y, x+w*.22f, y+h*.13f, x+w*.13f, y+h*.23f, x, y+h);
        shape.AddBezier(x, y+h, x-w*.13f, y+h*.23f, x-w*.22f, y+h*.13f, x-w, y);
        shape.AddBezier(x-w, y, x-w*.22f, y-h*.13f, x-w*.13f, y-h*.23f, x, y-h);
        g.FillPath(fill, shape);
        shape.Dispose();
    }
    static byte[] Draw(int size)
    {
        using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        using (var memory = new MemoryStream())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(size/256f, size/256f);
            var bg = new LinearGradientBrush(new Point(24, 20),new Point(225,236),Color.FromArgb(37,71,107),Color.FromArgb(7,14,30));
            var shape = new GraphicsPath();
            shape.AddArc(8,8,100,100,180,90);
            shape.AddArc(148,8,100,100,270,90);
            shape.AddArc(148,148,100,100,0,90);
            shape.AddArc(8,148,100,100,90,90);
            shape.CloseFigure();
            g.FillPath(bg,shape);
            var gold = new LinearGradientBrush(new Point(80, 30), new Point(170, 196), Color.FromArgb(255,250,224), Color.FromArgb(248,182,85));
            using (var ring = new Pen(gold, size > 24 ? 5 : 9))
            {
                g.DrawArc(ring,48,48,160,160,-32,146);
                g.DrawArc(ring,48,48,160,160,148,152);
            }
            g.FillEllipse(gold,60,52,137,149); g.FillEllipse(bg,100,30,132,132);
            Star(g,gold,170,98,40,49);
            Star(g,gold,115,65,16,24);
            bmp.Save(memory, ImageFormat.Png);
            return memory.ToArray();
        }
    }
    static void Main()
    {
        int[] sizes = {16,24,32,48,64,128,256};
        var images = new List<byte[]>();
        int offset = 6 + 16*sizes.Length;
        using (var output = new BinaryWriter(File.Create("Moon.ico")))
        {
            output.Write((short)0); output.Write((short)1); output.Write((short)sizes.Length);
            foreach (int size in sizes)
            {
                var b = Draw(size);
                images.Add(b);
                output.Write((byte)size); output.Write((byte)size); output.Write((short)0);
                output.Write((short)1); output.Write((short)32); output.Write(b.Length); output.Write(offset);
                offset += b.Length;
            }
            foreach (var bytes in images) output.Write(bytes);
        }
    }
}

