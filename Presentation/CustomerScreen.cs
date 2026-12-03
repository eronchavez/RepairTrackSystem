using RepairTrack.Services;

namespace RepairTrack.Presentation;

public class CustomersScreen : UserControl
{
    private readonly CustomerService _customers = new();
    private readonly DataGridView _grid = Ui.Grid();
    private readonly ListFilterBar _filters = new("Search name, phone, address, or ID...", 300);
    private ComboBox _sort = null!;
    private ComboBox _deviceFilter = null!;

    public CustomersScreen()
    {
        BuildUi();
        LoadRows();
    }

    private void BuildUi()
    {
        Dock = DockStyle.Fill;
        BackColor = Ui.WindowBackground;
        Padding = new Padding(24);

        var add = Ui.PrimaryButton(" Add Customer", 160, Ui.Add);
        add.Click += (s, e) => Ui.Open(this, new CustomerEditScreen());

        var header = Ui.Header(
            "Customers",
            "Manage customer records and registered devices.",
            add);

        var spacer = new Panel { Dock = DockStyle.Top, Height = 8 };

        _sort = _filters.AddChoice(
            "Sort",
            180,
            "Name (A-Z)",
            "Name (Z-A)",
            "Newest first",
            "Oldest first",
            "Most devices",
            "Fewest devices",
            "Address (A-Z)");
        _deviceFilter = _filters.AddChoice(
            "Devices",
            150,
            "All customers",
            "With devices",
            "No devices");
        _filters.AddClearButton();
        _filters.Changed += (s, e) => LoadRows();

        _grid.Columns.Add("id", "CUSTOMER ID");
        _grid.Columns.Add("name", "FULL NAME");
        _grid.Columns.Add("phone", "PHONE");
        _grid.Columns.Add("address", "ADDRESS");
        _grid.Columns.Add("devices", "DEVICES");
        _grid.Columns["devices"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

        var editColumn = new DataGridViewButtonColumn
        {
            Name = "edit",
            HeaderText = "ACTION",
            Text = "Edit",
            UseColumnTextForButtonValue = true,
            Width = 90,
            MinimumWidth = 82,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            FlatStyle = FlatStyle.Flat,
            SortMode = DataGridViewColumnSortMode.NotSortable
        };
        editColumn.DefaultCellStyle.BackColor = Ui.PrimarySubtle;
        editColumn.DefaultCellStyle.ForeColor = Ui.PrimaryDark;
        editColumn.DefaultCellStyle.SelectionBackColor = Ui.PrimaryLight;
        editColumn.DefaultCellStyle.SelectionForeColor = Ui.PrimaryDark;
        editColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        editColumn.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        editColumn.ToolTipText = "Edit this customer";
        _grid.Columns.Add(editColumn);

        _grid.CellClick += (s, e) =>
        {
            if (e.RowIndex < 0)
                return;
            if (_grid.Columns[e.ColumnIndex].Name == "edit")
                OpenEdit(e.RowIndex);
            else
                OpenDetail(e.RowIndex);
        };

        var tablePanel = new Panel { Dock = DockStyle.Fill, BackColor = Ui.PanelBackground, Padding = new Padding(8) };
        tablePanel.Controls.Add(_grid);

        Controls.Add(tablePanel);
        Controls.Add(_filters);
        Controls.Add(spacer);
        Controls.Add(header);
    }

    private void LoadRows()
    {
        _grid.Rows.Clear();
        var customers = ListQuery.Customers(
            _customers.GetAll(),
            _filters.SearchText,
            _filters.Choice(_sort),
            _filters.Choice(_deviceFilter));
        foreach (var customer in customers)
        {
            int row = _grid.Rows.Add(
                IdFormatter.CustomerId(customer.CustomerId),
                customer.FullName,
                customer.Phone ?? "",
                customer.Address ?? "",
                _customers.DeviceCount(customer).ToString());
            _grid.Rows[row].Tag = customer.CustomerId;
        }
        _grid.ClearSelection();
        _grid.CurrentCell = null;
    }

    private void OpenDetail(int rowIndex)
    {
        if (rowIndex < 0)
            return;
        if (_grid.Rows[rowIndex].Tag is int id)
            Ui.Open(this, new CustomerDetailScreen(id));
    }

    private void OpenEdit(int rowIndex)
    {
        if (_grid.Rows[rowIndex].Tag is int id)
            Ui.Open(this, new CustomerEditScreen(id, returnToListOnCancel: true));
    }
}
