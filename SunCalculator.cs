namespace AnalogClock24;

internal static class SunCalculator
{
    // Includes atmospheric refraction and the sun's apparent radius.
    private const double Zenith = 90.833;

    public static bool TryGetSunriseSunset(double latitude, double longitude, DateTime localDate, double utcOffsetHours,
        out double sunriseHour, out double sunsetHour)
    {
        bool riseOk = TryCalculate(latitude, longitude, localDate, utcOffsetHours, isSunrise: true, out sunriseHour);
        bool setOk = TryCalculate(latitude, longitude, localDate, utcOffsetHours, isSunrise: false, out sunsetHour);
        return riseOk && setOk;
    }

    private static bool TryCalculate(double latitude, double longitude, DateTime date, double utcOffsetHours,
        bool isSunrise, out double localHour)
    {
        localHour = 0;
        int dayOfYear = date.DayOfYear;
        double lngHour = longitude / 15.0;
        double t = isSunrise
            ? dayOfYear + ((6.0 - lngHour) / 24.0)
            : dayOfYear + ((18.0 - lngHour) / 24.0);

        double m = (0.9856 * t) - 3.289;
        double mRad = ToRad(m);

        double l = m + (1.916 * Math.Sin(mRad)) + (0.020 * Math.Sin(2 * mRad)) + 282.634;
        l = NormalizeDegrees(l);

        double ra = ToDeg(Math.Atan(0.91764 * Math.Tan(ToRad(l))));
        ra = NormalizeDegrees(ra);

        double lQuadrant = Math.Floor(l / 90.0) * 90.0;
        double raQuadrant = Math.Floor(ra / 90.0) * 90.0;
        ra += lQuadrant - raQuadrant;
        ra /= 15.0;

        double sinDec = 0.39782 * Math.Sin(ToRad(l));
        double cosDec = Math.Cos(Math.Asin(sinDec));

        double cosH = (Math.Cos(ToRad(Zenith)) - (sinDec * Math.Sin(ToRad(latitude))))
                      / (cosDec * Math.Cos(ToRad(latitude)));

        if (cosH > 1 || cosH < -1)
            return false; // sun never rises, or never sets, at this location on this date

        double h = isSunrise
            ? 360.0 - ToDeg(Math.Acos(cosH))
            : ToDeg(Math.Acos(cosH));
        h /= 15.0;

        double tLocalMean = h + ra - (0.06571 * t) - 6.622;

        double ut = tLocalMean - lngHour;
        ut = ((ut % 24.0) + 24.0) % 24.0;

        localHour = ((ut + utcOffsetHours) % 24.0 + 24.0) % 24.0;
        return true;
    }

    private static double ToRad(double deg) => deg * Math.PI / 180.0;
    private static double ToDeg(double rad) => rad * 180.0 / Math.PI;
    private static double NormalizeDegrees(double deg) => ((deg % 360.0) + 360.0) % 360.0;
}
