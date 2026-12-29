using CleverSys.Domain.Common;
using CleverSys.Domain.Enums;

namespace CleverSys.Domain.Entities;

/// <summary>
/// تحويل مخزون بين مخازن (Stock Transfer) — مستند واحد بعملية شحن ثم استلام:
/// الشحن يخصم من مخزن المصدر، والاستلام يضيف لمخزن الوجهة، ويُسجَّل كل منهما
/// كحركة مخزون (TransferOut / TransferIn) في السجل. لا يُرحَّل قيد محاسبي لأن
/// التحويل الداخلي بين مخازن نفس المؤسسة لا يمس القوائم المالية.
/// </summary>
public class StockTransfer : AuditableEntity
{
    public string Number { get; private set; } = string.Empty;
    public DateTime TransferDate { get; private set; }

    public Guid FromWarehouseId { get; private set; }
    public Warehouse? FromWarehouse { get; private set; }

    public Guid ToWarehouseId { get; private set; }
    public Warehouse? ToWarehouse { get; private set; }

    public StockTransferStatus Status { get; private set; } = StockTransferStatus.Draft;
    public string? Notes { get; private set; }

    public DateTime? ShippedAt { get; private set; }
    public DateTime? ReceivedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public ICollection<StockTransferLine> Items { get; private set; } = [];

    protected StockTransfer()
    {
    }

    private StockTransfer(
        string number,
        Guid fromWarehouseId,
        Guid toWarehouseId,
        string? notes,
        DateTime transferDate)
    {
        Number = number;
        FromWarehouseId = fromWarehouseId;
        ToWarehouseId = toWarehouseId;
        Notes = notes;
        TransferDate = transferDate;
    }

    public static StockTransfer Create(
        string number,
        Guid fromWarehouseId,
        Guid toWarehouseId,
        string? notes = null,
        DateTime? transferDate = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        if (number.Trim().Length > 50)
        {
            throw new ArgumentException("رقم التحويل أطول من الحد المسموح.", nameof(number));
        }

        if (notes?.Trim().Length > 1000)
        {
            throw new ArgumentException("الملاحظات أطول من الحد المسموح.", nameof(notes));
        }

        if (fromWarehouseId == Guid.Empty)
        {
            throw new ArgumentException("مخزن المصدر مطلوب.", nameof(fromWarehouseId));
        }

        if (toWarehouseId == Guid.Empty)
        {
            throw new ArgumentException("مخزن الوجهة مطلوب.", nameof(toWarehouseId));
        }

        if (fromWarehouseId == toWarehouseId)
        {
            throw new ArgumentException("لا يمكن التحويل من مخزن إلى نفس المخزن.");
        }

        return new StockTransfer(number, fromWarehouseId, toWarehouseId, notes, transferDate ?? DateTime.Now);
    }

    public void AddItem(Guid itemId, decimal quantity)
    {
        EnsureDraft();
        if (Items.Any(i => i.ItemId == itemId))
        {
            throw new InvalidOperationException("الصنف مضاف بالفعل إلى هذا التحويل.");
        }

        var line = StockTransferLine.Create(Id, itemId, quantity);
        Items.Add(line);
        Touch();
    }

    /// <summary>الشحن: يخصم الكميات من مخزن المصدر وينقل المستند لحالة مُرسل.</summary>
    public void Ship()
    {
        EnsureDraft();
        if (Items.Count == 0)
        {
            throw new InvalidOperationException("لا يمكن شحن تحويل بلا أصناف.");
        }

        Status = StockTransferStatus.Sent;
        ShippedAt = DateTime.Now;
        Touch();
    }

    /// <summary>كل بنود التحويل اتاستلمت (مش بالضرورة في مرة واحدة).</summary>
    public bool AllLinesReceived => Items.Count > 0 && Items.All(l => l.IsFullyReceived);

    /// <summary>الاستلام: يضيف الكميات لمخزن الوجهة وينقل المستند لحالة مستلم.</summary>
    public void Receive()
    {
        if (Status != StockTransferStatus.Sent)
        {
            throw new InvalidOperationException("لا يمكن استلام تحويل لم يُرسل بعد.");
        }

        Status = StockTransferStatus.Received;
        ReceivedAt = DateTime.Now;
        Touch();
    }

    /// <summary>
    /// الإلغاء: مسودة تُلغى مباشرة، ومُرسل يُلغى بعد إعادة الكميات لمخزن المصدر
    /// (يستدعيه معالج الأمر بعد ترميم المخزون). المستلَم لا يمكن إلغاؤه.
    /// </summary>
    public void Cancel()
    {
        if (Status == StockTransferStatus.Received)
        {
            throw new InvalidOperationException("لا يمكن إلغاء تحويل تم استلامه بالفعل.");
        }

        if (Status == StockTransferStatus.Cancelled)
        {
            throw new InvalidOperationException("هذا التحويل ملغي بالفعل.");
        }

        Status = StockTransferStatus.Cancelled;
        Touch();
    }

    private void EnsureDraft()
    {
        if (Status != StockTransferStatus.Draft)
        {
            throw new InvalidOperationException("لا يمكن تعديل تحويل بعد شحنه.");
        }
    }
}