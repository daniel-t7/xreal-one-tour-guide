using System;

namespace GlassGuide
{
    /// <summary>
    /// Pure C# geographic math. No Unity dependencies so it is easy to test in EditMode.
    /// </summary>
    public static class GeoMath
    {
        /// <summary>
        /// Local metric offset from one coordinate to another.
        /// East is +X and North is +Y on the minimap.
        /// </summary>
        public readonly struct EastNorth
        {
            public readonly double East;
            public readonly double North;

            public EastNorth(double east, double north)
            {
                East = east;
                North = north;
            }
        }

        public const double EarthRadiusMeters = 6371000.0;

        private const double DegreesToRadians = Math.PI / 180.0;
        private const double RadiansToDegrees = 180.0 / Math.PI;

        public static double HaversineDistance(double latitude1, double longitude1, double latitude2, double longitude2)
        {
            double phi1 = latitude1 * DegreesToRadians;
            double phi2 = latitude2 * DegreesToRadians;
            double deltaPhi = (latitude2 - latitude1) * DegreesToRadians;
            double deltaLambda = (longitude2 - longitude1) * DegreesToRadians;

            double sinPhi = Math.Sin(deltaPhi * 0.5);
            double sinLambda = Math.Sin(deltaLambda * 0.5);
            double a = sinPhi * sinPhi + Math.Cos(phi1) * Math.Cos(phi2) * sinLambda * sinLambda;

            return 2.0 * EarthRadiusMeters * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
        }

        /// <summary>
        /// Initial great-circle bearing in degrees clockwise from true north.
        /// </summary>
        public static double InitialBearing(double latitude1, double longitude1, double latitude2, double longitude2)
        {
            double phi1 = latitude1 * DegreesToRadians;
            double phi2 = latitude2 * DegreesToRadians;
            double deltaLambda = (longitude2 - longitude1) * DegreesToRadians;

            double y = Math.Sin(deltaLambda) * Math.Cos(phi2);
            double x = Math.Cos(phi1) * Math.Sin(phi2) - Math.Sin(phi1) * Math.Cos(phi2) * Math.Cos(deltaLambda);
            double bearing = Math.Atan2(y, x) * RadiansToDegrees;
            return NormalizeHeading(bearing);
        }

        /// <summary>
        /// Equirectangular local offset. Accurate enough for a city-scale minimap.
        /// </summary>
        public static EastNorth OffsetMeters(double originLatitude, double originLongitude, double latitude, double longitude)
        {
            double meanLatitude = ((originLatitude + latitude) * 0.5) * DegreesToRadians;
            double north = (latitude - originLatitude) * DegreesToRadians * EarthRadiusMeters;
            double east = (longitude - originLongitude) * DegreesToRadians * EarthRadiusMeters * Math.Cos(meanLatitude);
            return new EastNorth(east, north);
        }

        /// <summary>
        /// Moves a coordinate along a bearing by a distance in meters.
        /// </summary>
        public static (double Latitude, double Longitude) DestinationPoint(
            double latitude,
            double longitude,
            double bearingDegrees,
            double distanceMeters)
        {
            double angularDistance = distanceMeters / EarthRadiusMeters;
            double bearing = bearingDegrees * DegreesToRadians;
            double phi1 = latitude * DegreesToRadians;
            double lambda1 = longitude * DegreesToRadians;

            double sinPhi2 = Math.Sin(phi1) * Math.Cos(angularDistance) +
                             Math.Cos(phi1) * Math.Sin(angularDistance) * Math.Cos(bearing);
            double phi2 = Math.Asin(Math.Max(-1.0, Math.Min(1.0, sinPhi2)));

            double lambda2 = lambda1 + Math.Atan2(
                Math.Sin(bearing) * Math.Sin(angularDistance) * Math.Cos(phi1),
                Math.Cos(angularDistance) - Math.Sin(phi1) * Math.Sin(phi2));

            double resultLatitude = phi2 * RadiansToDegrees;
            double resultLongitude = NormalizeLongitude(lambda2 * RadiansToDegrees);
            return (resultLatitude, resultLongitude);
        }

        public static float NormalizeHeading(float heading)
        {
            heading %= 360f;
            if (heading < 0f)
            {
                heading += 360f;
            }

            return heading;
        }

        public static double NormalizeHeading(double heading)
        {
            heading %= 360.0;
            if (heading < 0.0)
            {
                heading += 360.0;
            }

            return heading;
        }

        /// <summary>
        /// Shortest signed rotation from <paramref name="from"/> to <paramref name="to"/>,
        /// in the range [-180, 180].
        /// </summary>
        public static float ShortestAngleDelta(float from, float to)
        {
            float delta = NormalizeHeading(to - from + 180f) - 180f;
            if (delta <= -180f && to > from)
            {
                return 180f;
            }

            return delta;
        }

        private static double NormalizeLongitude(double longitude)
        {
            longitude %= 360.0;
            if (longitude > 180.0)
            {
                longitude -= 360.0;
            }
            else if (longitude < -180.0)
            {
                longitude += 360.0;
            }

            return longitude;
        }
    }
}
