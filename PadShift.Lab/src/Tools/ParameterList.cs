using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PadShift.Core.Session;
using PadShift.Core.Settings;

namespace PadShift.Lab.Tools;

/// <summary>One slider or switch for every entry in the parameter catalog. Changes apply at once.</summary>
internal sealed class ParameterList : StackPanel
{
    private readonly LabSession _session;
    private readonly Action<Func<LabSettings, LabSettings>> _change;
    private readonly List<Action> _refresh = [];
    private bool _refreshing;

    /// <param name="change">Changes the active profile, which also changes the session.</param>
    public ParameterList(LabSession session, Action<Func<LabSettings, LabSettings>> change)
    {
        _change = change;
        _session = session;
        Spacing = 6;
        foreach (var group in ParameterCatalog.All.GroupBy(p => p.Group))
        {
            var rows = new StackPanel { Spacing = 10 };
            foreach (var parameter in group)
            {
                rows.Children.Add(parameter.IsSwitch ? CreateSwitch(parameter) : CreateSlider(parameter));
            }

            Children.Add(new Expander { Header = group.Key, Content = rows, HorizontalAlignment = HorizontalAlignment.Stretch });
        }

        Refresh();
    }

    /// <summary>Shows the session's current values, for example after loading a configuration.</summary>
    public void Refresh()
    {
        // Setting a slider raises its change event, which must not write a rounded value back.
        _refreshing = true;
        foreach (var refresh in _refresh) refresh();
        _refreshing = false;
    }

    private void Change(Parameter parameter, double value)
    {
        if (!_refreshing) _change(settings => parameter.Apply(settings, value));
    }

    private CheckBox CreateSwitch(Parameter parameter)
    {
        var box = new CheckBox { Content = parameter.Label };
        _refresh.Add(() => box.IsChecked = parameter.Get(_session.Settings) > 0);
        box.IsCheckedChanged += (_, _) => Change(parameter, box.IsChecked == true ? 1 : 0);
        return box;
    }

    private StackPanel CreateSlider(Parameter parameter)
    {
        var value = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        var reset = new Button { Content = "Reset", FontSize = 11, Padding = new Thickness(6, 2) };
        var slider = new Slider
        {
            Minimum = parameter.Minimum,
            Maximum = parameter.Maximum,
            SmallChange = parameter.Step,
            LargeChange = parameter.Step * 5,
            TickFrequency = parameter.Step,
            IsSnapToTickEnabled = true,
        };
        AutomationProperties.SetName(slider, parameter.Label);
        AutomationProperties.SetName(reset, $"Reset {parameter.Label}");

        slider.ValueChanged += (_, _) =>
        {
            Change(parameter, Math.Round(slider.Value, 6));
            ShowValue();
        };
        reset.Click += (_, _) => slider.Value = parameter.Default;
        _refresh.Add(() =>
        {
            slider.Value = parameter.Get(_session.Settings);
            ShowValue();
        });

        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8, MinHeight = 26 };
        top.Children.Add(new TextBlock { Text = parameter.Label, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(value, 1);
        top.Children.Add(value);
        Grid.SetColumn(reset, 2);
        top.Children.Add(reset);
        return new StackPanel { Children = { top, slider } };

        void ShowValue()
        {
            var current = parameter.Get(_session.Settings);
            value.Text = string.Create(CultureInfo.InvariantCulture, $"{current:0.###} {parameter.Unit}").TrimEnd();
            reset.IsVisible = Math.Abs(current - parameter.Default) > 1e-9;
        }
    }
}
