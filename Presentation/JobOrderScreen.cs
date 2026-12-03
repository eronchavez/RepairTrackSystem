using RepairTrack.Services;

namespace RepairTrack.Presentation;

public class JobOrdersScreen : UserControl
{
    private readonly JobOrderService _jobs = new();
    private readonly DataGridView _grid = Ui.Grid();
    private readonly ListFilterBar _filters = new("Search job ID, customer, device, or serial...", 320);
    private ComboBox _status = null!;
    private ComboBox _sort = null!;

    public JobOrdersScreen()
    {
        BuildUi();
        LoadRows();
    }

    private void BuildUi()
    {
        Dock = DockStyle.Fill;
        BackColor = Ui.WindowBackground;
        Padding = new Padding(24);

        var newJob = Ui.PrimaryButton(" New Job Order", 170, Ui.Add);
        newJob.Click += (s, e) => Ui.Open(this, new JobOrderNewScreen());

        var header = Ui.Header(
            "Job Orders",
            "All repair jobs in the shop.",
            newJob);

        _status = _filters.AddChoice(
            "Status",
            170,
            "All",
            "Received",
            "In Repair",
            "Ready for Pickup",
            "Completed");
        _sort = _filters.AddChoice(
            "Sort",
            190,
            "Newest first",
            "Oldest first",
            "Customer (A-Z)",
            "Customer (Z-A)",
            "Balance: high to low",
            "Balance: low to high",
            "Cost: high to low",
            "Cost: low to high");
        _filters.AddClearButton();
        _filters.Changed += (s, e) => LoadRows();

        _grid.Columns.Add("job", "JOB ID");
        _grid.Columns.Add("customer", "CUSTOMER");
        _grid.Columns.Add("device", "DEVICE");
        _grid.Columns.Add("status", "STATUS");
        _grid.Columns.Add("received", "DATE RECEIVED");
        _grid.Columns.Add("cost", "TOTAL COST");
        _grid.Columns.Add("balance", "BALANCE DUE");
        _grid.CellClick += (s, e) => OpenJob(e.RowIndex);

        var tablePanel = new Panel { Dock = DockStyle.Fill, BackColor = Ui.PanelBackground, Padding = new Padding(8) };
        tablePanel.Controls.Add(_grid);

        Controls.Add(tablePanel);
        Controls.Add(_filters);
        Controls.Add(header);
    }

    private void LoadRows()
    {
        _grid.Rows.Clear();
        string selected = _filters.Choice(_status);
        var jobs = ListQuery.Jobs(
            _jobs.GetAll(selected),
            _filters.SearchText,
            "All",
            _filters.Choice(_sort));
        foreach (var job in jobs)
        {
            int row = _grid.Rows.Add(
                IdFormatter.JobId(job.JobId, job.DateReceived),
                job.Device.Customer.FullName,
                Ui.DeviceTitle(job.Device.DeviceType, job.Device.Brand),
                job.Status,
                job.DateReceived.ToString("MMM d, yyyy"),
                Ui.Money(job.TotalCost),
                Ui.Money(_jobs.GetBalance(job)));
            _grid.Rows[row].Tag = job.JobId;
        }
    }

    private void OpenJob(int rowIndex)
    {
        if (rowIndex < 0)
            return;
        if (_grid.Rows[rowIndex].Tag is int jobId)
            Ui.Open(this, new JobOrderDetailScreen(jobId));
    }
}
