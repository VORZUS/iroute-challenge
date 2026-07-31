namespace iRouteApi.DTOs;

public sealed record DemoResetStatusDto(
    bool IsReadyForProcessing,
    bool CanReset,
    string Message,
    string FileName,
    int? ProcessingId,
    int TotalTransactions,
    int ApprovedTransactions,
    int RejectedTransactions,
    int RelatedTransactions,
    bool PhysicalFileExists,
    int? MigrationCount);

public sealed record DemoResetResultDto(
    string Message,
    int ProcessedFiles,
    int Transactions,
    string CsvAvailable,
    string Migrations,
    string PhysicalFile);
