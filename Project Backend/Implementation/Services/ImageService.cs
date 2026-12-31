using TrafficControlSystem.Entities;
using TrafficControlSystem.Interface.Respositories;
using TrafficControlSystem.Interface.Services;
using TrafficControlSystem.Models.DTOs;

namespace TrafficControlSystem.Implementation.Services;

public class ImageService : IImageService
{
    private readonly IImageRepo _imageRepo;
    private readonly ICloudinaryService _cloudinaryService;

    public ImageService(IImageRepo imageRepo, ICloudinaryService cloudinaryService)
    {
        _imageRepo = imageRepo;
        _cloudinaryService = cloudinaryService;
    }

    public async Task<BaseResponse> CreateImage(CreateImageDto createImageDto)
    {
        if (createImageDto.ImageFile.Length > JpegValidator.MaxBytes) return BaseResponse.Fail("The image is too large.");
        using var stream = new MemoryStream();
        await createImageDto.ImageFile.CopyToAsync(stream);
        var bytes = stream.ToArray();
        var problem = JpegValidator.FindProblem(bytes);
        if (problem != null) return BaseResponse.Fail(problem);

        // Files on a container's own disk disappear at every deployment.
        var url = await _cloudinaryService.UploadImageAsync(
            $"lane-images/lane-{createImageDto.LaneId}/{Guid.NewGuid():N}", bytes);
        await _imageRepo.Create(new Images
        {
            LaneId = createImageDto.LaneId,
            ImageUrl = url,
            CreatedAt = DateTime.UtcNow
        });
        return BaseResponse.Ok("Image uploaded successfully.");
    }

    public async Task<ImagesResponse> GetRecentImages()
    {
        var images = await _imageRepo.GetLatestPerLane();
        return new ImagesResponse
        {
            Status = true,
            Message = images.Count == 0 ? "No images found." : "Images retrieved successfully.",
            Images = images.Select(x => new GetImageDto
            {
                Id = x.Id,
                LaneId = x.LaneId,
                ImageUrl = x.ImageUrl,
                CreatedAt = x.CreatedAt
            }).ToList()
        };
    }
}
