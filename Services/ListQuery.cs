using RepairTrack.Data.Entities;

namespace RepairTrack.Services;

public static class ListQuery
{
    public static List<Customer> Customers(
        IEnumerable<Customer> source,
        string search,
        string sort,
        string deviceFilter)
    {
        var query = source;
        string text = search.Trim();
        if (text.Length > 0)
        {
            query = query.Where(c =>
                Contains(c.FullName, text) ||
                Contains(c.Phone, text) ||
                Contains(c.Address, text) ||
                Contains(IdFormatter.CustomerId(c.CustomerId), text));
        }

        query = deviceFilter switch
        {
            "With devices" => query.Where(c => c.Devices.Count > 0),
            "No devices" => query.Where(c => c.Devices.Count == 0),
            _ => query
        };

        return sort switch
        {
            "Name (Z-A)" => query
                .OrderByDescending(c => c.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            "Newest first" => query
                .OrderByDescending(c => c.CustomerId)
                .ToList(),
            "Oldest first" => query
                .OrderBy(c => c.CustomerId)
                .ToList(),
            "Most devices" => query
                .OrderByDescending(c => c.Devices.Count)
                .ThenBy(c => c.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            "Fewest devices" => query
                .OrderBy(c => c.Devices.Count)
                .ThenBy(c => c.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            "Address (A-Z)" => query
                .OrderBy(c => c.Address ?? "", StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            _ => query
                .OrderBy(c => c.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList()
        };
    }

    public static List<JobOrder> Jobs(
        IEnumerable<JobOrder> source,
        string search,
        string status,
        string sort)
    {
        var query = source;
        string text = search.Trim();
        if (text.Length > 0)
        {
            query = query.Where(j =>
                Contains(IdFormatter.JobId(j.JobId, j.DateReceived), text) ||
                Contains(j.Device?.Customer?.FullName, text) ||
                Contains(j.Device?.DeviceType, text) ||
                Contains(j.Device?.Brand, text) ||
                Contains(j.Device?.SerialNumber, text) ||
                Contains(j.Status, text) ||
                Contains(j.IssueDescription, text));
        }

        if (status != "All" && !string.IsNullOrWhiteSpace(status))
            query = query.Where(j => j.Status == status);

        return sort switch
        {
            "Oldest first" => query
                .OrderBy(j => j.DateReceived)
                .ToList(),
            "Customer (A-Z)" => query
                .OrderBy(j => j.Device?.Customer?.FullName ?? "", StringComparer.OrdinalIgnoreCase)
                .ThenByDescending(j => j.DateReceived)
                .ToList(),
            "Customer (Z-A)" => query
                .OrderByDescending(j => j.Device?.Customer?.FullName ?? "", StringComparer.OrdinalIgnoreCase)
                .ThenByDescending(j => j.DateReceived)
                .ToList(),
            "Balance: high to low" => query
                .OrderByDescending(Balance)
                .ThenByDescending(j => j.DateReceived)
                .ToList(),
            "Balance: low to high" => query
                .OrderBy(Balance)
                .ThenByDescending(j => j.DateReceived)
                .ToList(),
            "Cost: high to low" => query
                .OrderByDescending(j => j.TotalCost)
                .ThenByDescending(j => j.DateReceived)
                .ToList(),
            "Cost: low to high" => query
                .OrderBy(j => j.TotalCost)
                .ThenByDescending(j => j.DateReceived)
                .ToList(),
            _ => query
                .OrderByDescending(j => j.DateReceived)
                .ToList()
        };
    }

    public static List<Device> Devices(
        IEnumerable<Device> source,
        string search,
        string sort)
    {
        var query = source;
        string text = search.Trim();
        if (text.Length > 0)
        {
            query = query.Where(d =>
                Contains(d.DeviceType, text) ||
                Contains(d.Brand, text) ||
                Contains(d.SerialNumber, text) ||
                Contains(d.Customer?.FullName, text));
        }

        return sort switch
        {
            "Device type (Z-A)" => query
                .OrderByDescending(d => d.DeviceType, StringComparer.OrdinalIgnoreCase)
                .ThenBy(d => d.Brand, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            "Brand (A-Z)" => query
                .OrderBy(d => d.Brand ?? "", StringComparer.OrdinalIgnoreCase)
                .ThenBy(d => d.DeviceType, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            "Customer (A-Z)" => query
                .OrderBy(d => d.Customer?.FullName ?? "", StringComparer.OrdinalIgnoreCase)
                .ThenBy(d => d.SerialNumber, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            "Serial (A-Z)" => query
                .OrderBy(d => d.SerialNumber, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            "Serial (Z-A)" => query
                .OrderByDescending(d => d.SerialNumber, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            "Newest first" => query
                .OrderByDescending(d => d.DeviceId)
                .ToList(),
            _ => query
                .OrderBy(d => d.DeviceType, StringComparer.OrdinalIgnoreCase)
                .ThenBy(d => d.Brand, StringComparer.OrdinalIgnoreCase)
                .ToList()
        };
    }

    public static List<JobStatusHistory> StatusHistory(
        IEnumerable<JobStatusHistory> source,
        string search,
        string sort)
    {
        var query = source;
        string text = search.Trim();
        if (text.Length > 0)
        {
            query = query.Where(h =>
                Contains(h.Status, text) ||
                Contains(h.ChangedAt.ToString("MMM d, yyyy  h:mm tt"), text));
        }

        return sort == "Oldest first"
            ? query.OrderBy(h => h.ChangedAt).ToList()
            : query.OrderByDescending(h => h.ChangedAt).ToList();
    }

    public static List<Payment> Payments(
        IEnumerable<Payment> source,
        string search,
        string sort)
    {
        var query = source;
        string text = search.Trim();
        if (text.Length > 0)
        {
            query = query.Where(p =>
                Contains(p.AmountPaid.ToString("0.00"), text) ||
                Contains(p.AmountPaid.ToString("#,##0.00"), text) ||
                Contains(p.PaymentDate.ToString("MMM d, yyyy"), text));
        }

        return sort switch
        {
            "Oldest first" => query
                .OrderBy(p => p.PaymentDate)
                .ThenBy(p => p.PaymentId)
                .ToList(),
            "Amount: high to low" => query
                .OrderByDescending(p => p.AmountPaid)
                .ThenByDescending(p => p.PaymentDate)
                .ToList(),
            "Amount: low to high" => query
                .OrderBy(p => p.AmountPaid)
                .ThenByDescending(p => p.PaymentDate)
                .ToList(),
            _ => query
                .OrderByDescending(p => p.PaymentDate)
                .ThenByDescending(p => p.PaymentId)
                .ToList()
        };
    }

    private static bool Contains(string? value, string search)
    {
        return value != null && value.Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private static decimal Balance(JobOrder job)
    {
        decimal paid = 0;
        foreach (var payment in job.Payments)
            paid += payment.AmountPaid;
        return job.TotalCost - paid;
    }
}
