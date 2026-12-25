using System.Data;
using Microsoft.Data.Sqlite;
using Storage.Models;

namespace Storage.Data;

public sealed class WarehouseRepository(Database database)
{
    private readonly Database _database = database;

    public DataTable GetCategories() => ReadTable("SELECT Id, Name AS [Tên danh mục], Description AS [Mô tả] FROM Categories ORDER BY Name");
    public DataTable GetAreas() => ReadTable("SELECT Id, Name AS [Khu vực], Conditions AS [Điều kiện bảo quản], MinTemperature AS [Nhiệt độ tối thiểu], MaxTemperature AS [Nhiệt độ tối đa] FROM StorageAreas ORDER BY Name");
    public DataTable GetSuppliers() => ReadTable("SELECT Id, Name AS [Nhà cung cấp], Phone AS [Điện thoại], Email AS [Email], Address AS [Địa chỉ] FROM Suppliers ORDER BY Name");
    public DataTable GetProducts(bool includeInactive = true) => ReadTable($"SELECT p.Id, p.CategoryId, p.StorageAreaId, p.IsActive, p.Code AS [Mã sản phẩm], p.Name AS [Tên sản phẩm], c.Name AS [Danh mục], a.Name AS [Khu vực], p.Unit AS [Đơn vị tính], p.PurchasePrice AS [Giá nhập], p.SalePrice AS [Giá bán], p.Stock AS [Tồn kho], p.MinimumStock AS [Ngưỡng tồn tối thiểu], CASE p.IsActive WHEN 1 THEN 'Đang bán' ELSE 'Ngừng bán' END AS [Trạng thái] FROM Products p JOIN Categories c ON c.Id=p.CategoryId JOIN StorageAreas a ON a.Id=p.StorageAreaId {(includeInactive ? "" : "WHERE p.IsActive=1")} ORDER BY p.Name");
    public DataTable GetInventory(string search = "", int? categoryId = null, int? areaId = null) => ReadTable("SELECT p.Code AS [Mã], p.Name AS [Sản phẩm], c.Name AS [Danh mục], a.Name AS [Khu vực], p.Unit AS [Đơn vị], p.Stock AS [Tồn kho], p.MinimumStock AS [Tồn tối thiểu], CASE WHEN p.Stock=0 THEN 'Hết hàng' WHEN p.Stock<=p.MinimumStock THEN 'Sắp hết' ELSE 'Đủ hàng' END AS [Cảnh báo] FROM Products p JOIN Categories c ON c.Id=p.CategoryId JOIN StorageAreas a ON a.Id=p.StorageAreaId WHERE (@search='' OR p.Code LIKE @like OR p.Name LIKE @like) AND (@category IS NULL OR p.CategoryId=@category) AND (@area IS NULL OR p.StorageAreaId=@area) ORDER BY p.Name", ("@search", search), ("@like", $"%{search}%"), ("@category", categoryId), ("@area", areaId));
    public DataTable GetProductChoices() => ReadTable("SELECT Id, Code || ' - ' || Name || ' (tồn: ' || COALESCE(Stock, 0) || ')' AS Display, COALESCE(Stock, 0) as Stock, COALESCE(PurchasePrice, 0) as PurchasePrice, COALESCE(SalePrice, 0) as SalePrice FROM Products WHERE IsActive=1 ORDER BY Name");
    public DataTable GetCategoryChoices() => ReadTable("SELECT Id, Name FROM Categories ORDER BY Name");
    public DataTable GetAreaChoices() => ReadTable("SELECT Id, Name FROM StorageAreas ORDER BY Name");
    public DataTable GetSupplierChoices() => ReadTable("SELECT Id, Name FROM Suppliers ORDER BY Name");

