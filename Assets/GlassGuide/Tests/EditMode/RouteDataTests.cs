using NUnit.Framework;
using GlassGuide;

namespace GlassGuide.Tests.EditMode
{
    public sealed class RouteDataTests
    {
        private const string ValidJson = @"{
            ""routeId"": ""test-route"",
            ""displayName"": ""Test Route"",
            ""language"": ""en-US"",
            ""waypoints"": [
                {
                    ""id"": ""wp1"",
                    ""name"": ""Test Point"",
                    ""latitude"": 10.0,
                    ""longitude"": 20.0,
                    ""radiusMeters"": 10,
                    ""text"": ""Test description"",
                    ""audioScript"": ""Test audio""
                }
            ]
        }";

        [Test]
        public void CreateFromJson_ValidJson_ReturnsRoute()
        {
            RouteData route = RouteData.CreateFromJson(ValidJson);
            Assert.AreEqual("test-route", route.routeId);
            Assert.AreEqual("Test Route", route.displayName);
            Assert.AreEqual("en-US", route.language);
            Assert.AreEqual(1, route.Count);
            Waypoint wp = route.GetWaypoint(0);
            Assert.AreEqual("wp1", wp.id);
            Assert.AreEqual("Test Point", wp.name);
            Assert.AreEqual(10.0, wp.latitude);
            Assert.AreEqual(20.0, wp.longitude);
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

        [Test]
        public void CreateFromJson_MultipleWaypoints_KeepsOrder()
        {
            string json = @"{
                ""waypoints"": [
                    { ""name"": ""First"", ""latitude"": 1.0, ""longitude"": 2.0 },
                    { ""name"": ""Second"", ""latitude"": 3.0, ""longitude"": 4.0 }
                ]
            }";

            RouteData route = RouteData.CreateFromJson(json);
            Assert.AreEqual(2, route.Count);
            Assert.AreEqual("First", route.GetWaypoint(0).name);
            Assert.AreEqual("Second", route.GetWaypoint(1).name);
        }

        [Test]
        public void CreateFromJson_EmptyWaypoints_Throws()
        {
            string json = @"{ ""routeId"": ""empty"", ""waypoints"": [] }";
            Assert.Throws<System.IO.InvalidDataException>(() => RouteData.CreateFromJson(json));
        }

        [Test]
        public void Validate_ValidRoute_ReturnsTrue()
        {
            RouteData route = RouteData.CreateFromJson(ValidJson);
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
    }
}
