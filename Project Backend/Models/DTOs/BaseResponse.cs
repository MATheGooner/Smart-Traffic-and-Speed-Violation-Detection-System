namespace TrafficControlSystem.Models.DTOs;

public class BaseResponse
{
    public bool Status { get; set; }
    public string Message { get; set; } = "";

    public static BaseResponse Ok(string message) => new() { Status = true, Message = message };
    public static BaseResponse Fail(string message) => new() { Status = false, Message = message };
}

public class PagedResponse : BaseResponse
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int Total { get; set; }
}

/// <summary>A device reused an ID for a different event.</summary>
public class ConflictException : Exception
{
    public ConflictException(string message) : base(message) { }
}

/// <summary>The image service failed. The device should try again later.</summary>
public class ImageStorageException : Exception
{
    public ImageStorageException(string message, Exception? inner = null) : base(message, inner) { }
}
