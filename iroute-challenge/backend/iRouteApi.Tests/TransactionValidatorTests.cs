using System.Globalization;
using iRouteApi.Validators;

namespace iRouteApi.Tests;

public class TransactionValidatorTests
{
    private readonly HashSet<string> _emptyKeys = new();

    [Fact]
    public void Validate_FilaCompletamenteVacia_ReturnsRejected()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, account, amount, date, dedupKey) = validator.Validate("", "", "", 2);

        Assert.False(isValid);
        Assert.Equal("La fila está completamente vacía.", reason);
        Assert.Null(account);
        Assert.Null(amount);
        Assert.Null(date);
        Assert.Null(dedupKey);
    }

    [Fact]
    public void Validate_FilaCompletamenteVaciaConEspacios_ReturnsRejected()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, _, _, _, _) = validator.Validate("   ", "   ", "   ", 2);

        Assert.False(isValid);
        Assert.Equal("La fila está completamente vacía.", reason);
    }

    [Fact]
    public void Validate_CuentaVacia_ReturnsRejected()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, account, amount, date, dedupKey) = validator.Validate("", "100.50", "31/07/2026", 2);

        Assert.False(isValid);
        Assert.Equal("La cuenta es obligatoria.", reason);
        Assert.Null(account);
        Assert.Null(amount);
        Assert.Null(date);
        Assert.Null(dedupKey);
    }

    [Fact]
    public void Validate_CuentaCorta_ReturnsRejected()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, account, amount, date, dedupKey) = validator.Validate("12345", "100.50", "31/07/2026", 2);

        Assert.False(isValid);
        Assert.Equal("La cuenta debe tener exactamente 10 dígitos.", reason);
        Assert.Null(account);
        Assert.Null(amount);
        Assert.Null(date);
        Assert.Null(dedupKey);
    }

    [Fact]
    public void Validate_CuentaConLetras_ReturnsRejected()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, account, amount, date, dedupKey) = validator.Validate("20000000AB", "100.50", "31/07/2026", 2);

        Assert.False(isValid);
        Assert.Equal("La cuenta debe contener solamente números.", reason);
        Assert.Null(account);
        Assert.Null(amount);
        Assert.Null(date);
        Assert.Null(dedupKey);
    }

    [Fact]
    public void Validate_CuentaConCaracteresEspeciales_ReturnsRejected()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, _, _, _, _) = validator.Validate("2000-00-01", "100.50", "31/07/2026", 2);

        Assert.False(isValid);
        Assert.Equal("La cuenta debe contener solamente números.", reason);
    }

    [Fact]
    public void Validate_MontoVacio_ReturnsRejected()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, account, amount, date, dedupKey) = validator.Validate("2000000000", "", "31/07/2026", 2);

        Assert.False(isValid);
        Assert.Equal("El monto es obligatorio.", reason);
        Assert.Equal("2000000000", account);
        Assert.Null(amount);
        Assert.Null(date);
        Assert.Null(dedupKey);
    }

    [Fact]
    public void Validate_MontoNoNumerico_ReturnsRejected()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, account, amount, date, dedupKey) = validator.Validate("2000000000", "ABC", "31/07/2026", 2);

        Assert.False(isValid);
        Assert.Equal("El monto debe ser numérico.", reason);
        Assert.Equal("2000000000", account);
        Assert.Null(amount);
        Assert.Null(date);
        Assert.Null(dedupKey);
    }

    [Fact]
    public void Validate_MontoConComaComoSeparadorMiles_EsValido()
    {
        // With InvariantCulture, comma is treated as thousands separator
        // "100,50" is parsed as 10050
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, account, amount, date, dedupKey) = validator.Validate("2000000000", "100,50", "31/07/2026", 2);

        Assert.True(isValid);
        Assert.Null(reason);
        Assert.Equal("2000000000", account);
        Assert.Equal(10050m, amount);
        Assert.Equal(new DateTime(2026, 7, 31), date);
        Assert.Equal("2000000000|10050|2026-07-31", dedupKey);
    }

    [Fact]
    public void Validate_FechaVacia_ReturnsRejected()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, account, amount, date, dedupKey) = validator.Validate("2000000000", "100.50", "", 2);

        Assert.False(isValid);
        Assert.Equal("La fecha es obligatoria.", reason);
        Assert.Equal("2000000000", account);
        Assert.Equal(100.50m, amount);
        Assert.Null(date);
        Assert.Null(dedupKey);
    }

    [Fact]
    public void Validate_FechaInvalida_ReturnsRejected()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, account, amount, date, dedupKey) = validator.Validate("2000000000", "100.50", "31-07-2026", 2);

        Assert.False(isValid);
        Assert.Equal("La fecha debe tener el formato dd/MM/yyyy.", reason);
        Assert.Equal("2000000000", account);
        Assert.Equal(100.50m, amount);
        Assert.Null(date);
        Assert.Null(dedupKey);
    }

    [Fact]
    public void Validate_FechaFormatoIncorrecto_ReturnsRejected()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, _, _, _, _) = validator.Validate("2000000000", "100.50", "2026/07/31", 2);

        Assert.False(isValid);
        Assert.Equal("La fecha debe tener el formato dd/MM/yyyy.", reason);
    }

    [Fact]
    public void Validate_FilaValida_ReturnsAccepted()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, reason, account, amount, date, dedupKey) = validator.Validate("2000000000", "3241.71", "31/07/2026", 2);

        Assert.True(isValid);
        Assert.Null(reason);
        Assert.Equal("2000000000", account);
        Assert.Equal(3241.71m, amount);
        Assert.Equal(new DateTime(2026, 7, 31), date);
        Assert.Equal("2000000000|3241.71|2026-07-31", dedupKey);
    }

    [Fact]
    public void Validate_Duplicado_ReturnsRejected()
    {
        var existingKeys = new HashSet<string> { "2000000000|3241.71|2026-07-31" };
        var validator = new TransactionValidator(existingKeys);
        var (isValid, reason, account, amount, date, dedupKey) = validator.Validate("2000000000", "3241.71", "31/07/2026", 2);

        Assert.False(isValid);
        Assert.Equal("La transacción está duplicada.", reason);
        Assert.Equal("2000000000", account);
        Assert.Equal(3241.71m, amount);
        Assert.Equal(new DateTime(2026, 7, 31), date);
        Assert.Equal("2000000000|3241.71|2026-07-31", dedupKey);
    }

    [Fact]
    public void Validate_PrimeraValidaSegundaDuplicado_RechazaSegunda()
    {
        var validator = new TransactionValidator(_emptyKeys);
        
        // First valid transaction
        var (isValid1, _, _, _, _, _) = validator.Validate("2000000000", "100.00", "31/07/2026", 2);
        Assert.True(isValid1);

        // Second duplicate should be rejected
        var (isValid2, reason2, _, _, _, _) = validator.Validate("2000000000", "100.00", "31/07/2026", 3);
        Assert.False(isValid2);
        Assert.Equal("La transacción está duplicada.", reason2);
    }

    [Fact]
    public void Validate_MismaCuentaDiferenteMonto_AmbasValidas()
    {
        var validator = new TransactionValidator(_emptyKeys);
        
        var (isValid1, _, _, _, _, _) = validator.Validate("2000000000", "100.00", "31/07/2026", 2);
        Assert.True(isValid1);

        var (isValid2, _, _, _, _, _) = validator.Validate("2000000000", "200.00", "31/07/2026", 3);
        Assert.True(isValid2);
    }

    [Fact]
    public void Validate_MismaCuentaMismoMontoDiferenteFecha_AmbasValidas()
    {
        var validator = new TransactionValidator(_emptyKeys);
        
        var (isValid1, _, _, _, _, _) = validator.Validate("2000000000", "100.00", "31/07/2026", 2);
        Assert.True(isValid1);

        var (isValid2, _, _, _, _, _) = validator.Validate("2000000000", "100.00", "01/08/2026", 3);
        Assert.True(isValid2);
    }

    [Fact]
    public void Validate_MontoConDecimalesRedondeados_Correcto()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, _, account, amount, date, dedupKey) = validator.Validate("2000000000", "100.456", "31/07/2026", 2);

        Assert.True(isValid);
        Assert.Equal(100.46m, amount); // Math.Round(100.456, 2) = 100.46
        Assert.Equal("2000000000|100.46|2026-07-31", dedupKey);
    }

    [Fact]
    public void Validate_CuentaConEspacios_TrimCorrecto()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid, _, account, _, _, _) = validator.Validate("  2000000000  ", "100.50", "31/07/2026", 2);

        Assert.True(isValid);
        Assert.Equal("2000000000", account);
    }

    [Fact]
    public void Validate_OrdenValidacion_CuentaPrimero()
    {
        var validator = new TransactionValidator(_emptyKeys);
        // Empty account should fail before checking amount or date
        var (isValid, reason, _, _, _, _) = validator.Validate("", "ABC", "fecha-invalida", 2);

        Assert.False(isValid);
        Assert.Equal("La cuenta es obligatoria.", reason);
    }

    [Fact]
    public void Validate_OrdenValidacion_MontoAntesQueFecha()
    {
        var validator = new TransactionValidator(_emptyKeys);
        // Valid account, empty amount should fail before checking date
        var (isValid, reason, _, _, _, _) = validator.Validate("2000000000", "", "fecha-invalida", 2);

        Assert.False(isValid);
        Assert.Equal("El monto es obligatorio.", reason);
    }

    [Fact]
    public void Validate_LineNumberNoAfectaValidacion()
    {
        var validator = new TransactionValidator(_emptyKeys);
        var (isValid1, _, _, _, _, _) = validator.Validate("2000000000", "100.00", "31/07/2026", 999);
        Assert.True(isValid1);

        var (isValid2, _, _, _, _, _) = validator.Validate("2000000001", "200.00", "01/08/2026", 1);
        Assert.True(isValid2);
    }
}
