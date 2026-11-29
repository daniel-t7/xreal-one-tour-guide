using NUnit.Framework;
using GlassGuide;

namespace GlassGuide.Tests.EditMode
{
    public sealed class PoiServiceTests
    {
        [Test]
        public void IsLandmarkLike_NamedLandmark_ReturnsTrue()
        {
            Assert.IsTrue(PoiService.IsLandmarkLike("Александър Невски"));
            Assert.IsTrue(PoiService.IsLandmarkLike("Church of Saint George"));
        }

        [Test]
        public void IsLandmarkLike_StreetOrNeighborhood_ReturnsFalse()
        {
            Assert.IsFalse(PoiService.IsLandmarkLike("Улица Витоша"));
            Assert.IsFalse(PoiService.IsLandmarkLike("Квартал Лозенец"));
            Assert.IsFalse(PoiService.IsLandmarkLike("Main Street"));
        }

        [Test]
        public void IsLandmarkLike_AdministrativePage_ReturnsFalse()
        {
            Assert.IsFalse(PoiService.IsLandmarkLike("Община Средец"));
            Assert.IsFalse(PoiService.IsLandmarkLike("Municipality of Springfield"));
            Assert.IsFalse(PoiService.IsLandmarkLike("Category:Buildings in Springfield"));
        }

        [Test]
        public void HasLandmarkKeyword_LandmarkTerms_ReturnsTrue()
        {
            Assert.IsTrue(PoiService.HasLandmarkKeyword("Боянска църква"));
            Assert.IsTrue(PoiService.HasLandmarkKeyword("National Museum of History"));
            Assert.IsFalse(PoiService.HasLandmarkKeyword("Александър Невски"));
        }
    }
}