    public DataTable GetDashboard() => ReadTable("SELECT (SELECT COUNT(*) FROM Products WHERE IsActive=1) AS [Số sản phẩm], (SELECT COALESCE(SUM(Stock),0) FROM Products WHERE IsActive=1) AS [Tổng tồn kho], (SELECT COUNT(*) FROM Products WHERE IsActive=1 AND Stock<=MinimumStock) AS [Sản phẩm cần nhập], (SELECT COUNT(*) FROM ImportReceipts WHERE date(ReceiptDate)=date('now','localtime')) AS [Phiếu nhập hôm nay], (SELECT COUNT(*) FROM ExportReceipts WHERE date(ReceiptDate)=date('now','localtime')) AS [Phiếu xuất hôm nay]");
    public DataTable GetLowStock() => ReadTable("SELECT Code AS [Mã], Name AS [Sản phẩm], Stock AS [Tồn], MinimumStock AS [Tồn tối thiểu] FROM Products WHERE IsActive=1 AND Stock<=MinimumStock ORDER BY Stock");
    public DataTable GetHistory(DateTime from, DateTime to) => ReadTable("SELECT * FROM (SELECT 'Nhập' AS [Loại], r.Code AS [Mã phiếu], date(r.ReceiptDate) AS [Ngày], s.Name AS [Đối tượng], p.Code || ' - ' || p.Name AS [Sản phẩm], d.Quantity AS [Số lượng], d.UnitPrice AS [Đơn giá], d.Amount AS [Thành tiền] FROM ImportReceipts r JOIN Suppliers s ON s.Id=r.SupplierId JOIN ImportDetails d ON d.ReceiptId=r.Id JOIN Products p ON p.Id=d.ProductId WHERE date(r.ReceiptDate) BETWEEN date(@from) AND date(@to) UNION ALL SELECT 'Xuất', r.Code, date(r.ReceiptDate), r.Recipient, p.Code || ' - ' || p.Name, d.Quantity, d.UnitPrice, d.Quantity*d.UnitPrice FROM ExportReceipts r JOIN ExportDetails d ON d.ReceiptId=r.Id JOIN Products p ON p.Id=d.ProductId WHERE date(r.ReceiptDate) BETWEEN date(@from) AND date(@to)) ORDER BY [Ngày] DESC, [Mã phiếu]", ("@from", from.ToString("yyyy-MM-dd")), ("@to", to.ToString("yyyy-MM-dd")));
    public DataTable GetSupplierHistory(int supplierId) => ReadTable("SELECT r.Code AS [Mã phiếu], date(r.ReceiptDate) AS [Ngày nhập], p.Name AS [Sản phẩm], d.Quantity AS [Số lượng], d.UnitPrice AS [Đơn giá], d.Amount AS [Thành tiền] FROM ImportReceipts r JOIN ImportDetails d ON d.ReceiptId=r.Id JOIN Products p ON p.Id=d.ProductId WHERE r.SupplierId=@id ORDER BY r.ReceiptDate DESC", ("@id", supplierId));

