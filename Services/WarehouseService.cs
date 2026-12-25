using Storage.Data;
using Storage.Models;

namespace Storage.Services;

public sealed class WarehouseService(WarehouseRepository repository)
{
    private readonly WarehouseRepository _repository = repository;

    public void SaveCategory(Category item)
    {
        Require(item.Name, "Tên danh mục");
        _repository.SaveCategory(item);
    }

    public void SaveArea(StorageArea item)
    {
        Require(item.Name, "Tên khu vực");
        if (item.MinTemperature.HasValue && item.MaxTemperature.HasValue && item.MinTemperature > item.MaxTemperature)
            throw new InvalidOperationException("Nhiệt độ tối thiểu không được lớn hơn nhiệt độ tối đa.");
        _repository.SaveArea(item);
    }

    public void SaveSupplier(Supplier item)
    {
        Require(item.Name, "Tên nhà cung cấp");
        _repository.SaveSupplier(item);
    }

    public void SaveProduct(Product item)
    {
        Require(item.Code, "Mã sản phẩm");
        Require(item.Name, "Tên sản phẩm");
        Require(item.Unit, "Đơn vị tính");
        if (item.PurchasePrice < 0 || item.SalePrice < 0 || item.Stock < 0 || item.MinimumStock < 0)
            throw new InvalidOperationException("Giá và số lượng không được âm.");
        _repository.SaveProduct(item);
    }

    public string CreateImport(ReceiptDraft draft)
    {
        ValidateDraft(draft);
        if (!draft.SupplierId.HasValue) throw new InvalidOperationException("Vui lòng chọn nhà cung cấp.");
        if (draft.Lines.Any(line => line.UnitPrice < 0)) throw new InvalidOperationException("Đơn giá không được âm.");
        return _repository.CreateImport(draft);
    }

    public string CreateExport(ReceiptDraft draft)
    {
        ValidateDraft(draft);
        Require(draft.Recipient, "Người nhận");
        if (draft.Lines.Any(line => line.UnitPrice < 0)) throw new InvalidOperationException("Đơn giá không được âm.");
        return _repository.CreateExport(draft);
    }

    private static void ValidateDraft(ReceiptDraft draft)
    {
        if (draft.Lines.Count == 0) throw new InvalidOperationException("Phiếu phải có ít nhất một sản phẩm.");
        if (draft.Lines.Any(line => line.Quantity <= 0)) throw new InvalidOperationException("Số lượng phải lớn hơn 0.");
        if (draft.Lines.GroupBy(line => line.ProductId).Any(group => group.Count() > 1))
            throw new InvalidOperationException("Mỗi sản phẩm chỉ được thêm một lần vào phiếu.");
    }

    private static void Require(string value, string label)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException($"{label} không được để trống.");
    }
}
