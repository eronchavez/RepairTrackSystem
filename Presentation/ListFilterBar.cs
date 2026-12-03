namespace RepairTrack.Presentation;

public sealed class ListFilterBar : Panel
{
    private readonly FlowLayoutPanel _flow;
    private readonly TextBox _search;
    private readonly List<ComboBox> _choices = new();
    private bool _resetting;

    public event EventHandler? Changed;

    public ListFilterBar(string searchPlaceholder, int searchWidth = 260, Color? background = null)
    {
        Dock = DockStyle.Top;
        Height = 44;
        BackColor = background ?? Ui.WindowBackground;

        _flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoScroll = false,
            BackColor = BackColor,
            Padding = new Padding(0, 4, 0, 0)
        };

        _search = new TextBox
        {
            Width = searchWidth,
            Font = Ui.BodyFont,
            ForeColor = Ui.TextDefault,
            BackColor = Ui.PanelBackground,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = searchPlaceholder,
            Margin = new Padding(0, 4, 16, 0)
        };
        _search.TextChanged += (s, e) => RaiseChanged();
        _flow.Controls.Add(_search);
        Controls.Add(_flow);
    }

    public string SearchText => _search.Text.Trim();

    public ComboBox AddChoice(string caption, params string[] options)
    {
        return AddChoice(caption, 170, options);
    }

    public ComboBox AddChoice(string caption, int width, params string[] options)
    {
        var label = new Label
        {
            Text = caption,
            Font = Ui.BodyFont,
            ForeColor = Ui.TextDefault,
            AutoSize = true,
            Margin = new Padding(0, 9, 6, 0)
        };
        var combo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = width,
            Font = Ui.BodyFont,
            ForeColor = Ui.TextDefault,
            BackColor = Ui.PanelBackground,
            Margin = new Padding(0, 4, 16, 0)
        };
        combo.Items.AddRange(options);
        _flow.Controls.Add(label);
        _flow.Controls.Add(combo);
        _choices.Add(combo);
        if (combo.Items.Count > 0)
            combo.SelectedIndex = 0;
        combo.SelectedIndexChanged += (s, e) => RaiseChanged();
        return combo;
    }

    public void AddClearButton()
    {
        var clear = Ui.SecondaryButton("Clear", 76);
        clear.Height = 28;
        clear.Margin = new Padding(0, 4, 0, 0);
        clear.Click += (s, e) => Reset();
        _flow.Controls.Add(clear);
    }

    public string Choice(int index)
    {
        return index >= 0 && index < _choices.Count
            ? _choices[index].SelectedItem?.ToString() ?? ""
            : "";
    }

    public string Choice(ComboBox combo)
    {
        return combo.SelectedItem?.ToString() ?? "";
    }

    public void Reset()
    {
        _resetting = true;
        _search.Text = "";
        foreach (var combo in _choices)
        {
            if (combo.Items.Count > 0)
                combo.SelectedIndex = 0;
        }
        _resetting = false;
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        if (!_resetting)
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
