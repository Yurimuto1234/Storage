namespace Storage.Models;

public sealed class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
}

public sealed class StorageArea
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Conditions { get; set; } = "";
    public decimal? MinTemperature { get; set; }
    public decimal? MaxTemperature { get; set; }
}

public sealed class Supplier
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
}

public sealed class Product
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int CategoryId { get; set; }
    public int StorageAreaId { get; set; }
    public string Unit { get; set; } = "";
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal Stock { get; set; }
    public decimal MinimumStock { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class ReceiptLine
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public sealed class ReceiptDraft
{
    public int? SupplierId { get; set; }
    public string Recipient { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTime ReceiptDate { get; set; } = DateTime.Today;
    public List<ReceiptLine> Lines { get; set; } = [];
}
