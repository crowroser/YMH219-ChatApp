using System.Drawing.Imaging;

namespace ChatServer;

internal static class ScreenshotRunner
{
    public static void Capture(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);

        using var form = new ServerForm();
        form.Show();
        Application.DoEvents();
        form.PrepareCapture();
        Application.DoEvents();
        Save(form, Path.Combine(outputDirectory, "chat-server.png"));
        form.Close();
    }

    private static void Save(Form form, string path)
    {
        using var bitmap = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.ClientSize));
        bitmap.Save(path, ImageFormat.Png);
    }
}