    // Giá vốn = số lượng xuất x giá nhập bình quân tính đến ngày cuối kỳ (chưa có phiếu nhập thì dùng giá nhập của sản phẩm).
    // CAST AS REAL để DataTable không hiểu nhầm cột là số nguyên và cắt phần lẻ.
    public DataTable GetIncome(DateTime from, DateTime to, bool byCategory)
    {
        const string products = """
            WITH Cost AS (
                SELECT d.ProductId, SUM(d.Amount)/SUM(d.Quantity) AS UnitCost
                FROM ImportDetails d JOIN ImportReceipts r ON r.Id=d.ReceiptId
                WHERE date(r.ReceiptDate) <= date(@to) GROUP BY d.ProductId),
            Imported AS (
                SELECT d.ProductId, SUM(d.Quantity) AS Qty, SUM(d.Amount) AS Amount
                FROM ImportDetails d JOIN ImportReceipts r ON r.Id=d.ReceiptId
                WHERE date(r.ReceiptDate) BETWEEN date(@from) AND date(@to) GROUP BY d.ProductId),
            Exported AS (
                SELECT d.ProductId, SUM(d.Quantity) AS Qty, SUM(d.Quantity*d.UnitPrice) AS Amount
                FROM ExportDetails d JOIN ExportReceipts r ON r.Id=d.ReceiptId
                WHERE date(r.ReceiptDate) BETWEEN date(@from) AND date(@to) GROUP BY d.ProductId),
            Data AS (
                SELECT p.Code, p.Name, c.Id AS CategoryId, c.Name AS Category,
                    CAST(COALESCE(i.Qty,0) AS REAL) AS ImportQty, CAST(COALESCE(i.Amount,0) AS REAL) AS ImportAmount,
                    CAST(COALESCE(e.Qty,0) AS REAL) AS ExportQty, CAST(COALESCE(e.Amount,0) AS REAL) AS Revenue,
                    CAST(COALESCE(e.Qty,0)*COALESCE(k.UnitCost,p.PurchasePrice) AS REAL) AS CostOfSales
                FROM Products p JOIN Categories c ON c.Id=p.CategoryId
                LEFT JOIN Cost k ON k.ProductId=p.Id
                LEFT JOIN Imported i ON i.ProductId=p.Id
                LEFT JOIN Exported e ON e.ProductId=p.Id
                WHERE i.ProductId IS NOT NULL OR e.ProductId IS NOT NULL)

            """;
        var select = byCategory
            ? "SELECT Category AS [Danh mục], SUM(ImportAmount) AS [Chi phí nhập], SUM(Revenue) AS [Doanh thu], SUM(Revenue)-SUM(ImportAmount) AS [Thu trừ chi], SUM(CostOfSales) AS [Giá vốn hàng xuất], SUM(Revenue)-SUM(CostOfSales) AS [Lãi gộp] FROM Data GROUP BY CategoryId, Category ORDER BY [Doanh thu] DESC"
            : "SELECT Code AS [Mã], Name AS [Sản phẩm], Category AS [Danh mục], ImportQty AS [SL nhập], ImportAmount AS [Chi phí nhập], ExportQty AS [SL xuất], Revenue AS [Doanh thu], Revenue-ImportAmount AS [Thu trừ chi], CostOfSales AS [Giá vốn hàng xuất], Revenue-CostOfSales AS [Lãi gộp] FROM Data ORDER BY Revenue DESC, Name";
        return ReadTable(products + select, ("@from", from.ToString("yyyy-MM-dd")), ("@to", to.ToString("yyyy-MM-dd")));
    }

    public void SaveCategory(Category x) => Save("Categories", x.Id, ("Name", x.Name), ("Description", x.Description));
    public void SaveArea(StorageArea x) => Save("StorageAreas", x.Id, ("Name", x.Name), ("Conditions", x.Conditions), ("MinTemperature", x.MinTemperature), ("MaxTemperature", x.MaxTemperature));
    public void SaveSupplier(Supplier x) => Save("Suppliers", x.Id, ("Name", x.Name), ("Phone", x.Phone), ("Email", x.Email), ("Address", x.Address));
    // Khi sửa sản phẩm không ghi đè tồn kho: tồn chỉ thay đổi qua phiếu nhập/xuất.
    public void SaveProduct(Product x)
    {
        var values = new List<(string Name, object? Value)> { ("Code", x.Code), ("Name", x.Name), ("CategoryId", x.CategoryId), ("StorageAreaId", x.StorageAreaId), ("Unit", x.Unit), ("PurchasePrice", x.PurchasePrice), ("SalePrice", x.SalePrice), ("MinimumStock", x.MinimumStock), ("IsActive", x.IsActive ? 1 : 0) };
        if (x.Id == 0) values.Add(("Stock", x.Stock));
        Save("Products", x.Id, [.. values]);
    }

