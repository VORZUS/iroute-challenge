using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace iRouteApi.Entities;

[Table("ProcessedFiles")]
public class ProcessedFile
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(500)]
    public string FileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "PROCESSING";

    public int TotalRecords { get; set; }
    public int ProcessedRecords { get; set; }
    public int RejectedRecords { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }

    [MaxLength(1000)]
    public string? ErrorMessage { get; set; }

    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
}
