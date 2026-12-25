using Microsoft.Data.Sqlite;

namespace Storage.Data;

public sealed class Database
{
    private readonly string _connectionString;

    public Database()
    {
        var dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StorageWms");
        Directory.CreateDirectory(dataDirectory);
        var databasePath = Path.Combine(dataDirectory, "warehouse.db");
        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath, ForeignKeys = true }.ToString();
    }

    public SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys = ON;";
        command.ExecuteNonQuery();
        return connection;
    }

    public void Initialize()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Categories (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL UNIQUE CHECK(length(trim(Name)) > 0),
                Description TEXT NOT NULL DEFAULT ''
            );
            CREATE TABLE IF NOT EXISTS StorageAreas (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL UNIQUE CHECK(length(trim(Name)) > 0),
                Conditions TEXT NOT NULL DEFAULT '',
                MinTemperature REAL NULL,
                MaxTemperature REAL NULL,
                CHECK(MinTemperature IS NULL OR MaxTemperature IS NULL OR MinTemperature <= MaxTemperature)
            );
            CREATE TABLE IF NOT EXISTS Suppliers (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                Phone TEXT NOT NULL DEFAULT '',
                Email TEXT NOT NULL DEFAULT '',
                Address TEXT NOT NULL DEFAULT ''
            );
            CREATE TABLE IF NOT EXISTS Products (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Code TEXT NOT NULL UNIQUE CHECK(length(trim(Code)) > 0),
                Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
                CategoryId INTEGER NOT NULL REFERENCES Categories(Id) ON DELETE RESTRICT,
                StorageAreaId INTEGER NOT NULL REFERENCES StorageAreas(Id) ON DELETE RESTRICT,
                Unit TEXT NOT NULL CHECK(length(trim(Unit)) > 0),
                PurchasePrice REAL NOT NULL DEFAULT 0 CHECK(PurchasePrice >= 0),
                SalePrice REAL NOT NULL DEFAULT 0 CHECK(SalePrice >= 0),
                Stock REAL NOT NULL DEFAULT 0 CHECK(Stock >= 0),
                MinimumStock REAL NOT NULL DEFAULT 0 CHECK(MinimumStock >= 0),
                IsActive INTEGER NOT NULL DEFAULT 1 CHECK(IsActive IN (0,1))
            );
            CREATE TABLE IF NOT EXISTS ImportReceipts (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Code TEXT NOT NULL UNIQUE,
                SupplierId INTEGER NOT NULL REFERENCES Suppliers(Id) ON DELETE RESTRICT,
                ReceiptDate TEXT NOT NULL,
                Total REAL NOT NULL CHECK(Total >= 0)
            );
            CREATE TABLE IF NOT EXISTS ImportDetails (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ReceiptId INTEGER NOT NULL REFERENCES ImportReceipts(Id) ON DELETE RESTRICT,
                ProductId INTEGER NOT NULL REFERENCES Products(Id) ON DELETE RESTRICT,
                Quantity REAL NOT NULL CHECK(Quantity > 0),
                UnitPrice REAL NOT NULL CHECK(UnitPrice >= 0),
                Amount REAL NOT NULL CHECK(Amount >= 0)
            );
            CREATE TABLE IF NOT EXISTS ExportReceipts (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Code TEXT NOT NULL UNIQUE,
                Recipient TEXT NOT NULL,
                ReceiptDate TEXT NOT NULL,
                Reason TEXT NOT NULL DEFAULT ''
            );
            CREATE TABLE IF NOT EXISTS ExportDetails (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ReceiptId INTEGER NOT NULL REFERENCES ExportReceipts(Id) ON DELETE RESTRICT,
                ProductId INTEGER NOT NULL REFERENCES Products(Id) ON DELETE RESTRICT,
                Quantity REAL NOT NULL CHECK(Quantity > 0),
                UnitPrice REAL NOT NULL DEFAULT 0 CHECK(UnitPrice >= 0)
            );
            CREATE INDEX IF NOT EXISTS IX_Products_Category ON Products(CategoryId);
            CREATE INDEX IF NOT EXISTS IX_Products_Area ON Products(StorageAreaId);
            CREATE INDEX IF NOT EXISTS IX_ImportReceipts_Date ON ImportReceipts(ReceiptDate);
            CREATE INDEX IF NOT EXISTS IX_ExportReceipts_Date ON ExportReceipts(ReceiptDate);
            """;
        command.ExecuteNonQuery();

        MigrateExportUnitPrice(connection);

        // Insert sample data if tables are empty
        InsertSampleDataIfEmpty(connection);
    }

    // Database cũ chưa lưu đơn giá xuất: thêm cột và lấy giá bán hiện tại cho các phiếu đã có.
    private static void MigrateExportUnitPrice(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('ExportDetails') WHERE name='UnitPrice';";
        if ((long)command.ExecuteScalar()! > 0) return;

        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = """
            ALTER TABLE ExportDetails ADD COLUMN UnitPrice REAL NOT NULL DEFAULT 0 CHECK(UnitPrice >= 0);
            UPDATE ExportDetails SET UnitPrice = (SELECT SalePrice FROM Products WHERE Products.Id = ExportDetails.ProductId);
            """;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    private void InsertSampleDataIfEmpty(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();

        // Check if data already exists
        command.CommandText = "SELECT (SELECT COUNT(*) FROM Categories) + (SELECT COUNT(*) FROM StorageAreas) + (SELECT COUNT(*) FROM Suppliers) + (SELECT COUNT(*) FROM Products);";
        if ((long)command.ExecuteScalar()! > 0) return;

        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;

        // Insert sample categories
        command.CommandText = """
            INSERT INTO Categories (Name, Description) VALUES
            ('Điện tử', 'Các sản phẩm điện tử'),
            ('Hàng tiêu dùng', 'Các sản phẩm tiêu dùng hàng ngày'),
            ('Công cụ', 'Các công cụ và thiết bị');
            """;
        command.ExecuteNonQuery();

        // Insert sample storage areas
        command.CommandText = """
            INSERT INTO StorageAreas (Name, Conditions, MinTemperature, MaxTemperature) VALUES
            ('Khu vực lạnh', 'Nhiệt độ thấp', 5, 15),
            ('Khu vực bình thường', 'Nhiệt độ phòng', 15, 25),
            ('Khu vực khô', 'Độ ẩm thấp', NULL, NULL);
            """;
        command.ExecuteNonQuery();

        // Insert sample suppliers
        command.CommandText = """
            INSERT INTO Suppliers (Name, Phone, Email, Address) VALUES
            ('Công ty ABC', '0901234567', 'info@abc.com', '123 Đường Lê Lợi, TP.HCM'),
            ('Nhà cung cấp XYZ', '0989876543', 'contact@xyz.com', '456 Đường Nguyễn Huệ, Hà Nội'),
            ('Phân phối 123', '0912345678', 'sales@123.com', '789 Đường Trần Hưng Đạo, Đà Nẵng');
            """;
        command.ExecuteNonQuery();

        // Insert sample products with explicit Stock values (NOT NULL)
        command.CommandText = """
            INSERT INTO Products (Code, Name, CategoryId, StorageAreaId, Unit, PurchasePrice, SalePrice, Stock, MinimumStock, IsActive) VALUES
            ('SKU001', 'Laptop Dell XPS 13', 1, 2, 'cái', 15000000, 18000000, 10, 2, 1),
            ('SKU002', 'Chuột không dây Logitech', 1, 2, 'cái', 250000, 350000, 50, 10, 1),
            ('SKU003', 'Bàn phím cơ RGB', 1, 2, 'cái', 1500000, 2000000, 15, 3, 1),
            ('SKU004', 'Nước rửa tay Lifebuoy 500ml', 2, 2, 'chai', 25000, 35000, 100, 20, 1),
            ('SKU005', 'Khẩu trang y tế 50 cái', 2, 2, 'hộp', 50000, 70000, 80, 15, 1),
            ('SKU006', 'Tua vít đa năng', 3, 1, 'bộ', 150000, 200000, 25, 5, 1);
            """;
        command.ExecuteNonQuery();
        transaction.Commit();
    }
}
