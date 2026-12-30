using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BuVenhMoRong.Core;
using BuVenhMoRong.UI;

// Vẽ WedgeDiagram ra PNG, dùng đúng control của BVM_CAUHINH.  Tham số: thư mục đích (mặc định docs)
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "window") { ShotWindow(args[1], args.Length > 2 && args[2] == "bim"); return 0; }
        string dir = args.Length > 0 ? args[0] : "docs";
        Directory.CreateDirectory(dir);
        Save(new WedgeDiagram(), new SectionSpec(), Path.Combine(dir, "nem-bu-venh.png"), 330);
        Save(new WedgeDiagram(), new SectionSpec { MillForMinThickness = true }, Path.Combine(dir, "nem-bu-venh-cao-nham.png"), 330);
        Save(new SectionDiagram(), new SectionSpec { ShoulderWidth = 0.5 }, Path.Combine(dir, "mat-cat-assembly.png"), 420);
        Save(new SectionDiagram(), BimSample(), Path.Combine(dir, "mat-cat-bim.png"), 420);
        return 0;
    }

    /// <summary>Chụp cửa sổ BVM_CAUHINH (đặt ngoài màn hình) để kiểm tra bố cục.</summary>
    /// <summary>Mẫu Chạy BIM: cấp 1 -> cấp 3 -> cấp 2 -> cạp mở rộng.</summary>
    private static SectionSpec BimSample()
    {
        var s = new SectionSpec { ShoulderWidth = 0.5, Bim = true };
        (s.Layout.X[0], s.Layout.Kind[0]) = (1.5, 1);
        (s.Layout.X[1], s.Layout.Kind[1]) = (2.5, 3);
        (s.Layout.X[2], s.Layout.Kind[2]) = (3.5, 2);
        s.Layout.KindEdge = BimLayout.NewWork;
        return s;
    }

    private static void ShotWindow(string path, bool bim)
    {
        var win = new ParamWindow(bim ? BimSample() : new SectionSpec { ShoulderWidth = 0.5 }, "Sửa 2 subassembly: 'BuVenhMoRong - Phải', 'BuVenhMoRong - Trái'.")
        { WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0, Width = 1100, Height = bim ? 1900 : 860 };
        win.Show();
        win.UpdateLayout();
        if (bim) { FindScroll(win)?.ScrollToEnd(); win.UpdateLayout(); }
        var root = (FrameworkElement)win.Content;
        var bmp = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen()) dc.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, root.ActualWidth, root.ActualHeight));
        bmp.Render(new DrawingVisual());
        var bg = new DrawingVisual();
        using (var dc = bg.RenderOpen()) { dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); }
        bmp.Render(bg); bmp.Render(dv);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(path); enc.Save(f);
        win.Close();
        Console.WriteLine("Đã ghi " + path);
    }

    private static System.Windows.Controls.ScrollViewer FindScroll(DependencyObject o)
    {
        if (o is System.Windows.Controls.ScrollViewer sv) return sv;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var r = FindScroll(VisualTreeHelper.GetChild(o, i)); if (r != null) return r; }
        return null;
    }

    private static void Save(FrameworkElement d, SectionSpec spec, string path, double h)
    {
        const double w = 1100, scale = 2;
        if (d is WedgeDiagram wd) wd.SetSpec(spec); else ((SectionDiagram)d).SetSpec(spec);
        d.Measure(new Size(w, h));
        d.Arrange(new Rect(0, 0, w, h));
        d.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)(w * scale), (int)(h * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bmp.Render(d);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(path);
        enc.Save(f);
        Console.WriteLine("Đã ghi " + path);
    }
}
