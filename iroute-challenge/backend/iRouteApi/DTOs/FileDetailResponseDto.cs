namespace iRouteApi.DTOs;

public class FileDetailResponseDto
{
    public FileDetailDto File { get; set; } = new();
    public PaginatedResponseDto<TransactionDto> Transactions { get; set; } = new();
}
