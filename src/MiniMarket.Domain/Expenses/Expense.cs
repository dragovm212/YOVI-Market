using MiniMarket.Domain.Sales;

namespace MiniMarket.Domain.Expenses;

public sealed class Expense
{
    private Expense() { }

    public Expense(string description, string category, decimal amount, PaymentMethod paymentMethod, string? note)
    {
        if (string.IsNullOrWhiteSpace(description)) throw new ArgumentException("Escribe una descripción para el gasto.", nameof(description));
        if (description.Trim().Length > 160) throw new ArgumentException("La descripción no puede superar 160 caracteres.", nameof(description));
        if (string.IsNullOrWhiteSpace(category)) throw new ArgumentException("Selecciona una categoría.", nameof(category));
        if (category.Trim().Length > 80) throw new ArgumentException("La categoría no puede superar 80 caracteres.", nameof(category));
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "El monto debe ser mayor que cero.");
        if (paymentMethod is not (PaymentMethod.Cash or PaymentMethod.Card or PaymentMethod.DigitalWallet)) throw new ArgumentOutOfRangeException(nameof(paymentMethod));
        if (note?.Length > 240) throw new ArgumentException("La nota no puede superar 240 caracteres.", nameof(note));

        Description = description.Trim();
        Category = category.Trim();
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        PaymentMethod = paymentMethod;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        CreatedAtUtc = DateTime.UtcNow;
    }

    public int Id { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }
    public string? Note { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
}
