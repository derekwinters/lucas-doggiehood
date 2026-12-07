using System;
using System.Collections.Generic;
using System.IO;
using Doggiehood.Core.Showcase;
using Doggiehood.Core.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Doggiehood.Unity.Editor
{
    /// <summary>
    /// #868: renders the raw store screenshots (STORE-SHOT-015) headlessly, in
    /// the game-ci editor container on its software renderer. Two entry
    /// points for <c>-executeMethod</c>:
    ///
    /// <list type="bullet">
    /// <item><see cref="Verify"/> — what CI runs (STORE-SHOT-018): renders
    /// every shot fresh, compares each with the committed capture within
    /// STORE-SHOT-017's tolerance, writes the fresh frame and a difference
    /// image for each failure under <see cref="ArtifactsFolder"/>, and exits
    /// non-zero on any failure. It never writes a committed capture.</item>
    /// <item><see cref="Record"/> — overwrites the committed captures. Only a
    /// person, or the label-triggered re-record flow (#987) whose output
    /// lands in a pull request, runs it. <b>Invariant — a store screenshot is
    /// never re-recorded by CI.</b></item>
    /// </list>
    /// </summary>
    public static class StoreScreenshotCapture
    {
        /// <summary>The game scene the shots are staged in (its camera and render settings).</summary>
        public const string MainScenePath = "Assets/Scenes/Main.unity";

        /// <summary>Where Verify puts fresh frames and difference images for failing shots.</summary>
        public const string ArtifactsFolder = "artifacts/store-screenshots";

        /// <summary>A difference image dims matching pixels to this fraction.</summary>
        private const float DiffDimming = 0.25f;

        private const int ExitPass = 0;
        private const int ExitFail = 1;

        private static readonly Color32 DiffMarker = new Color32(255, 0, 255, 255);

        /// <summary>CI's entry point: render and compare, never write a committed capture.</summary>
        public static void Verify()
        {
            var failures = 0;
            foreach (var (id, frame) in RenderAll())
            {
                var path = ShowcaseShots.RawPath(id);
                if (!File.Exists(path))
                {
                    Debug.LogError($"[store-screenshots] {id}: FAIL — no committed capture at {path}.");
                    WriteArtifact(id + "-fresh.png", EncodePng(frame));
                    failures++;
                    UnityEngine.Object.DestroyImmediate(frame);
                    continue;
                }

                var expected = DecodeRgb(File.ReadAllBytes(path), out var width, out var height);
                var actual = RgbBytes(frame);
                var result = CaptureComparison.Compare(expected, width, height, actual, frame.width, frame.height);
                if (result.Matches)
                {
                    Debug.Log($"[store-screenshots] {id}: PASS — {result.PixelsOverTolerance} pixel(s) over the " +
                              $"channel tolerance, max channel difference {result.MaxChannelDelta}.");
                }
                else
                {
                    var why = result.SizeMismatch
                        ? $"size {frame.width}x{frame.height}, committed {width}x{height}"
                        : $"{result.PixelsOverTolerance} pixel(s) ({result.DifferingFraction:P4}) over the channel tolerance, " +
                          $"max channel difference {result.MaxChannelDelta}";
                    Debug.LogError($"[store-screenshots] {id}: FAIL — {why}.");
                    WriteArtifact(id + "-fresh.png", EncodePng(frame));
                    if (!result.SizeMismatch)
                    {
                        WriteArtifact(id + "-diff.png", DiffPng(frame, result));
                    }

                    failures++;
                }

                UnityEngine.Object.DestroyImmediate(frame);
            }

            Debug.Log(failures == 0
                ? "[store-screenshots] RESULT: every store screenshot matches its committed capture."
                : $"[store-screenshots] RESULT: {failures} store screenshot(s) do not match. Nothing was re-recorded.");
            EditorApplication.Exit(failures == 0 ? ExitPass : ExitFail);
        }

        /// <summary>Overwrites the committed captures. Never run by CI's verify job.</summary>
        public static void Record()
        {
            foreach (var (id, frame) in RenderAll())
            {
                var path = ShowcaseShots.RawPath(id);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, EncodePng(frame));
                Debug.Log($"[store-screenshots] {id}: recorded {path}.");
                UnityEngine.Object.DestroyImmediate(frame);
            }

            EditorApplication.Exit(ExitPass);
        }

        /// <summary>Stages and renders every shot in Core's table, in order.</summary>
        private static IEnumerable<(string Id, Texture2D Frame)> RenderAll()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.LogError("[store-screenshots] no graphics device: the capture must run without -nographics (STORE-SHOT-015).");
                EditorApplication.Exit(ExitFail);
                yield break;
            }

            Debug.Log($"[store-screenshots] renderer: {SystemInfo.graphicsDeviceType} / {SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceVersion}");
            ShaderUtil.allowAsyncCompilation = false;

            var ids = new List<string>();
            foreach (var shot in ShowcaseShots.For(BuildShowcase()))
            {
                ids.Add(shot.Id);
            }

            foreach (var id in ids)
            {
                // A fresh scene and a fresh showcase for every shot: nothing one
                // staging leaves behind can reach the next.
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
                var state = BuildShowcase();
                var definition = ShowcaseShots.For(state).Find(id);
                using (var staged = StoreShotStager.Stage(definition, state))
                {
                    yield return (id, Render(staged));
                }
            }
        }

        private static GameState BuildShowcase() => ShowcaseSave.Build(MapDataLoader.Load().Map);

        private static ShowcaseShotDefinition Find(this IReadOnlyList<ShowcaseShotDefinition> shots, string id)
        {
            foreach (var shot in shots)
            {
                if (shot.Id == id)
                {
                    return shot;
                }
            }

            throw new InvalidOperationException($"ShowcaseShots has no {id}.");
        }

        /// <summary>The world and UGUI canvas through the camera, then the IMGUI
        /// HUD and toast painted over it, read back as a 2560×1440 RGB frame.</summary>
        private static Texture2D Render(StagedStoreShot staged)
        {
            staged.Camera.Render();
            StoreImguiPass.Paint(staged.Frame, staged.Hud, staged.Toast);

            var resolved = RenderTexture.GetTemporary(ShowcaseShots.WidthPx, ShowcaseShots.HeightPx, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(staged.Frame, resolved);
            var previous = RenderTexture.active;
            RenderTexture.active = resolved;
            var frame = new Texture2D(ShowcaseShots.WidthPx, ShowcaseShots.HeightPx, TextureFormat.RGB24, false);
            frame.ReadPixels(new Rect(0, 0, ShowcaseShots.WidthPx, ShowcaseShots.HeightPx), 0, 0);
            frame.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(resolved);
            return frame;
        }

        /// <summary>STORE-SHOT-015: an 8-bit RGB PNG with no alpha channel.</summary>
        public static byte[] EncodePng(Texture2D frame)
        {
            if (frame.format == TextureFormat.RGB24)
            {
                return frame.EncodeToPNG();
            }

            var rgb = new Texture2D(frame.width, frame.height, TextureFormat.RGB24, false);
            try
            {
                rgb.SetPixels32(frame.GetPixels32());
                rgb.Apply();
                return rgb.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rgb);
            }
        }

        /// <summary>The frame's pixels as R, G, B bytes in Unity's row order —
        /// the layout <see cref="CaptureComparison"/> compares.</summary>
        public static byte[] RgbBytes(Texture2D frame)
        {
            var pixels = frame.GetPixels32();
            var rgb = new byte[pixels.Length * CaptureComparison.ChannelsPerPixel];
            for (var i = 0; i < pixels.Length; i++)
            {
                var o = i * CaptureComparison.ChannelsPerPixel;
                rgb[o] = pixels[i].r;
                rgb[o + 1] = pixels[i].g;
                rgb[o + 2] = pixels[i].b;
            }

            return rgb;
        }

        /// <summary>Decodes a committed PNG to the same RGB byte layout as <see cref="RgbBytes"/>.</summary>
        public static byte[] DecodeRgb(byte[] png, out int width, out int height)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                texture.LoadImage(png);
                width = texture.width;
                height = texture.height;
                return RgbBytes(texture);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        /// <summary>The fresh frame, dimmed, with every pixel over the channel tolerance in magenta.</summary>
        private static byte[] DiffPng(Texture2D fresh, CaptureComparisonResult result)
        {
            var pixels = fresh.GetPixels32();
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = result.OverToleranceMask[i]
                    ? DiffMarker
                    : Color32.Lerp(new Color32(0, 0, 0, byte.MaxValue), pixels[i], DiffDimming);
            }

            var diff = new Texture2D(fresh.width, fresh.height, TextureFormat.RGB24, false);
            try
            {
                diff.SetPixels32(pixels);
                diff.Apply();
                return diff.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(diff);
            }
        }

        private static void WriteArtifact(string name, byte[] bytes)
        {
            Directory.CreateDirectory(ArtifactsFolder);
            File.WriteAllBytes(Path.Combine(ArtifactsFolder, name), bytes);
        }
    }

    /// <summary>
    /// #868: paints the game's IMGUI layers (the HUD and the toast) into the
    /// capture target. A camera render draws the world and the UGUI canvas but
    /// never IMGUI, which Unity only runs inside a GUI view's repaint, so this
    /// opens a borderless editor window the size of the frame and paints the
    /// layers from its repaint into the frame. Each layer draws with its own
    /// <c>Paint</c>, the same code its <c>OnGUI</c> runs in play.
    /// </summary>
    internal sealed class StoreImguiPass : EditorWindow
    {
        private RenderTexture target;
        private HudOverlay hud;
        private ToastView toast;
        private bool painted;

        public static void Paint(RenderTexture target, HudOverlay hud, ToastView toast)
        {
            var window = CreateInstance<StoreImguiPass>();
            try
            {
                window.target = target;
                window.hud = hud;
                window.toast = toast;
                window.position = new Rect(0, 0, ShowcaseShots.WidthPx, ShowcaseShots.HeightPx);
                window.ShowPopup();
                window.SendEvent(new Event { type = EventType.Repaint });
                if (!window.painted)
                {
                    throw new InvalidOperationException("[store-screenshots] the IMGUI pass did not repaint.");
                }
            }
            finally
            {
                window.Close();
            }
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || target == null || painted)
            {
                return;
            }

            if (Screen.width != ShowcaseShots.WidthPx || Screen.height != ShowcaseShots.HeightPx)
            {
                throw new InvalidOperationException(
                    $"[store-screenshots] the IMGUI pass is {Screen.width}x{Screen.height}, not " +
                    $"{ShowcaseShots.WidthPx}x{ShowcaseShots.HeightPx}: the X screen is too small (STORE-SHOT-015).");
            }

            var previous = RenderTexture.active;
            RenderTexture.active = target;
            hud.Paint();
            if (toast != null)
            {
                toast.Paint();
            }

            RenderTexture.active = previous;
            painted = true;
        }
    }
}
