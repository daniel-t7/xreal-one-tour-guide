using NUnit.Framework;
using GlassGuide;

namespace GlassGuide.Tests.EditMode
{
    public sealed class GeoMathTests
    {
        private const float DegreesTolerance = 0.05f;
        private const float MetersTolerance = 5f;

        [Test]
        public void HaversineDistance_SamePoint_ReturnsZero()
        {
            double distance = GeoMath.HaversineDistance(10.1000, 20.1000, 10.1000, 20.1000);
            Assert.AreEqual(0.0, distance, 0.001);
        }

        [Test]
        public void HaversineDistance_KnownValues_MatchExpected()
        {
            // Warsaw to Paris ~1367 km
            double distance = GeoMath.HaversineDistance(52.2297, 21.0122, 48.8566, 2.3522);
            Assert.AreEqual(1367000, distance, 5000);

            // Equator 1 degree longitude ~111 km
            double eqDistance = GeoMath.HaversineDistance(0, 0, 0, 1);
            Assert.AreEqual(111319, eqDistance, 1000);

            // Pole to equator ~10000 km
            double poleDist = GeoMath.HaversineDistance(90, 0, 0, 0);
            Assert.AreEqual(10007000, poleDist, 20000);
        }

        [Test]
        public void InitialBearing_CardinalDirections_AreCorrect()
        {
            // Due north
            double bearingNorth = GeoMath.InitialBearing(0, 0, 1, 0);
            Assert.AreEqual(0, bearingNorth, DegreesTolerance);

            // Due east
            double bearingEast = GeoMath.InitialBearing(0, 0, 0, 1);
            Assert.AreEqual(90, bearingEast, DegreesTolerance);

            // Due south
            double bearingSouth = GeoMath.InitialBearing(0, 0, -1, 0);
            Assert.AreEqual(180, bearingSouth, DegreesTolerance);

            // Due west
            double bearingWest = GeoMath.InitialBearing(0, 0, 0, -1);
            Assert.AreEqual(270, bearingWest, DegreesTolerance);
        }

        [Test]
        public void InitialBearing_SymmetricPoints_AreReciprocal()
        {
            double bearingAB = GeoMath.InitialBearing(10.1000, 20.1000, 10.1032, 20.0962);
            double bearingBA = GeoMath.InitialBearing(10.1032, 20.0962, 10.1000, 20.1000);

            double reciprocal = GeoMath.NormalizeHeading(bearingAB + 180.0);
            Assert.AreEqual(reciprocal, bearingBA, DegreesTolerance);
        }

        [Test]
        public void OffsetMeters_LocalEastNorth_MatchHaversine()
        {
            double originLat = 10.1000;
            double originLon = 20.1000;
            double targetLat = 10.1032;
            double targetLon = 20.0962;

            GeoMath.EastNorth offset = GeoMath.OffsetMeters(originLat, originLon, targetLat, targetLon);
            double haversine = GeoMath.HaversineDistance(originLat, originLon, targetLat, targetLon);

            double offsetDistance = System.Math.Sqrt(offset.East * offset.East + offset.North * offset.North);
            Assert.AreEqual(haversine, offsetDistance, MetersTolerance);
        }

        [Test]
        public void OffsetMeters_EastNorthSigns_AreCorrect()
        {
            double originLat = 42.0;
            double originLon = 23.0;

            // Target is east and north
            GeoMath.EastNorth ne = GeoMath.OffsetMeters(originLat, originLon, originLat + 0.001, originLon + 0.001);
            Assert.Greater(ne.North, 0);
            Assert.Greater(ne.East, 0);

            // Target is west and south
            GeoMath.EastNorth sw = GeoMath.OffsetMeters(originLat, originLon, originLat - 0.001, originLon - 0.001);
            Assert.Less(sw.North, 0);
            Assert.Less(sw.East, 0);
        }

        [Test]
        public void DestinationPoint_CircularTrip_ReturnsToOrigin()
        {
            double lat = 10.1000;
            double lon = 20.1000;
            double bearing = 45.0;
            double distance = 1000.0;

            var (midLat, midLon) = GeoMath.DestinationPoint(lat, lon, bearing, distance);
            var (backLat, backLon) = GeoMath.DestinationPoint(midLat, midLon, GeoMath.NormalizeHeading(bearing + 180.0), distance);

            Assert.AreEqual(lat, backLat, 0.0001);
            Assert.AreEqual(lon, backLon, 0.0001);
        }

        [Test]
        public void NormalizeHeading_Range_IsZeroTo360()
        {
            Assert.AreEqual(0f, GeoMath.NormalizeHeading(-720f), 0.001f);
            Assert.AreEqual(90f, GeoMath.NormalizeHeading(450f), 0.001f);
            Assert.AreEqual(270f, GeoMath.NormalizeHeading(-90f), 0.001f);
            Assert.AreEqual(359f, GeoMath.NormalizeHeading(719f), 0.001f);
        }

        [Test]
        public void ShortestAngleDelta_Range_IsMinus180To180()
        {
            Assert.AreEqual(30f, GeoMath.ShortestAngleDelta(0f, 30f), 0.001f);
            Assert.AreEqual(-30f, GeoMath.ShortestAngleDelta(30f, 0f), 0.001f);
            Assert.AreEqual(170f, GeoMath.ShortestAngleDelta(10f, 180f), 0.001f);
            Assert.AreEqual(-170f, GeoMath.ShortestAngleDelta(180f, 10f), 0.001f);
            Assert.AreEqual(0f, GeoMath.ShortestAngleDelta(0f, 360f), 0.001f);
            Assert.AreEqual(180f, GeoMath.ShortestAngleDelta(0f, 180f), 0.001f);
            Assert.AreEqual(-180f, GeoMath.ShortestAngleDelta(180f, 0f), 0.001f);
        }
    }
}