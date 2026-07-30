namespace iRouteApi.DTOs;

public class TransactionDto
{
    public int Id { get; set; }
    public int LineNumber { get; set; }
    public string? RawAccount { get; set; }
    public string? RawAmount { get; set; }
    public string? RawDate { get; set; }
    public string? Account { get; set; }
    public decimal? Amount { get; set; }
    public DateTime? TransactionDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? RejectionReason { get; set; }
    public int ReprocessCount { get; set; }
}
