namespace TrafficControlSystem.Implementation.Services;

public static class JpegValidator
{
    public const int MaxBytes = 2 * 1024 * 1024;

    /// <summary>Returns a description of the problem, or null if the image is acceptable.</summary>
    public static string? FindProblem(byte[] image)
    {
        if (image.Length == 0) return "The image is empty.";
        if (image.Length > MaxBytes) return $"The image is larger than {MaxBytes / 1024 / 1024} MB.";
        if (image.Length < 100 || image[0] != 0xFF || image[1] != 0xD8 || image[2] != 0xFF)
            return "The image is not a JPEG.";
        return null;
    }
}
