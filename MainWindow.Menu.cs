using System.Windows.Controls;

namespace AnalogClock24;

public partial class MainWindow
{
    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();

        var themeItem = new MenuItem { Header = "Theme" };
        foreach (var theme in AllThemes)
        {
            var t = theme;
            themeItem.Items.Add(new MenuItem
            {
                Header = t.Name,
                IsCheckable = true,
                IsChecked = _theme == t
            }.Also(item => item.Click += (_, _) =>
            {
                _theme = t;
                Build();
            }));
        }

        menu.Items.Add(themeItem);
        menu.Items.Add(new Separator());

        if (!_hourHandOnly)
        {
            var majorItem = new MenuItem { Header = "Major marks" };
            foreach (int count in new[] { 2, 3, 4, 6, 8, 12, 24 })
            {
                int c = count;
                majorItem.Items.Add(new MenuItem
                {
                    Header = c.ToString(),
                    IsCheckable = true,
                    IsChecked = _majorCount == c
                }.Also(item => item.Click += (_, _) =>
                {
                    _majorCount = c;
                    Build();
                }));
            }

            menu.Items.Add(majorItem);

            var semiItem = new MenuItem { Header = "Semi marks" };
            foreach (var (count, label) in new (int, string)[]
                     {
                         (0, "None"), (2, "12 Hours"), (3, "8 Hours"), (4, "6 Hours"), (6, "4 Hours"), (8, "3 Hours"), (12, "2 Hours"), (24, "Hours")
                     })
            {
                int c = count;
                semiItem.Items.Add(new MenuItem
                {
                    Header = label,
                    IsCheckable = true,
                    IsChecked = _semiCount == c
                }.Also(item => item.Click += (_, _) =>
                {
                    _semiCount = c;
                    Build();
                }));
            }

            menu.Items.Add(semiItem);

            menu.Items.Add(new Separator());

            var topItem = new MenuItem { Header = "Top of dial" };
            foreach (var (hour, label) in new (int, string)[] { (0, "Midnight (0)"), (12, "Noon (12)") })
            {
                int h = hour;
                topItem.Items.Add(new MenuItem
                {
                    Header = label,
                    IsCheckable = true,
                    IsChecked = _topHour == h
                }.Also(item => item.Click += (_, _) =>
                {
                    _topHour = h;
                    Build();
                }));
            }

            menu.Items.Add(topItem);
        }

        menu.Items.Add(new MenuItem
        {
            Header = "Hour hand only",
            IsCheckable = true,
            IsChecked = _hourHandOnly
        }.Also(item => item.Click += (_, _) => ToggleHourHandOnly()));

        menu.Items.Add(new MenuItem
        {
            Header = "Show date",
            IsCheckable = true,
            IsChecked = _showDate
        }.Also(item => item.Click += (_, _) =>
        {
            _showDate = !_showDate;
            UpdateDateComplicationVisibility();
            UpdateDateComplication(DateTime.Now);
        }));

        menu.Items.Add(new Separator());

        var daylightItem = new MenuItem { Header = "Daylight hours" };
        daylightItem.Items.Add(new MenuItem
        {
            Header = "Show daylight arc",
            IsCheckable = true,
            IsChecked = _showDaylightArc
        }.Also(item => item.Click += (_, _) =>
        {
            _showDaylightArc = !_showDaylightArc;
            if (_showDaylightArc && _latitude is null) SetLocation();
            UpdateDaylightArc();
        }));
        daylightItem.Items.Add(new MenuItem
        {
            Header = _locationLabel is null ? "Location: not set" : $"Location: {_locationLabel}",
            IsEnabled = false
        });
        daylightItem.Items.Add(
            new MenuItem { Header = "Set location..." }.Also(item => item.Click += (_, _) => SetLocation()));
        menu.Items.Add(daylightItem);

        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = "Close" }.Also(item => item.Click += (_, _) => Close()));

        return menu;
    }
}

internal static class MenuItemExtensions
{
    internal static MenuItem Also(this MenuItem item, Action<MenuItem> configure)
    {
        configure(item);
        return item;
    }
}
