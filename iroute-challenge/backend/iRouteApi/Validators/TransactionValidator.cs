using System.Globalization;
using iRouteApi.Entities;

namespace iRouteApi.Validators;

public class TransactionValidator
{
    private readonly HashSet<string> _existingKeys;

    public TransactionValidator(HashSet<string> existingKeys)
    {
        _existingKeys = existingKeys;
    }

    public (bool IsValid, string? RejectionReason, string? Account, decimal? Amount, DateTime? TransactionDate, string? DeduplicationKey)
        Validate(string? rawAccount, string? rawAmount, string? rawDate, int lineNumber)
    {
        // Check empty row
        if (string.IsNullOrWhiteSpace(rawAccount) && string.IsNullOrWhiteSpace(rawAmount) && string.IsNullOrWhiteSpace(rawDate))
        {
            return (false, "La fila está completamente vacía.", null, null, null, null);
        }

        // 1. Account is required
        if (string.IsNullOrWhiteSpace(rawAccount))
        {
            return (false, "La cuenta es obligatoria.", null, null, null, null);
        }

        // 2. Account must have exactly 10 characters
        if (rawAccount.Trim().Length != 10)
        {
            return (false, "La cuenta debe tener exactamente 10 dígitos.", null, null, null, null);
        }

        // 3. Account must contain only numbers
        if (!rawAccount.Trim().All(char.IsDigit))
        {
            return (false, "La cuenta debe contener solamente números.", null, null, null, null);
        }

        // 4. Amount is required
        if (string.IsNullOrWhiteSpace(rawAmount))
        {
            return (false, "El monto es obligatorio.", rawAccount.Trim(), null, null, null);
        }

        // 5. Amount must be numeric
        if (!decimal.TryParse(rawAmount.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var amount))
        {
            return (false, "El monto debe ser numérico.", rawAccount.Trim(), null, null, null);
        }

        // 6. Date is required
        if (string.IsNullOrWhiteSpace(rawDate))
        {
            return (false, "La fecha es obligatoria.", rawAccount.Trim(), Math.Round(amount, 2), null, null);
        }

        // 7. Date must have format dd/MM/yyyy
        if (!DateTime.TryParseExact(rawDate.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return (false, "La fecha debe tener el formato dd/MM/yyyy.", rawAccount.Trim(), Math.Round(amount, 2), null, null);
        }

        var normalizedAmount = Math.Round(amount, 2);
        var dedupKey = $"{rawAccount.Trim()}|{normalizedAmount.ToString(CultureInfo.InvariantCulture)}|{date:yyyy-MM-dd}";

        // 8. Check duplicate
        if (_existingKeys.Contains(dedupKey))
        {
            return (false, "La transacción está duplicada.", rawAccount.Trim(), normalizedAmount, date, dedupKey);
        }

        _existingKeys.Add(dedupKey);
        return (true, null, rawAccount.Trim(), normalizedAmount, date, dedupKey);
    }
}
