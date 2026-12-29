using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DesktopStreich.Animation;
using DesktopStreich.Capture;
using DesktopStreich.Scene;

namespace DesktopStreich
{
    /// Spielt den Streich unsichtbar durch und speichert Einzelbilder zu den gewünschten Sekunden.
    static class Preview
    {
        public static void Render(DesktopScene scene, Animator animator, string dir, string[] seconds)
        {
            Directory.CreateDirectory(dir);
            var size = new Size(scene.Snapshot.Bounds.Width, scene.Snapshot.Bounds.Height);
            double time = 0;
            foreach (string s in seconds)
            {
                double until = double.Parse(s, CultureInfo.InvariantCulture);
                animator.FastForward(until - time);
                time = until;
                scene.Root.Measure(size);
                scene.Root.Arrange(new Rect(size));
                scene.Root.UpdateLayout();
                var image = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
                image.Render(scene.Root);
                PixelBuffer.FromBitmap(image).SavePng(Path.Combine(dir, "t" + s + ".png"));
            }
        }
    }
}
