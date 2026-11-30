using System.Net.Http;
using System.Text.Json;

namespace AnalogClock24;

public sealed record LocationResult(double Latitude, double Longitude, string Label, string? TimeZoneId);

internal static class LocationProvider
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };

    public static async Task<LocationResult?> TryDetectFromIpAsync()
    {
        return await TryIpwhoIsAsync() ?? await TryIpapiCoAsync();
    }

    private static async Task<LocationResult?> TryIpwhoIsAsync()
    {
        try
        {
            using var stream = await Http.GetStreamAsync("https://ipwho.is/");
            using var doc = await JsonDocument.ParseAsync(stream);
            var root = doc.RootElement;

            if (!root.TryGetProperty("success", out var successProp) || !successProp.GetBoolean())
                return null;
            if (!root.TryGetProperty("latitude", out var latProp) || !root.TryGetProperty("longitude", out var lonProp))
                return null;

            double lat = latProp.GetDouble();
            double lon = lonProp.GetDouble();
            string city = GetString(root, "city");
            string region = GetString(root, "region");
            string country = GetString(root, "country");
            string? timeZoneId = root.TryGetProperty("timezone", out var tzProp) ? GetString(tzProp, "id") : null;

            string label = string.Join(", ", new[] { city, region, country }.Where(s => !string.IsNullOrWhiteSpace(s)));
            return new LocationResult(lat, lon, string.IsNullOrWhiteSpace(label) ? $"{lat:F2}, {lon:F2}" : label,
                string.IsNullOrWhiteSpace(timeZoneId) ? null : timeZoneId);
        }
        catch
        {
            return null;
        }
    }

    private static async Task<LocationResult?> TryIpapiCoAsync()
    {
        try
        {
            using var stream = await Http.GetStreamAsync("https://ipapi.co/json/");
            using var doc = await JsonDocument.ParseAsync(stream);
            var root = doc.RootElement;

            if (root.TryGetProperty("error", out _)) return null;
            if (!root.TryGetProperty("latitude", out var latProp) || !root.TryGetProperty("longitude", out var lonProp))
                return null;

            double lat = latProp.GetDouble();
            double lon = lonProp.GetDouble();
            string city = GetString(root, "city");
            string region = GetString(root, "region");
            string country = GetString(root, "country_name");
            string timeZoneId = GetString(root, "timezone");

            string label = string.Join(", ", new[] { city, region, country }.Where(s => !string.IsNullOrWhiteSpace(s)));
            return new LocationResult(lat, lon, string.IsNullOrWhiteSpace(label) ? $"{lat:F2}, {lon:F2}" : label,
                string.IsNullOrWhiteSpace(timeZoneId) ? null : timeZoneId);
        }
        catch
        {
            return null;
        }
    }

    public static async Task<LocationResult?> TryGeocodeAsync(string city, string state, string country)
    {
        // The Open-Meteo API only matches against the place name itself, so searching on
        // "City State Country" combined returns zero results. Search by city alone, then
        // use the supplied state/country to pick the right candidate from the matches.
        if (string.IsNullOrWhiteSpace(city)) return null;

        try
        {
            string url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(city.Trim())}&count=10&language=en&format=json";
            using var stream = await Http.GetStreamAsync(url);
            using var doc = await JsonDocument.ParseAsync(stream);

            if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
                return null;

            JsonElement best = results[0];
            if (!string.IsNullOrWhiteSpace(state) || !string.IsNullOrWhiteSpace(country))
            {
                foreach (var candidate in results.EnumerateArray())
                {
                    bool stateMatches = string.IsNullOrWhiteSpace(state) || Matches(GetString(candidate, "admin1"), state);
                    bool countryMatches = string.IsNullOrWhiteSpace(country)
                        || Matches(GetString(candidate, "country"), country)
                        || Matches(GetString(candidate, "country_code"), country);

                    if (stateMatches && countryMatches)
                    {
                        best = candidate;
                        break;
                    }
                }
            }

            double lat = best.GetProperty("latitude").GetDouble();
            double lon = best.GetProperty("longitude").GetDouble();
            string name = GetString(best, "name");
            string admin1 = GetString(best, "admin1");
            string countryName = GetString(best, "country");
            string timeZoneId = GetString(best, "timezone");

            string label = string.Join(", ", new[] { name, admin1, countryName }.Where(s => !string.IsNullOrWhiteSpace(s)));
            return new LocationResult(lat, lon, string.IsNullOrWhiteSpace(label) ? $"{lat:F2}, {lon:F2}" : label,
                string.IsNullOrWhiteSpace(timeZoneId) ? null : timeZoneId);
        }
        catch
        {
            return null;
        }
    }

    // Used for manually-entered coordinates, which have no city/geocoding result to pull a
    // time zone from. Open-Meteo's forecast endpoint resolves whatever lat/long it's given to
    // an IANA time zone id via "timezone=auto", regardless of what data fields are requested.
    public static async Task<string?> TryResolveTimeZoneAsync(double latitude, double longitude)
    {
        try
        {
            string url = $"https://api.open-meteo.com/v1/forecast?latitude={latitude}&longitude={longitude}&timezone=auto&current_weather=true";
            using var stream = await Http.GetStreamAsync(url);
            using var doc = await JsonDocument.ParseAsync(stream);

            string timeZoneId = GetString(doc.RootElement, "timezone");
            return string.IsNullOrWhiteSpace(timeZoneId) ? null : timeZoneId;
        }
        catch
        {
            return null;
        }
    }

    private static bool Matches(string candidateValue, string userInput) =>
        !string.IsNullOrWhiteSpace(candidateValue)
        && candidateValue.Contains(userInput.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string GetString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) ? value.GetString() ?? "" : "";
}
