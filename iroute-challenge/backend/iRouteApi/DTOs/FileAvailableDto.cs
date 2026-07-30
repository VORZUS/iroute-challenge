namespace iRouteApi.DTOs;

public class FileAvailableDto
{
    public string FileName { get; set; } = string.Empty;
    public long Size { get; set; }
    public DateTime LastModified { get; set; }
}
