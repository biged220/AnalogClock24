namespace AnalogClock24;

internal static class SunCalculator
{
    // Includes atmospheric refraction and the sun's apparent radius.
    private const double SunriseSunsetZenith = 90.833;

    public static bool TryGetSunriseSunset(double latitude, double longitude, DateTime localDate, double utcOffsetHours,
        out double sunriseHour, out double sunsetHour)
    {
        var riseOk = TryCalculateCrossing(latitude, longitude, localDate, utcOffsetHours, SunriseSunsetZenith,
            isMorning: true, out sunriseHour);
        var setOk = TryCalculateCrossing(latitude, longitude, localDate, utcOffsetHours, SunriseSunsetZenith,
            isMorning: false, out sunsetHour);
        return riseOk && setOk;
    }

    // True solar noon (the sun's meridian transit) and its elevation above the horizon - the
    // day's peak. Unlike sunrise/sunset this never fails: the hour angle at transit is zero by
    // definition, so there's no cosH/acos solve that can fall outside [-1, 1].
    public static void GetSolarNoon(double latitude, double longitude, DateTime localDate, double utcOffsetHours,
        out double noonHour, out double maxElevationDegrees)
    {
        var dayOfYear = localDate.DayOfYear;
        var lngHour = longitude / 15.0;
        var t = dayOfYear + ((12.0 - lngHour) / 24.0);

        var (ra, declinationDegrees, _, _) = SunPosition(t);

        var tLocalMean = ra - (0.06571 * t) - 6.622;
        noonHour = WrapHours(tLocalMean - lngHour + utcOffsetHours);

        maxElevationDegrees = 90.0 - Math.Abs(latitude - declinationDegrees);
    }

    // Local times (if any) when the sun crosses a given elevation angle on its way up in the
    // morning and back down in the evening. Returns false if the day's peak (see GetSolarNoon)
    // never reaches that elevation.
    public static bool TryGetElevationCrossings(double latitude, double longitude, DateTime localDate,
        double utcOffsetHours, double elevationDegrees, out double riseHour, out double setHour)
    {
        var targetZenith = 90.0 - elevationDegrees;
        var riseOk = TryCalculateCrossing(latitude, longitude, localDate, utcOffsetHours, targetZenith,
            isMorning: true, out riseHour);
        var setOk = TryCalculateCrossing(latitude, longitude, localDate, utcOffsetHours, targetZenith,
            isMorning: false, out setHour);
        return riseOk && setOk;
    }

    private static bool TryCalculateCrossing(double latitude, double longitude, DateTime date, double utcOffsetHours,
        double targetZenithDegrees, bool isMorning, out double localHour)
    {
        localHour = 0;
        var dayOfYear = date.DayOfYear;
        var lngHour = longitude / 15.0;
        var t = isMorning
            ? dayOfYear + ((6.0 - lngHour) / 24.0)
            : dayOfYear + ((18.0 - lngHour) / 24.0);

        var (ra, _, sinDec, cosDec) = SunPosition(t);

        var cosH = (Math.Cos(ToRad(targetZenithDegrees)) - (sinDec * Math.Sin(ToRad(latitude))))
                   / (cosDec * Math.Cos(ToRad(latitude)));

        if (cosH is > 1 or < -1)
            return false; // sun never reaches this elevation, or never dips below it, that day

        var h = isMorning
            ? 360.0 - ToDeg(Math.Acos(cosH))
            : ToDeg(Math.Acos(cosH));
        h /= 15.0;

        var tLocalMean = h + ra - (0.06571 * t) - 6.622;
        localHour = WrapHours(tLocalMean - lngHour + utcOffsetHours);
        return true;
    }

    // Shared ecliptic-longitude/right-ascension/declination pipeline used for every solar
    // event (sunrise, sunset, transit, or an arbitrary elevation crossing) - they differ only
    // in which day-fraction t they start from and what hour angle they solve for. Returns ra in
    // hours (already quadrant-corrected) plus declination as degrees and as sin/cos for the
    // hour-angle formula.
    private static (double RaHours, double DeclinationDegrees, double SinDec, double CosDec) SunPosition(double t)
    {
        var m = (0.9856 * t) - 3.289;
        var mRad = ToRad(m);

        var l = m + (1.916 * Math.Sin(mRad)) + (0.020 * Math.Sin(2 * mRad)) + 282.634;
        l = NormalizeDegrees(l);

        var ra = ToDeg(Math.Atan(0.91764 * Math.Tan(ToRad(l))));
        ra = NormalizeDegrees(ra);

        var lQuadrant = Math.Floor(l / 90.0) * 90.0;
        var raQuadrant = Math.Floor(ra / 90.0) * 90.0;
        ra += lQuadrant - raQuadrant;
        ra /= 15.0;

        var sinDec = 0.39782 * Math.Sin(ToRad(l));
        var cosDec = Math.Cos(Math.Asin(sinDec));
        var declinationDegrees = ToDeg(Math.Asin(sinDec));

        return (ra, declinationDegrees, sinDec, cosDec);
    }

    private static double WrapHours(double hours) => ((hours % 24.0) + 24.0) % 24.0;

    private static double ToRad(double deg) => deg * Math.PI / 180.0;
    private static double ToDeg(double rad) => rad * 180.0 / Math.PI;
    private static double NormalizeDegrees(double deg) => ((deg % 360.0) + 360.0) % 360.0;
}
