using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace AnalogClock24;

public sealed record LocationResult(double Latitude, double Longitude, string Label, string? TimeZoneId);

internal static class LocationProvider
{
    private const string TimeZoneProperty = "timezone";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private static readonly Lazy<EndpointConfiguration> Endpoints = new(LoadEndpoints);

    public static async Task<LocationResult?> TryDetectFromIpAsync()
    {
        return await TryIpwhoIsAsync() ?? await TryIpApiCoAsync();
    }

    private static async Task<LocationResult?> TryIpwhoIsAsync()
    {
        try
        {
            await using var stream = await Http.GetStreamAsync(Endpoints.Value.IpWhoIs);
            using var doc = await JsonDocument.ParseAsync(stream);
            var root = doc.RootElement;

            if (!root.TryGetProperty("success", out var successProp) || !successProp.GetBoolean())
                return null;
            if (!root.TryGetProperty("latitude", out var latProp) || !root.TryGetProperty("longitude", out var lonProp))
                return null;

            var lat = latProp.GetDouble();
            var lon = lonProp.GetDouble();
            var city = GetString(root, "city");
            var region = GetString(root, "region");
            var country = GetString(root, "country");
            var timeZoneId = root.TryGetProperty(TimeZoneProperty, out var tzProp) ? GetString(tzProp, "id") : null;

            var label = string.Join(", ", new[] { city, region, country }.Where(s => !string.IsNullOrWhiteSpace(s)));
            return new LocationResult(lat, lon,
                string.IsNullOrWhiteSpace(label)
                    ? new StringBuilder().Append(CultureInfo.CurrentCulture, $"{lat:F2}").Append(", ").Append(CultureInfo.CurrentCulture, $"{lon:F2}").ToString()
                    : label,
                string.IsNullOrWhiteSpace(timeZoneId) ? null : timeZoneId);
        }
        catch
        {
            return null;
        }
    }

    private static async Task<LocationResult?> TryIpApiCoAsync()
    {
        try
        {
            await using var stream = await Http.GetStreamAsync(Endpoints.Value.IpApi);
            using var doc = await JsonDocument.ParseAsync(stream);
            var root = doc.RootElement;

            if (root.TryGetProperty("error", out _)) return null;
            if (!root.TryGetProperty("latitude", out var latProp) || !root.TryGetProperty("longitude", out var lonProp))
                return null;

            var lat = latProp.GetDouble();
            var lon = lonProp.GetDouble();
            var city = GetString(root, "city");
            var region = GetString(root, "region");
            var country = GetString(root, "country_name");
            var timeZoneId = GetString(root, TimeZoneProperty);

            var label = string.Join(", ", new[] { city, region, country }.Where(s => !string.IsNullOrWhiteSpace(s)));
            return new LocationResult(lat, lon,
                string.IsNullOrWhiteSpace(label)
                    ? new StringBuilder().Append(CultureInfo.CurrentCulture, $"{lat:F2}").Append(", ").Append(CultureInfo.CurrentCulture, $"{lon:F2}").ToString()
                    : label,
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
            var url = new StringBuilder().Append(Endpoints.Value.Geocoding).Append("?name=")
                .Append(Uri.EscapeDataString(city.Trim()))
                .Append("&count=10&language=en&format=json")
                .ToString();
            await using var stream = await Http.GetStreamAsync(url);
            using var doc = await JsonDocument.ParseAsync(stream);

            if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
                return null;

            var best = FindBestCandidate(results, state, country);
            return CreateLocationResult(best);
        }
        catch
        {
            return null;
        }
    }

    private static JsonElement FindBestCandidate(JsonElement results, string state, string country)
    {
        if (string.IsNullOrWhiteSpace(state) && string.IsNullOrWhiteSpace(country))
            return results[0];

        var matchingCandidate = results.EnumerateArray()
            .FirstOrDefault(candidate => MatchesCandidate(candidate, state, country));
        return matchingCandidate.ValueKind == JsonValueKind.Undefined ? results[0] : matchingCandidate;
    }

    private static bool MatchesCandidate(JsonElement candidate, string state, string country)
    {
        var stateMatches = string.IsNullOrWhiteSpace(state) || Matches(GetString(candidate, "admin1"), state);
        var countryMatches = string.IsNullOrWhiteSpace(country)
                             || Matches(GetString(candidate, "country"), country)
                             || Matches(GetString(candidate, "country_code"), country);

        return stateMatches && countryMatches;
    }

    private static LocationResult CreateLocationResult(JsonElement candidate)
    {
        var lat = candidate.GetProperty("latitude").GetDouble();
        var lon = candidate.GetProperty("longitude").GetDouble();
        var name = GetString(candidate, "name");
        var admin1 = GetString(candidate, "admin1");
        var countryName = GetString(candidate, "country");
        var timeZoneId = GetString(candidate, TimeZoneProperty);

        var label = string.Join(", ", new[] { name, admin1, countryName }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return new LocationResult(lat, lon,
            string.IsNullOrWhiteSpace(label)
                ? new StringBuilder().Append(CultureInfo.CurrentCulture, $"{lat:F2}")
                    .Append(", ")
                    .Append(CultureInfo.CurrentCulture, $"{lon:F2}").ToString()
                : label,
            string.IsNullOrWhiteSpace(timeZoneId) ? null : timeZoneId);
    }

    // Used for manually-entered coordinates, which have no city/geocoding result to pull a
    // time zone from. Open-Meteo's forecast endpoint resolves whatever lat/long it's given to
    // an IANA time zone id via "timezone=auto", regardless of what data fields are requested.
    public static async Task<string?> TryResolveTimeZoneAsync(double latitude, double longitude)
    {
        try
        {
            var url = new StringBuilder().Append(Endpoints.Value.Forecast).Append("?latitude=")
                .Append(latitude)
                .Append("&longitude=")
                .Append(longitude)
                .Append("&timezone=auto&current_weather=true")
                .ToString();
            await using var stream = await Http.GetStreamAsync(url);
            using var doc = await JsonDocument.ParseAsync(stream);

            var timeZoneId = GetString(doc.RootElement, TimeZoneProperty);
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

    private static EndpointConfiguration LoadEndpoints()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "LocationEndpoints.json");
        var json = File.ReadAllText(path);
        var endpoints = JsonSerializer.Deserialize<EndpointConfiguration>(json)
                        ?? throw new InvalidOperationException("Location endpoint configuration is empty.");

        return new EndpointConfiguration(IpWhoIs: ValidateEndpoint(endpoints.IpWhoIs, nameof(endpoints.IpWhoIs)),
            IpApi: ValidateEndpoint(endpoints.IpApi, nameof(endpoints.IpApi)),
            Geocoding: ValidateEndpoint(endpoints.Geocoding, nameof(endpoints.Geocoding)),
            Forecast: ValidateEndpoint(endpoints.Forecast, nameof(endpoints.Forecast)));
    }

    private static Uri ValidateEndpoint(Uri endpoint, string name)
    {
        if (!endpoint.IsAbsoluteUri || endpoint.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException($"Location endpoint '{name}' must be an HTTPS URI.");

        return endpoint;
    }

    private sealed record EndpointConfiguration(Uri IpWhoIs, Uri IpApi, Uri Geocoding, Uri Forecast);
}