    public void DeactivateProduct(int id)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Products SET IsActive=0 WHERE Id=@id";
        Add(command, ("@id", id));
        command.ExecuteNonQuery();
    }

    public void Delete(string table, int id)
    {
        if (table is not ("Categories" or "StorageAreas" or "Suppliers")) throw new ArgumentOutOfRangeException(nameof(table));
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"DELETE FROM {table} WHERE Id=@id";
        Add(command, ("@id", id));
        try { command.ExecuteNonQuery(); }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            throw new InvalidOperationException("Không thể xóa vì bản ghi đang được sản phẩm hoặc phiếu khác sử dụng.", ex);
        }
    }

    public string CreateImport(ReceiptDraft draft)
    {
        var code = NewCode("PN");
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        var total = draft.Lines.Sum(line => line.Quantity * line.UnitPrice);
        Execute(connection, transaction, "INSERT INTO ImportReceipts(Code,SupplierId,ReceiptDate,Total) VALUES(@code,@supplier,@date,@total)", ("@code", code), ("@supplier", draft.SupplierId), ("@date", draft.ReceiptDate.ToString("yyyy-MM-dd")), ("@total", total));
        var receiptId = Convert.ToInt64(Scalar(connection, transaction, "SELECT last_insert_rowid()"));
        foreach (var line in draft.Lines)
        {
            var amount = line.Quantity * line.UnitPrice;
            Execute(connection, transaction, "INSERT INTO ImportDetails(ReceiptId,ProductId,Quantity,UnitPrice,Amount) VALUES(@receipt,@product,@quantity,@price,@amount)", ("@receipt", receiptId), ("@product", line.ProductId), ("@quantity", line.Quantity), ("@price", line.UnitPrice), ("@amount", amount));
            Execute(connection, transaction, "UPDATE Products SET Stock=Stock+@quantity, PurchasePrice=@price WHERE Id=@product", ("@quantity", line.Quantity), ("@price", line.UnitPrice), ("@product", line.ProductId));
        }
        transaction.Commit();
        return code;
    }

    public string CreateExport(ReceiptDraft draft)
    {
        var code = NewCode("PX");
        using var connection = _database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        Execute(connection, transaction, "INSERT INTO ExportReceipts(Code,Recipient,ReceiptDate,Reason) VALUES(@code,@recipient,@date,@reason)", ("@code", code), ("@recipient", draft.Recipient.Trim()), ("@date", draft.ReceiptDate.ToString("yyyy-MM-dd")), ("@reason", draft.Reason.Trim()));
        var receiptId = Convert.ToInt64(Scalar(connection, transaction, "SELECT last_insert_rowid()"));
        foreach (var line in draft.Lines)
        {
            Execute(connection, transaction, "UPDATE Products SET Stock=Stock-@quantity WHERE Id=@product AND IsActive=1 AND Stock>=@quantity", ("@quantity", line.Quantity), ("@product", line.ProductId));
            if (Convert.ToInt32(Scalar(connection, transaction, "SELECT changes()")) != 1)
                throw new InvalidOperationException("Sản phẩm không tồn tại, đã ngừng bán hoặc không đủ tồn kho. Phiếu xuất chưa được lưu.");
            Execute(connection, transaction, "INSERT INTO ExportDetails(ReceiptId,ProductId,Quantity,UnitPrice) VALUES(@receipt,@product,@quantity,@price)", ("@receipt", receiptId), ("@product", line.ProductId), ("@quantity", line.Quantity), ("@price", line.UnitPrice));
        }
        transaction.Commit();
        return code;
    }

    private void Save(string table, int id, params (string Name, object? Value)[] values)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        if (id == 0)
        {
            command.CommandText = $"INSERT INTO {table} ({string.Join(",", values.Select(v => v.Name))}) VALUES ({string.Join(",", values.Select((_, i) => $"@p{i}"))})";
        }
        else
        {
            command.CommandText = $"UPDATE {table} SET {string.Join(",", values.Select((v, i) => $"{v.Name}=@p{i}"))} WHERE Id=@id";
            Add(command, ("@id", id));
        }
        for (var i = 0; i < values.Length; i++) Add(command, ($"@p{i}", values[i].Value));
        try { command.ExecuteNonQuery(); }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == 2067)
        {
            throw new InvalidOperationException("Tên hoặc mã này đã tồn tại.", ex);
        }
    }

    private DataTable ReadTable(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = _database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        Add(command, parameters);
        using var reader = command.ExecuteReader();
        var table = new DataTable();
        table.Load(reader);
        return table;
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction transaction, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        Add(command, parameters);
        command.ExecuteNonQuery();
    }

    private static object? Scalar(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private static void Add(SqliteCommand command, params (string Name, object? Value)[] parameters)
    {
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
    }

    private static string NewCode(string prefix) => $"{prefix}{DateTime.Now:yyyyMMddHHmmssfff}{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
}
