namespace TrafficControlSystem.Interface.Services;

public interface ICloudinaryService
{
    /// <summary>
    /// Stores a JPEG under a unique ID and returns its URL. An existing image is never
    /// overwritten. Throws ImageStorageException if the upload fails.
    /// </summary>
    Task<string> UploadImageAsync(string publicId, byte[] image);
}
