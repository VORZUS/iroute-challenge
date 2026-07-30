using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace iRouteApi.Entities;

[Table("Transactions")]
public class Transaction
{
    [Key]
    public int Id { get; set; }

    public int ProcessedFileId { get; set; }

    public int LineNumber { get; set; }

    // Original values
    [MaxLength(50)]
    public string? RawAccount { get; set; }

    [MaxLength(50)]
    public string? RawAmount { get; set; }

    [MaxLength(20)]
    public string? RawDate { get; set; }

    // Converted values
    [MaxLength(10)]
    public string? Account { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? Amount { get; set; }

    public DateTime? TransactionDate { get; set; }

    // Result
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "PROCESSED";

    [MaxLength(500)]
    public string? RejectionReason { get; set; }

    [MaxLength(100)]
    public string? DeduplicationKey { get; set; }

    // Audit
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
    public int ReprocessCount { get; set; }

    // Navigation
    [ForeignKey(nameof(ProcessedFileId))]
    public ProcessedFile? ProcessedFile { get; set; }
}
