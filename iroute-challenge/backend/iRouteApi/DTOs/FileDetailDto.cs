namespace iRouteApi.DTOs;

public class FileDetailDto
{
    public int Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public int TotalRecords { get; set; }
    public int ProcessedRecords { get; set; }
    public int RejectedRecords { get; set; }
    public string Status { get; set; } = string.Empty;
}
