using System.Globalization;
using System.Text;
using System.Windows;

namespace AnalogClock24;

public partial class LocationDialog
{
    public LocationResult? Result { get; private set; }

    public LocationDialog()
    {
        InitializeComponent();
    }

    private void Mode_Changed(object sender, RoutedEventArgs e)
    {
        if (CityPanel is null || CoordinatesPanel is null) return; // fires during InitializeComponent

        CityPanel.Visibility = CityRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        CoordinatesPanel.Visibility = CoordinatesRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OkButton_Click(object sender, RoutedEventArgs e)
    {
        OkButton.IsEnabled = false;
        StatusText.Text = "Looking up location...";

        LocationResult? result = null;

        if (AutoRadio.IsChecked == true)
        {
            result = await LocationProvider.TryDetectFromIpAsync();
        }
        else if (CityRadio.IsChecked == true)
        {
            result = await LocationProvider.TryGeocodeAsync(CityBox.Text, StateBox.Text, CountryBox.Text);
        }
        else if (CoordinatesRadio.IsChecked == true
                 && double.TryParse(LatBox.Text, CultureInfo.CurrentCulture, out var lat) &&
                 double.TryParse(LonBox.Text, CultureInfo.CurrentCulture, out var lon)
                 && lat is >= -90 and <= 90 && lon is >= -180 and <= 180)
        {
            var timeZoneId = await LocationProvider.TryResolveTimeZoneAsync(lat, lon);
            result = new LocationResult(lat, lon,
                new StringBuilder().Append(CultureInfo.CurrentCulture, $"{lat:F2}").Append(", ")
                    .Append(CultureInfo.CurrentCulture, $"{lon:F2}").ToString(), timeZoneId);
        }

        if (result is null)
        {
            StatusText.Text = "Could not determine location. Check your input or network connection and try again.";
            OkButton.IsEnabled = true;
            return;
        }

        Result = result;
        DialogResult = true;

    }
}
