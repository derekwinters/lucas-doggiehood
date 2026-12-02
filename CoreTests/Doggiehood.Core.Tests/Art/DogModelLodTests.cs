using Doggiehood.Core.Art;
using Doggiehood.Core.Cameras;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Art
{
    /// <summary>#922: a dog renders its low-detail (LOD1) model when the
    /// camera is zoomed out past the default view, and its full model at the
    /// default view and closer.</summary>
    public class DogModelLodTests
    {
        [Test]
        public void AtTheDefaultViewAndCloser_TheFullModelShows()
        {
            Assert.That(DogModelLod.UsesLowDetail(CameraController.DefaultZoom), Is.False);
            Assert.That(DogModelLod.UsesLowDetail(CameraController.MinZoom), Is.False);
        }

        [Test]
        public void ZoomedOutPastTheDefaultView_TheLowDetailModelShows()
        {
            Assert.That(DogModelLod.UsesLowDetail(CameraController.DefaultZoom + 0.5f), Is.True);
        }
    }
}
