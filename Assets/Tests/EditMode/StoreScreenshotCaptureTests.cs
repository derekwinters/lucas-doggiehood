using Doggiehood.Core.Showcase;
using Doggiehood.Unity.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Doggiehood.Unity.EditModeTests
{
    /// <summary>
    /// #868, STORE-SHOT-015: a raw capture is written as a 2560×1440, 8-bit RGB
    /// PNG with no alpha channel, and a committed capture reads back as the
    /// same RGB bytes the comparison uses.
    /// </summary>
    public class StoreScreenshotCaptureTests
    {
        // PNG layout: the 8-byte signature, then the IHDR chunk's length and
        // type (8 bytes), then width, height (4 bytes each), bit depth, colour type.
        private const int WidthOffset = 16;
        private const int HeightOffset = 20;
        private const int BitDepthOffset = 24;
        private const int ColourTypeOffset = 25;
        private const int PngColourTypeRgb = 2;
        private const int EightBits = 8;

        private static int BigEndian(byte[] bytes, int offset) =>
            (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];

        [Test]
        public void TheEncodedCapture_IsA2560x1440RgbPng_WithNoAlpha()
        {
            var frame = new Texture2D(ShowcaseShots.WidthPx, ShowcaseShots.HeightPx, TextureFormat.RGBA32, false);
            try
            {
                var png = StoreScreenshotCapture.EncodePng(frame);

                Assert.That(BigEndian(png, WidthOffset), Is.EqualTo(ShowcaseShots.WidthPx));
                Assert.That(BigEndian(png, HeightOffset), Is.EqualTo(ShowcaseShots.HeightPx));
                Assert.That(png[BitDepthOffset], Is.EqualTo(EightBits));
                Assert.That(png[ColourTypeOffset], Is.EqualTo(PngColourTypeRgb), "RGB, no alpha");
            }
            finally
            {
                Object.DestroyImmediate(frame);
            }
        }

        [Test]
        public void AnEncodedCapture_ReadsBackAsTheSameRgbBytes()
        {
            var frame = new Texture2D(4, 2, TextureFormat.RGB24, false);
            try
            {
                var colours = new Color32[8];
                for (var i = 0; i < colours.Length; i++)
                {
                    colours[i] = new Color32((byte)(i * 30), (byte)(255 - i * 20), (byte)(i * 7), 255);
                }

                frame.SetPixels32(colours);
                frame.Apply();
                var rgb = StoreScreenshotCapture.RgbBytes(frame);
                var decoded = StoreScreenshotCapture.DecodeRgb(StoreScreenshotCapture.EncodePng(frame), out var w, out var h);

                Assert.That(w, Is.EqualTo(4));
                Assert.That(h, Is.EqualTo(2));
                Assert.That(decoded, Is.EqualTo(rgb));
                Assert.That(rgb.Length, Is.EqualTo(8 * CaptureComparison.ChannelsPerPixel));
            }
            finally
            {
                Object.DestroyImmediate(frame);
            }
        }
    }
}
