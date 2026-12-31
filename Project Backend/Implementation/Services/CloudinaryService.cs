using System.Net;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using TrafficControlSystem.Interface.Services;
using TrafficControlSystem.Models.DTOs;

namespace TrafficControlSystem.Implementation.Services;

public class CloudinaryService : ICloudinaryService
{
    private readonly Cloudinary? _cloudinary;

    public CloudinaryService(IConfiguration config)
    {
        var cloudName = config["Cloudinary:CloudName"];
        var apiKey = config["Cloudinary:ApiKey"];
        var apiSecret = config["Cloudinary:ApiSecret"];
        if (string.IsNullOrWhiteSpace(cloudName) || string.IsNullOrWhiteSpace(apiKey) ||
            string.IsNullOrWhiteSpace(apiSecret)) return;

        _cloudinary = new Cloudinary(new Account(cloudName, apiKey, apiSecret));
        _cloudinary.Api.Secure = true;
    }

    public async Task<string> UploadImageAsync(string publicId, byte[] image)
    {
        if (_cloudinary == null) throw new ImageStorageException("Cloudinary is not configured.");

        ImageUploadResult result;
        try
        {
            using var stream = new MemoryStream(image);
            result = await _cloudinary.UploadAsync(new ImageUploadParams
            {
                File = new FileDescription(publicId + ".jpg", stream),
                PublicId = publicId,
                Overwrite = false
            });
        }
        catch (Exception e)
        {
            throw new ImageStorageException("Cloudinary could not be reached.", e);
        }

        if (result.Error != null || result.StatusCode != HttpStatusCode.OK || result.SecureUrl == null)
            throw new ImageStorageException($"Cloudinary refused the image: {result.Error?.Message ?? result.StatusCode.ToString()}");
        return result.SecureUrl.ToString();
    }
}
