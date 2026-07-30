namespace iRouteApi.DTOs;

public class ProcessFileResponseDto
{
    public int FileId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public int Total { get; set; }
    public int Processed { get; set; }
    public int Rejected { get; set; }
    public string Status { get; set; } = string.Empty;
}
