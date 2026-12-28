using System.Windows.Controls;

namespace AnalogClock24;

public partial class MainWindow
{
    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();

        var themeItem = new MenuItem { Header = "Theme" };
        foreach (var name in AllThemeNames)
        {
            var n = name;
            themeItem.Items.Add(new MenuItem
            {
                Header = n,
                IsCheckable = true,
                IsChecked = _themeName == n
            }.Also(item => item.Click += (_, _) =>
            {
                _themeName = n;
                ApplyTheme(n);
            }));
        }

        menu.Items.Add(themeItem);

        var topItem = new MenuItem { Header = "Top of dial" };
        foreach (var (hour, label) in new[] { (0, "Midnight (0)"), (12, "Noon (12)") })
        {
            var h = hour;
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

        menu.Items.Add(new MenuItem
        {
            Header = "Hour hand only",
            IsCheckable = true,
            IsChecked = _hourHandOnly
        }.Also(item => item.Click += (_, _) => ToggleHourHandOnly()));

        menu.Items.Add(new Separator());

        if (!_hourHandOnly)
        {
            var majorItem = new MenuItem { Header = "Major marks" };
            foreach (var count in new[] { 1, 3, 4, 6, 8, 12, 24 })
            {
                var c = count;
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

            menu.Items.Add(new Separator());
        }

        // Complications group: every complication toggle.
        menu.Items.Add(new MenuItem
        {
            Header = "Show date",
            IsCheckable = true,
            IsChecked = _showDate
        }.Also(item => item.Click += (_, _) =>
        {
            _showDate = !_showDate;
            UpdateDateComplicationVisibility();
            UpdateDateComplication(CurrentDisplayTime());
        }));

        menu.Items.Add(new MenuItem
        {
            Header = "Show time zone",
            IsCheckable = true,
            IsChecked = _showTimeZone
        }.Also(item => item.Click += (_, _) =>
        {
            _showTimeZone = !_showTimeZone;
            UpdateTimeZoneComplicationVisibility();
            UpdateTimeZoneComplication(CurrentDisplayTime());
        }));

        if (_hourHandOnly)
        {
            menu.Items.Add(new MenuItem
            {
                Header = "Show seconds",
                IsCheckable = true,
                IsChecked = _showSeconds
            }.Also(item => item.Click += (_, _) =>
            {
                _showSeconds = !_showSeconds;
                UpdateSecondsComplicationVisibility();
            }));
        }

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
