namespace MiniMarket.Domain.Inventory;

public enum StockMovementType
{
    InitialStock = 1,
    Adjustment = 2,
    Restock = 3,
    Sale = 4,
    Return = 5,
    Waste = 6,
    Purchase = 7,
    Count = 8,
    Refund = 9
}
