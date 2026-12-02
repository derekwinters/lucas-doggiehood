using Doggiehood.Core.Cameras;

namespace Doggiehood.Core.Art
{
    /// <summary>
    /// When a dog shows its low-detail model (#922): once the camera is
    /// zoomed out past the default view (a larger orthographic half-height
    /// than <see cref="CameraController.DefaultZoom"/>). At the default view
    /// and closer the full model shows.
    /// </summary>
    public static class DogModelLod
    {
        /// <summary>The zoom (orthographic half-height, metres) above which
        /// dogs switch to the low-detail model.</summary>
        public const float LowDetailAboveZoom = CameraController.DefaultZoom;

        public static bool UsesLowDetail(float zoom) => zoom > LowDetailAboveZoom;
    }
}
