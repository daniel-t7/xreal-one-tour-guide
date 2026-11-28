using NUnit.Framework;
using GlassGuide;

namespace GlassGuide.Tests.EditMode
{
    public sealed class RouteDataTests
    {
        [Test]
        public void CreateSample_HasThreeWaypoints()
        {
            RouteData route = RouteData.CreateSample();
            Assert.AreEqual(3, route.Count);
            Assert.AreEqual("sofia-center", route.routeId);
            Assert.AreEqual("Sofia Center Walk", route.displayName);
        }

        [Test]
        public void CreateSample_WaypointsHaveValidCoordinates()
        {
            RouteData route = RouteData.CreateSample();
            for (int i = 0; i < route.Count; i++)
            {
                Waypoint wp = route.GetWaypoint(i);
                Assert.IsNotNull(wp);
                Assert.IsFalse(string.IsNullOrWhiteSpace(wp.id));
                Assert.IsFalse(string.IsNullOrWhiteSpace(wp.name));
                Assert.GreaterOrEqual(wp.latitude, -90.0);
                Assert.LessOrEqual(wp.latitude, 90.0);
                Assert.GreaterOrEqual(wp.longitude, -180.0);
                Assert.LessOrEqual(wp.longitude, 180.0);
                Assert.Greater(wp.radiusMeters, 0f);
                Assert.IsNotNull(wp.text);
                Assert.IsNotNull(wp.audioScript);
            }
        }

        [Test]
        public void Validate_ValidRoute_ReturnsTrue()
        {
            RouteData route = RouteData.CreateSample();
            Assert.IsTrue(route.Validate(out string error));
            Assert.IsNull(error);
        }

        [Test]
        public void Validate_EmptyRoute_ReturnsFalse()
        {
            RouteData route = RouteData.CreateInstance<RouteData>();
            route.waypoints = new System.Collections.Generic.List<Waypoint>();
            Assert.IsFalse(route.Validate(out string error));
            Assert.IsTrue(error.Contains("no waypoints"));
        }

        [Test]
        public void Validate_NullWaypoint_ReturnsFalse()
        {
            RouteData route = RouteData.CreateInstance<RouteData>();
            route.waypoints = new System.Collections.Generic.List<Waypoint> { null };
            Assert.IsFalse(route.Validate(out string error));
            Assert.IsTrue(error.Contains("null"));
        }

        [Test]
        public void Validate_InvalidLatitude_ReturnsFalse()
        {
            RouteData route = RouteData.CreateInstance<RouteData>();
            route.waypoints = new System.Collections.Generic.List<Waypoint>
            {
                new Waypoint { id = "1", name = "Test", latitude = 91.0, longitude = 0.0 }
            };
            Assert.IsFalse(route.Validate(out string error));
            Assert.IsTrue(error.Contains("latitude"));
        }

        [Test]
        public void CreateFromJson_ValidJson_ReturnsRoute()
        {
            string json = @"{
                ""routeId"": ""test-route"",
                ""displayName"": ""Test Route"",
                ""language"": ""en-US"",
                ""waypoints"": [
                    {
                        ""id"": ""wp1"",
                        ""name"": ""Test Point"",
                        ""latitude"": 42.0,
                        ""longitude"": 23.0,
                        ""radiusMeters"": 10,
                        ""text"": ""Test description"",
                        ""audioScript"": ""Test audio""
                    }
                ]
            }";

            RouteData route = RouteData.CreateFromJson(json);
            Assert.AreEqual("test-route", route.routeId);
            Assert.AreEqual("Test Route", route.displayName);
            Assert.AreEqual("en-US", route.language);
            Assert.AreEqual(1, route.Count);
            Waypoint wp = route.GetWaypoint(0);
            Assert.AreEqual("wp1", wp.id);
            Assert.AreEqual("Test Point", wp.name);
            Assert.AreEqual(42.0, wp.latitude);
            Assert.AreEqual(23.0, wp.longitude);
        }

        [Test]
        public void CreateFromJson_MissingFields_Normalized()
        {
            string json = @"{
                ""waypoints"": [
                    {
                        ""name"": ""Minimal"",
                        ""latitude"": 0.0,
                        ""longitude"": 0.0
                    }
                ]
            }";

            RouteData route = RouteData.CreateFromJson(json);
            Assert.AreEqual("route", route.routeId);
            Assert.AreEqual("Tour", route.displayName);
            Assert.AreEqual("en-US", route.language);
            Assert.AreEqual(1, route.Count);
            Waypoint wp = route.GetWaypoint(0);
            Assert.AreEqual("wp-0", wp.id);
            Assert.AreEqual(25f, wp.radiusMeters);
            Assert.AreEqual(string.Empty, wp.text);
            Assert.AreEqual(string.Empty, wp.audioScript);
        }
    }
}