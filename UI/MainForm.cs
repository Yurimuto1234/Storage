using System.Data;
using System.Text;
using Storage.Data;
using Storage.Models;
using Storage.Services;

namespace Storage.UI;

public sealed class MainForm : Form
{
    private readonly WarehouseRepository _repository;
    private readonly WarehouseService _service;
    private readonly Panel _content = new() { Dock = DockStyle.Fill, Padding = new Padding(22), BackColor = Color.FromArgb(245, 247, 250) };
    private readonly Label _pageTitle = new() { Dock = DockStyle.Top, Height = 62, Font = new Font("Segoe UI", 20, FontStyle.Bold), ForeColor = Color.FromArgb(31, 41, 55), TextAlign = ContentAlignment.MiddleLeft };

    public MainForm(WarehouseRepository repository, WarehouseService service)
    {
        _repository = repository;
        _service = service;
        base.Text = "Quản lý kho hàng | WMS";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1080, 680);
        Size = new Size(1380, 850);
        Font = new Font("Segoe UI", 9.5F);
        // WinForms dock từ control cuối lên đầu: phần Fill phải ở trên cùng, tiêu đề ở dưới cùng.
        _content.ControlAdded += (_, e) =>
        {
            if (e.Control == _pageTitle) return;
            if (e.Control?.Dock == DockStyle.Fill) e.Control.BringToFront();
            _pageTitle.SendToBack();
        };
        BuildShell();
        ShowDashboard();
    }

    private void BuildShell()
    {
        var sidebar = new Panel { Dock = DockStyle.Left, Width = 235, BackColor = Color.FromArgb(24, 39, 61), Padding = new Padding(12) };
        var brand = new Label { Text = "◈  KHO HÀNG", Dock = DockStyle.Top, Height = 76, ForeColor = Color.White, Font = new Font("Segoe UI", 16, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter };
        sidebar.Controls.Add(brand);
        var menu = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(0, 12, 0, 0) };
        sidebar.Controls.Add(menu);
        menu.BringToFront();
        Controls.Add(_content);
        Controls.Add(sidebar);
        var links = new (string Label, Action Action)[]
        {
            ("Tổng quan", ShowDashboard), ("Sản phẩm", ShowProducts), ("Danh mục", ShowCategories),
            ("Khu vực lưu trữ", ShowAreas), ("Nhà cung cấp", ShowSuppliers), ("Nhập kho", () => ShowReceipt(true)),
            ("Xuất kho", () => ShowReceipt(false)), ("Tồn kho", ShowInventory), ("Thống kê & báo cáo", ShowReports),
            ("Thu nhập", ShowIncome)
        };
        foreach (var (label, action) in links)
        {
            var button = new Button { Text = label, Width = 207, Height = 46, FlatStyle = FlatStyle.Flat, ForeColor = Color.FromArgb(226, 232, 240), BackColor = Color.FromArgb(24, 39, 61), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(15, 0, 0, 0), Font = new Font("Segoe UI", 10) };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(43, 62, 89);
            button.Click += (_, _) => action();
            menu.Controls.Add(button);
        }
        _content.Controls.Add(_pageTitle);
    }

    private void PreparePage(string title)
    {
        foreach (Control control in _content.Controls.Cast<Control>().Where(control => control != _pageTitle).ToArray())
        {
            _content.Controls.Remove(control);
            control.Dispose();
        }
        if (!_content.Controls.Contains(_pageTitle)) _content.Controls.Add(_pageTitle);
        _pageTitle.Text = title;
    }

    private void ShowDashboard()
    {
        PreparePage("Tổng quan kho hàng");
        var data = _repository.GetDashboard();
        var cards = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 8, 0, 8) };
        foreach (DataColumn column in data.Columns)
        {
            var card = new Panel { Width = 240, Height = 88, BackColor = Color.White, Margin = new Padding(0, 0, 14, 10), Padding = new Padding(14) };
            card.Controls.Add(new Label { Text = column.ColumnName, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10, FontStyle.Bold), ForeColor = Color.FromArgb(71, 85, 105), TextAlign = ContentAlignment.MiddleLeft });
            card.Controls.Add(new Label { Text = Convert.ToString(data.Rows[0][column]) ?? "0", Dock = DockStyle.Right, Width = 100, Font = new Font("Segoe UI", 20, FontStyle.Bold), ForeColor = Color.FromArgb(37, 99, 235), TextAlign = ContentAlignment.MiddleCenter });
            cards.Controls.Add(card);
        }
        _content.Controls.Add(cards);
        var grid = CreateGrid(_repository.GetLowStock());
        var section = Section("Cảnh báo tồn thấp / hết hàng", grid);
        section.Dock = DockStyle.Fill;
        _content.Controls.Add(section);
    }

    private void ShowCategories() => ShowManagement("Danh mục", _repository.GetCategories, "Categories", new[] { Field.Text("Name", "Tên danh mục"), Field.Text("Description", "Mô tả") }, item => _service.SaveCategory((Category)item));
    private void ShowAreas() => ShowManagement("Khu vực lưu trữ", _repository.GetAreas, "StorageAreas", new[] { Field.Text("Name", "Tên khu vực", "Khu vực"), Field.Text("Conditions", "Điều kiện bảo quản"), Field.Optional("MinTemperature", "Nhiệt độ tối thiểu"), Field.Optional("MaxTemperature", "Nhiệt độ tối đa") }, item => _service.SaveArea((StorageArea)item));
    private void ShowSuppliers() => ShowManagement("Nhà cung cấp", _repository.GetSuppliers, "Suppliers", new[] { Field.Text("Name", "Tên nhà cung cấp", "Nhà cung cấp"), Field.Text("Phone", "Điện thoại"), Field.Text("Email", "Email"), Field.Text("Address", "Địa chỉ") }, item => _service.SaveSupplier((Supplier)item));

    private void ShowProducts()
    {
        var categories = _repository.GetCategoryChoices();
        var areas = _repository.GetAreaChoices();
        var fields = new[]
        {
            Field.Text("Code", "Mã sản phẩm"), Field.Text("Name", "Tên sản phẩm"), Field.Choice("CategoryId", "Danh mục", categories),
            Field.Choice("StorageAreaId", "Khu vực", areas), Field.Text("Unit", "Đơn vị tính"), Field.Number("PurchasePrice", "Giá nhập"),
            Field.Number("SalePrice", "Giá bán"), Field.Number("Stock", "Tồn kho ban đầu", "Tồn kho"), Field.Number("MinimumStock", "Ngưỡng tồn tối thiểu"), Field.Check("IsActive", "Đang kinh doanh")
        };
        ShowManagement("Sản phẩm", () => _repository.GetProducts(), null, fields, item => _service.SaveProduct((Product)item));
    }

    private void ShowManagement(string title, Func<DataTable> load, string? deleteTable, Field[] fields, Action<object> save)
    {
        PreparePage(title);
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        var table = load();
        var grid = CreateGrid(table);
        var add = MakeButton("Thêm mới", Color.FromArgb(37, 99, 235));
        var edit = MakeButton("Sửa thông tin", Color.FromArgb(71, 85, 105));
        var delete = MakeButton(deleteTable == null ? "Ngừng kinh doanh" : "Xóa", Color.FromArgb(220, 38, 38));
        var search = new TextBox { Width = 220, Height = 36, PlaceholderText = "Tìm kiếm...", Margin = new Padding(8, 2, 0, 0) };
        toolbar.Controls.AddRange([add, edit, delete, search]);
        void ApplyFilter()
        {
            var filtered = table.Clone();
            var term = search.Text.Trim();
            foreach (DataRow dataRow in table.Rows)
            {
                if (term.Length == 0 || table.Columns.Cast<DataColumn>().Where(column => column.DataType == typeof(string)).Any(column => (Convert.ToString(dataRow[column]) ?? "").Contains(term, StringComparison.CurrentCultureIgnoreCase)))
                    filtered.ImportRow(dataRow);
            }
            grid.DataSource = filtered;
        }
        search.TextChanged += (_, _) => ApplyFilter();
        if (deleteTable == "Suppliers")
        {
            var history = MakeButton("Lịch sử nhập", Color.FromArgb(8, 145, 178));
            history.Click += (_, _) =>
            {
                if (grid.CurrentRow?.DataBoundItem is not DataRowView selected) { MessageBox.Show(this, "Hãy chọn nhà cung cấp."); return; }
                using var window = new Form { Text = "Lịch sử nhập hàng - " + RowText(selected.Row, "Nhà cung cấp"), StartPosition = FormStartPosition.CenterParent, Size = new Size(900, 520), MinimumSize = new Size(700, 400) };
                window.Controls.Add(CreateGrid(_repository.GetSupplierHistory(Id(selected.Row))));
                window.ShowDialog(this);
            };
            toolbar.Controls.Add(history);
        }
        var refresh = new Action(() => { table = load(); ApplyFilter(); });
        add.Click += (_, _) => EditRecord(fields, null, save, refresh);
        edit.Click += (_, _) =>
        {
            if (grid.CurrentRow?.DataBoundItem is not DataRowView selected) { MessageBox.Show(this, "Hãy chọn một dòng."); return; }
            EditRecord(fields, selected.Row, save, refresh);
        };
        delete.Click += (_, _) =>
        {
            if (grid.CurrentRow?.DataBoundItem is not DataRowView selected) { MessageBox.Show(this, "Hãy chọn một dòng."); return; }
            var row = selected.Row;
            var message = deleteTable == null ? "Ngừng kinh doanh sản phẩm này?" : "Xóa bản ghi đã chọn?";
            if (MessageBox.Show(this, message, "Xác nhận", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                if (deleteTable == null) _repository.DeactivateProduct(Id(row));
                else _repository.Delete(deleteTable, Id(row));
                refresh();
            }
            catch (Exception ex) { ShowError(ex); }
        };
        var body = new Panel { Dock = DockStyle.Fill };
        body.Controls.Add(grid);
        _content.Controls.Add(body);
        _content.Controls.Add(toolbar);
    }

    private void EditRecord(Field[] fields, DataRow? row, Action<object> save, Action refresh)
    {
        using var dialog = new RecordDialog("Thông tin", fields, row);
        // Nhập sai thì báo lỗi và mở lại hộp thoại, giữ nguyên dữ liệu đã gõ.
        while (dialog.ShowDialog(this) == DialogResult.OK)
        {
            try { save(EntityValues.ToEntity(dialog.Values, row)); refresh(); return; }
            catch (Exception ex) { ShowError(ex); }
        }
    }

    private void ShowInventory()
    {
        PreparePage("Tồn kho");
        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56, WrapContents = false, Padding = new Padding(0, 5, 0, 0) };
        var search = new TextBox { Width = 220, PlaceholderText = "Tìm mã hoặc tên sản phẩm" };
        var category = ChoiceBox(_repository.GetCategoryChoices(), "Tất cả danh mục", 130);
        var area = ChoiceBox(_repository.GetAreaChoices(), "Tất cả khu vực", 150);
        var grid = CreateGrid(_repository.GetInventory());
        void RefreshGrid() => grid.DataSource = _repository.GetInventory(search.Text, SelectedId(category), SelectedId(area));
        var button = MakeButton("Lọc", Color.FromArgb(37, 99, 235));
        button.Click += (_, _) => RefreshGrid();
        search.TextChanged += (_, _) => RefreshGrid();
        category.SelectedIndexChanged += (_, _) => RefreshGrid();
        area.SelectedIndexChanged += (_, _) => RefreshGrid();
        filters.Controls.AddRange([search, category, area, button]);
        var body = new Panel { Dock = DockStyle.Fill };
        body.Controls.Add(grid);
        _content.Controls.Add(body);
        _content.Controls.Add(filters);
    }

    private void ShowReceipt(bool isImport)
    {
        try
        {
            PreparePage(isImport ? "Tạo phiếu nhập kho" : "Tạo phiếu xuất kho");
            var form = new TableLayoutPanel { Dock = DockStyle.Top, Height = 155, ColumnCount = 4, RowCount = 3, Padding = new Padding(0, 4, 0, 8) };
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115)); form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110)); form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            for (var i = 0; i < 3; i++) form.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3F));

            var supplier = ChoiceBox(_repository.GetSupplierChoices(), "Chọn nhà cung cấp", 200);
            var recipient = new TextBox { Dock = DockStyle.Fill };
            var date = new DateTimePicker { Dock = DockStyle.Left, Width = 180, Format = DateTimePickerFormat.Short };
            var reason = new TextBox { Dock = DockStyle.Fill };
            AddField(form, 0, 0, isImport ? "Nhà cung cấp" : "Người nhận", isImport ? supplier : recipient);
            AddField(form, 2, 0, "Ngày", date);
            if (!isImport) AddField(form, 0, 1, "Lý do xuất", reason);

            var product = ChoiceBox(_repository.GetProductChoices(), "Chọn sản phẩm", 300);
            var quantity = DecimalBox(0.001m, 100000000m, 1m, 3);
            var price = DecimalBox(0m, 1000000000m, 0m, 2);
            AddField(form, 0, 2, "Sản phẩm", product);
            AddField(form, 2, 2, "Số lượng", quantity);
            AddField(form, 2, 1, isImport ? "Đơn giá nhập" : "Đơn giá xuất", price);

            product.SelectedIndexChanged += (_, _) =>
            {
                if (product.SelectedItem is not DataRowView v) return;
                var value = v[isImport ? "PurchasePrice" : "SalePrice"];
                price.Value = value == DBNull.Value ? 0 : Math.Clamp(Convert.ToDecimal(value), price.Minimum, price.Maximum);
            };

            var lineTable = new DataTable();
            lineTable.Columns.Add("ProductId", typeof(int)); 
            lineTable.Columns.Add("Sản phẩm", typeof(string)); 
            lineTable.Columns.Add("Số lượng", typeof(decimal)); 
            lineTable.Columns.Add("Đơn giá", typeof(decimal)); 
            lineTable.Columns.Add("Thành tiền", typeof(decimal));

            var grid = CreateGrid(lineTable);
            if (grid.Columns.Contains("ProductId"))
                grid.Columns["ProductId"].Visible = false;

            var addLine = MakeButton("Thêm sản phẩm", Color.FromArgb(37, 99, 235));
            addLine.Click += (_, _) =>
            {
                try
                {
                    if (product.SelectedItem is not DataRowView selected || selected["Id"] == DBNull.Value) 
                    { 
                        MessageBox.Show(this, "Hãy chọn sản phẩm."); 
                        return; 
                    }

                    var productId = Convert.ToInt32(selected["Id"]);

                    if (lineTable.AsEnumerable().Any(r => r.Field<int>("ProductId") == productId)) 
                    { 
                        MessageBox.Show(this, "Sản phẩm đã có trong phiếu."); 
                        return; 
                    }

                    var qty = quantity.Value;

                    if (!isImport && selected.Row.Table.Columns.Contains("Stock"))
                    {
                        var stock_val = selected["Stock"];
                        var stock = stock_val != null && stock_val != DBNull.Value ? Convert.ToDecimal(stock_val) : 0;
                        if (qty > stock) 
                        { 
                            MessageBox.Show(this, "Số lượng vượt tồn kho hiện tại."); 
                            return; 
                        }
                    }

                    var displayName = Convert.ToString(selected["Display"] ?? "");
                    lineTable.Rows.Add(productId, displayName, qty, price.Value, qty * price.Value);
                }
                catch (Exception ex) 
                { 
                    ShowError(ex); 
                }
            };

            var removeLine = MakeButton("Bỏ dòng", Color.FromArgb(100, 116, 139));
            removeLine.Click += (_, _) => { if (grid.CurrentRow?.DataBoundItem is DataRowView line) line.Row.Delete(); lineTable.AcceptChanges(); };

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48 };
            var total = new Label { Text = "Tổng tiền: 0", AutoSize = true, Padding = new Padding(10), Font = new Font("Segoe UI", 10, FontStyle.Bold) };
            void UpdateTotal() => total.Text = $"Tổng tiền: {lineTable.AsEnumerable().Where(r => r.RowState != DataRowState.Deleted).Sum(r => r.Field<decimal>("Thành tiền")):N0}";
            lineTable.RowChanged += (_, _) => UpdateTotal();
            lineTable.RowDeleted += (_, _) => UpdateTotal();
            buttons.Controls.AddRange([addLine, removeLine, total]);

            var save = MakeButton(isImport ? "Lưu phiếu nhập" : "Lưu phiếu xuất", Color.FromArgb(22, 163, 74));
            save.Dock = DockStyle.Bottom;
            save.Height = 44;
            save.Click += (_, _) =>
            {
                try
                {
                    if (lineTable.Rows.Count == 0)
                    {
                        MessageBox.Show(this, "Phiếu phải có ít nhất 1 sản phẩm. Vui lòng thêm sản phẩm bằng nút 'Thêm sản phẩm'.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    if (isImport && SelectedId(supplier) == null)
                    {
                        MessageBox.Show(this, "Vui lòng chọn nhà cung cấp.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    if (!isImport && string.IsNullOrWhiteSpace(recipient.Text))
                    {
                        MessageBox.Show(this, "Vui lòng nhập tên người nhận.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }

                    var draft = new ReceiptDraft 
                    { 
                        SupplierId = isImport ? SelectedId(supplier) : null, 
                        Recipient = recipient.Text, 
                        Reason = reason.Text, 
                        ReceiptDate = date.Value.Date 
                    };
                    draft.Lines = lineTable.AsEnumerable().Select(r => new ReceiptLine 
                    { 
                        ProductId = r.Field<int>("ProductId"), 
                        Quantity = r.Field<decimal>("Số lượng"), 
                        UnitPrice = r.Field<decimal>("Đơn giá") 
                    }).ToList();

                    // Debug: Check if lines are populated
                    if (draft.Lines.Count == 0)
                    {
                        MessageBox.Show(this, $"Lỗi: Không thể thêm sản phẩm vào phiếu. LineTable có {lineTable.Rows.Count} hàng nhưng không thể đọc dữ liệu.", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    var code = isImport ? _service.CreateImport(draft) : _service.CreateExport(draft);
                    MessageBox.Show(this, $"Đã lưu phiếu {code} và cập nhật tồn kho.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    ShowReceipt(isImport);
                }
                catch (Exception ex) { ShowError(ex); }
            };

            var body = new Panel { Dock = DockStyle.Fill };
            body.Controls.Add(grid);
            body.Controls.Add(buttons);
            _content.Controls.Add(body);
            _content.Controls.Add(save);
            _content.Controls.Add(form);
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void ShowReports()
    {
        PreparePage("Thống kê & báo cáo nhập xuất");
        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 55, WrapContents = false, Padding = new Padding(0, 5, 0, 0) };
        var from = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 150, Value = DateTime.Today.AddMonths(-1) };
        var to = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 150 };
        var grid = CreateGrid(_repository.GetHistory(from.Value, to.Value));
        var reload = MakeButton("Xem báo cáo", Color.FromArgb(37, 99, 235));
        var summary = new Label { Dock = DockStyle.Bottom, Height = 34, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
        var current = (DataTable)grid.DataSource!;
        void UpdateSummary()
        {
            decimal Sum(string type) => current.AsEnumerable().Where(r => Convert.ToString(r["Loại"]) == type).Sum(r => Convert.ToDecimal(r["Thành tiền"]));
            summary.Text = $"Tổng tiền nhập: {Sum("Nhập"):N0}    |    Tổng tiền xuất: {Sum("Xuất"):N0}";
        }
        UpdateSummary();
        reload.Click += (_, _) =>
        {
            if (from.Value.Date > to.Value.Date) { MessageBox.Show(this, "Ngày bắt đầu phải trước ngày kết thúc."); return; }
            current = _repository.GetHistory(from.Value, to.Value);
            grid.DataSource = current;
            UpdateSummary();
        };
        var export = MakeButton("Xuất CSV", Color.FromArgb(22, 163, 74));
        export.Click += (_, _) => ExportCsv(current);
        filters.Controls.AddRange([new Label { Text = "Từ ngày", AutoSize = true, Padding = new Padding(0, 10, 4, 0) }, from, new Label { Text = "Đến ngày", AutoSize = true, Padding = new Padding(10, 10, 4, 0) }, to, reload, export]);
        var body = new Panel { Dock = DockStyle.Fill };
        body.Controls.Add(grid);
        _content.Controls.Add(body);
        _content.Controls.Add(filters);
        _content.Controls.Add(summary);
    }

    private void ShowIncome()
    {
        PreparePage("Thu nhập: chi phí nhập và doanh thu xuất");
        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 55, WrapContents = false, Padding = new Padding(0, 5, 0, 0) };
        var from = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 130, Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1) };
        var to = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 130 };
        var group = new ComboBox { Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
        group.Items.AddRange(new object[] { "Theo sản phẩm", "Theo danh mục" });
        group.SelectedIndex = 0;
        var view = MakeButton("Xem", Color.FromArgb(37, 99, 235));
        var export = MakeButton("Xuất CSV", Color.FromArgb(22, 163, 74));
        filters.Controls.AddRange([new Label { Text = "Từ ngày", AutoSize = true, Padding = new Padding(0, 10, 4, 0) }, from, new Label { Text = "Đến ngày", AutoSize = true, Padding = new Padding(10, 10, 4, 0) }, to, group, view, export]);

        var cards = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 4, 0, 4) };
        Label AddCard(string title)
        {
            var card = new Panel { Width = 250, Height = 82, BackColor = Color.White, Margin = new Padding(0, 0, 14, 8), Padding = new Padding(12) };
            var value = new Label { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 17, FontStyle.Bold), ForeColor = Color.FromArgb(37, 99, 235) };
            card.Controls.Add(value);
            card.Controls.Add(new Label { Text = title, Dock = DockStyle.Top, Height = 22, ForeColor = Color.FromArgb(71, 85, 105) });
            cards.Controls.Add(card);
            return value;
        }
        var cost = AddCard("Tổng chi phí nhập");
        var revenue = AddCard("Tổng doanh thu xuất");
        var difference = AddCard("Thu trừ chi");
        var profit = AddCard("Lãi gộp (doanh thu - giá vốn)");

        var current = _repository.GetIncome(from.Value, to.Value, false);
        var grid = CreateGrid(current);
        grid.DataBindingComplete += (_, _) =>
        {
            foreach (DataGridViewColumn column in grid.Columns)
                column.DefaultCellStyle.Format = column.DataPropertyName.StartsWith("SL ") ? "#,##0.###" : "N0";
        };

        void Show(Label label, decimal value)
        {
            label.Text = $"{value:N0}";
            label.ForeColor = value < 0 ? Color.FromArgb(220, 38, 38) : Color.FromArgb(37, 99, 235);
        }
        void UpdateCards()
        {
            decimal Sum(string column) => current.AsEnumerable().Sum(r => Convert.ToDecimal(r[column]));
            Show(cost, Sum("Chi phí nhập"));
            Show(revenue, Sum("Doanh thu"));
            Show(difference, Sum("Thu trừ chi"));
            Show(profit, Sum("Lãi gộp"));
        }
        void Reload()
        {
            if (from.Value.Date > to.Value.Date) { MessageBox.Show(this, "Ngày bắt đầu phải trước ngày kết thúc."); return; }
            try
            {
                current = _repository.GetIncome(from.Value, to.Value, group.SelectedIndex == 1);
                grid.DataSource = current;
                UpdateCards();
            }
            catch (Exception ex) { ShowError(ex); }
        }
        view.Click += (_, _) => Reload();
        group.SelectedIndexChanged += (_, _) => Reload();
        export.Click += (_, _) => ExportCsv(current);
        UpdateCards();

        var body = new Panel { Dock = DockStyle.Fill };
        body.Controls.Add(grid);
        _content.Controls.Add(body);
        _content.Controls.Add(cards);
        _content.Controls.Add(filters);
    }

    private void ExportCsv(DataTable table)
    {
        using var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"bao-cao-{DateTime.Today:yyyyMMdd}.csv" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        static string Escape(object value)
        {
            var text = Convert.ToString(value) ?? "";
            // Chặn Excel hiểu chuỗi người dùng nhập là công thức.
            if (value is string && text.Length > 0 && "=+-@".Contains(text[0])) text = "'" + text;
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        try
        {
            var lines = new List<string> { string.Join(",", table.Columns.Cast<DataColumn>().Select(c => Escape(c.ColumnName))) };
            lines.AddRange(table.Rows.Cast<DataRow>().Select(r => string.Join(",", r.ItemArray.Select(v => Escape(v!)))));
            File.WriteAllLines(dialog.FileName, lines, new UTF8Encoding(true));
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private static DataGridView CreateGrid(object source)
    {
        var grid = new DataGridView { Dock = DockStyle.Fill, DataSource = source, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCellsExceptHeader, BackgroundColor = Color.White, BorderStyle = BorderStyle.None, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, EnableHeadersVisualStyles = false };
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(226, 232, 240);
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        grid.ColumnHeadersHeight = 38;
        grid.RowTemplate.Height = 32;

        void HideInternalColumns()
        {
            foreach (var hidden in new[] { "Id", "ProductId", "CategoryId", "StorageAreaId", "IsActive" })
                if (grid.Columns.Contains(hidden)) grid.Columns[hidden].Visible = false;

            // Set minimum width for all visible columns to ensure content is visible
            foreach (DataGridViewColumn column in grid.Columns)
            {
                if (column.Visible)
                {
                    column.MinimumWidth = 100;
                }
            }
        }
        HideInternalColumns();
        grid.DataBindingComplete += (_, _) => HideInternalColumns();
        return grid;
    }

    private static Panel Section(string title, Control content)
    {
        var panel = new Panel { Padding = new Padding(0, 8, 0, 0) };
        panel.Controls.Add(content);
        panel.Controls.Add(new Label { Text = title, Dock = DockStyle.Top, Height = 38, Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = Color.FromArgb(51, 65, 85) });
        return panel;
    }

    private static Button MakeButton(string text, Color color)
    {
        var button = new Button { Text = text, Width = 145, Height = 38, BackColor = color, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 0, 8, 5), Font = new Font("Segoe UI", 9, FontStyle.Bold) };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private static ComboBox ChoiceBox(DataTable source, string prompt, int width)
    {
        var displayColumn = source.Columns.Contains("Display") ? "Display" : "Name";

        var combo = new ComboBox { Width = width, DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = displayColumn, ValueMember = "Id" };

        var choices = source.Copy();
        var promptRow = choices.NewRow();
        promptRow["Id"] = DBNull.Value;
        promptRow[displayColumn] = prompt;
        choices.Rows.InsertAt(promptRow, 0);

        // ComboBox chưa gắn vào form thì không có BindingContext nên Items rỗng.
        combo.BindingContext = new BindingContext();
        combo.DataSource = choices;
        combo.SelectedIndex = 0;

        return combo;
    }

    private static int? SelectedId(ComboBox combo)
    {
        if (combo.SelectedValue == null || combo.SelectedValue == DBNull.Value || !int.TryParse(Convert.ToString(combo.SelectedValue), out var id) || id == 0) return null;
        return id;
    }

    private static NumericUpDown DecimalBox(decimal min, decimal max, decimal value, int decimals) => new() { Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max), DecimalPlaces = decimals, Increment = decimals == 0 ? 1 : 0.1m, Width = 180 };
    private static void AddField(TableLayoutPanel panel, int column, int row, string label, Control control)
    {
        panel.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, column, row);
        control.Dock = DockStyle.Fill;
        panel.Controls.Add(control, column + 1, row);
    }
    private static int Id(DataRow row) => Convert.ToInt32(row["Id"]);
    private static string RowText(DataRow row, string name) => Convert.ToString(row[name]) ?? "";

    private void InitializeComponent()
    {

    }

    private static void ShowError(Exception ex) => MessageBox.Show(ex.Message, "Không thể thực hiện", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    private sealed class Field(string key, string label, FieldKind kind, DataTable? choices = null, string? column = null)
    {
        public string Key { get; } = key;
        public string Label { get; } = label;
        public FieldKind Kind { get; } = kind;
        public DataTable? Choices { get; } = choices;
        // Tên cột trên lưới dữ liệu, khi khác với Key/Label.
        public string Column { get; } = column ?? label;
        public static Field Text(string key, string label, string? column = null) => new(key, label, FieldKind.Text, column: column);
        public static Field Number(string key, string label, string? column = null) => new(key, label, FieldKind.Number, column: column);
        public static Field Optional(string key, string label) => new(key, label, FieldKind.OptionalNumber);
        public static Field Choice(string key, string label, DataTable choices) => new(key, label, FieldKind.Choice, choices);
        public static Field Check(string key, string label) => new(key, label, FieldKind.Check);
    }
    private enum FieldKind { Text, Number, OptionalNumber, Choice, Check }

    private sealed class RecordDialog : Form
    {
        private readonly Dictionary<string, Control> _inputs = [];
        private readonly HashSet<string> _optionalNumbers = [];
        public RecordDialog(string title, Field[] fields, DataRow? row)
        {
            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            Width = 540; Height = Math.Max(250, fields.Length * 58 + 100);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2, RowCount = fields.Length + 1, AutoScroll = true };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (var i = 0; i < fields.Length; i++)
            {
                var field = fields[i];
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
                layout.Controls.Add(new Label { Text = field.Label, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, i);
                Control input;
                if (field.Kind == FieldKind.Number) input = DecimalBox(0m, 1000000000m, 0, field.Key.EndsWith("Stock") ? 3 : 2);
                else if (field.Kind == FieldKind.Check) input = new CheckBox { Text = field.Label, Dock = DockStyle.Left, Checked = true };
                else if (field.Kind == FieldKind.Choice) input = ChoiceBox(field.Choices!, "Chọn", 300);
                else input = new TextBox { Dock = DockStyle.Fill };
                if (row != null)
                {
                    var valueColumn = row.Table.Columns.Contains(field.Key) ? field.Key : field.Column;
                    if (row.Table.Columns.Contains(valueColumn))
                    {
                        if (input is TextBox text) text.Text = Convert.ToString(row[valueColumn]) ?? "";
                        if (input is NumericUpDown number) number.Value = Math.Clamp(row[valueColumn] == DBNull.Value ? 0 : Convert.ToDecimal(row[valueColumn]), number.Minimum, number.Maximum);
                        if (input is CheckBox check) check.Checked = Convert.ToString(row[valueColumn]) is "Đang bán" or "True" or "1";
                    }
                    if (input is ComboBox combo && row.Table.Columns.Contains(field.Key)) combo.SelectedValue = Convert.ToInt32(row[field.Key]);
                }
                if (row != null && field.Key == "Stock") input.Enabled = false;
                if (field.Kind == FieldKind.OptionalNumber) _optionalNumbers.Add(field.Key);
                input.Dock = DockStyle.Fill;
                _inputs[field.Key] = input;
                layout.Controls.Add(input, 1, i);
            }
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var ok = MakeButton("Lưu", Color.FromArgb(37, 99, 235)); ok.DialogResult = DialogResult.OK;
            var cancel = MakeButton("Hủy", Color.FromArgb(100, 116, 139)); cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.AddRange([ok, cancel]);
            layout.Controls.Add(buttons, 0, fields.Length); layout.SetColumnSpan(buttons, 2);
            Controls.Add(layout);
            AcceptButton = ok; CancelButton = cancel;
        }

        public Dictionary<string, object?> Values
        {
            get
            {
                var values = new Dictionary<string, object?>();
                foreach (var (key, control) in _inputs)
                {
                    values[key] = control switch
                    {
                        TextBox text when _optionalNumbers.Contains(key) => ParseOptional(text.Text),
                        TextBox text => text.Text.Trim(),
                        NumericUpDown number => number.Value,
                        CheckBox check => check.Checked,
                        ComboBox combo => SelectedId(combo) ?? throw new InvalidOperationException("Vui lòng chọn đầy đủ danh mục và khu vực."),
                        _ => throw new InvalidOperationException("Loại dữ liệu không hợp lệ.")
                    };
                }
                return values;
            }
        }
    }

    private static object? ParseOptional(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (decimal.TryParse(text.Trim(), out var number)) return number;
        throw new InvalidOperationException("Nhiệt độ phải là số (hoặc để trống).");
    }

    private static class EntityValues
    {
        public static object ToEntity(Dictionary<string, object?> values, DataRow? row)
        {
            if (values.ContainsKey("Code")) return ToProduct(values, row == null ? 0 : Id(row));
            if (values.ContainsKey("Conditions")) return new StorageArea { Id = row == null ? 0 : Id(row), Name = (string)values["Name"]!, Conditions = (string)values["Conditions"]!, MinTemperature = (decimal?)values["MinTemperature"], MaxTemperature = (decimal?)values["MaxTemperature"] };
            if (values.ContainsKey("Phone")) return new Supplier { Id = row == null ? 0 : Id(row), Name = (string)values["Name"]!, Phone = (string)values["Phone"]!, Email = (string)values["Email"]!, Address = (string)values["Address"]! };
            return new Category { Id = row == null ? 0 : Id(row), Name = (string)values["Name"]!, Description = (string)values["Description"]! };
        }

        public static Product ToProduct(Dictionary<string, object?> values, int id) => new()
        {
            Id = id,
            Code = (string)values["Code"]!,
            Name = (string)values["Name"]!,
            CategoryId = Convert.ToInt32(values["CategoryId"]),
            StorageAreaId = Convert.ToInt32(values["StorageAreaId"]),
            Unit = (string)values["Unit"]!,
            PurchasePrice = (decimal)values["PurchasePrice"]!,
            SalePrice = (decimal)values["SalePrice"]!,
            Stock = (decimal)values["Stock"]!,
            MinimumStock = (decimal)values["MinimumStock"]!,
            IsActive = (bool)values["IsActive"]!
        };
    }
}
