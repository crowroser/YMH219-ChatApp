namespace ChatServer;

internal static class ScreenshotRunner
{
    public static void Capture(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
    }
}
