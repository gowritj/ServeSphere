namespace ServeSphere.Domain.Services;

public readonly record struct OrderPricingLine(decimal UnitPrice, int Quantity);

public static class OrderPricing
{
    public static decimal CalculateLineTotal(decimal unitPrice, int quantity)
    {
        if (unitPrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "Unit price cannot be negative.");
        }

        if (quantity is < 1 or > 50)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be between 1 and 50.");
        }

        return unitPrice * quantity;
    }

    public static decimal CalculateTotal(IEnumerable<OrderPricingLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var total = 0m;
        foreach (var line in lines)
        {
            total += CalculateLineTotal(line.UnitPrice, line.Quantity);
        }

        return total;
    }
}
