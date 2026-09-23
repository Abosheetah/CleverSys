using CleverSys.Domain.Common;

namespace CleverSys.Domain.Entities;

/// <summary>
/// بند تحويل المخزون — صنف + الكمية المنقولة (بالوحدة الأساسية).
/// </summary>
public class StockTransferLine : Entity
{
    public Guid StockTransferId { get; private set; }
    public StockTransfer? StockTransfer { get; private set; }

    public Guid ItemId { get; private set; }
    public Item? Item { get; private set; }

    public decimal Quantity { get; private set; }

    protected StockTransferLine()
    {
    }

    private StockTransferLine(Guid stockTransferId, Guid itemId, decimal quantity)
    {
        StockTransferId = stockTransferId;
        ItemId = itemId;
        Quantity = quantity;
    }

    public static StockTransferLine Create(Guid stockTransferId, Guid itemId, decimal quantity)
    {
        if (stockTransferId == Guid.Empty)
        {
            throw new ArgumentException("معرف التحويل مطلوب.", nameof(stockTransferId));
        }

        if (itemId == Guid.Empty)
        {
            throw new ArgumentException("معرف الصنف مطلوب.", nameof(itemId));
        }

        if (quantity <= 0 || decimal.Round(quantity, 4) != quantity)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "الكمية يجب أن تكون أكبر من صفر وبأربعة منازل عشرية كحد أقصى.");
        }

        return new StockTransferLine(stockTransferId, itemId, quantity);
    }
}