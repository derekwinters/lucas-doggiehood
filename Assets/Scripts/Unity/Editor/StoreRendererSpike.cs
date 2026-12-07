using System.IO;
using Doggiehood.Core.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Doggiehood.Unity.Editor
{
    /// <summary>
    /// #868 renderer go/no-go spike — throwaway. Renders a primitives-only scene
    /// and the real starting neighborhood (Main.unity + WorldBuilder) to PNG
    /// twice each in one editor process, and compares each pair (and, when
    /// <c>-spikeReference &lt;dir&gt;</c> is passed, against a previous process's
    /// PNGs) with the #868 tolerance: channel within 2, at most 0.1% of pixels.
    /// Removed once the real capture lands.
    /// </summary>
    public static class StoreRendererSpike
    {
        private const int Width = 2560;
        private const int Height = 1440;
        private const int ChannelTolerance = 2;
        private const double PixelFractionTolerance = 0.001;
        private const string MainScenePath = "Assets/Scenes/Main.unity";
        private const string OutArg = "-spikeOut";
        private const string ReferenceArg = "-spikeReference";

        public static void Run()
        {
            var outDir = ArgValue(OutArg) ?? "spike-out";
            var referenceDir = ArgValue(ReferenceArg);
            Directory.CreateDirectory(outDir);
            ShaderUtil.allowAsyncCompilation = false;
            Debug.Log($"[spike] graphics device: {SystemInfo.graphicsDeviceType} / {SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceVersion}");

            var ok = true;
            ok &= RenderPair(outDir, referenceDir, "primitives", BuildPrimitives);
            ok &= RenderPair(outDir, referenceDir, "world", BuildWorld);

            Debug.Log(ok ? "[spike] RESULT: PASS" : "[spike] RESULT: FAIL");
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool RenderPair(string outDir, string referenceDir, string name, System.Func<Camera> build)
        {
            var camera = build();
            var a = Render(camera);
            var b = Render(camera);
            File.WriteAllBytes(Path.Combine(outDir, name + "-a.png"), a.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(outDir, name + "-b.png"), b.EncodeToPNG());
            var ok = Compare(name + " a/b", a, b);
            if (referenceDir != null)
            {
                var refPath = Path.Combine(referenceDir, name + "-a.png");
                var reference = new Texture2D(2, 2, TextureFormat.RGB24, false);
                reference.LoadImage(File.ReadAllBytes(refPath));
                ok &= Compare(name + " vs previous process", reference, a);
            }

            return ok;
        }

        private static Texture2D Render(Camera camera)
        {
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;
            camera.targetTexture = rt;
            camera.aspect = (float)Width / Height;
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            camera.targetTexture = null;
            Object.DestroyImmediate(rt);
            return tex;
        }

        private static bool Compare(string label, Texture2D a, Texture2D b)
        {
            if (a.width != b.width || a.height != b.height)
            {
                Debug.LogError($"[spike] {label}: size {a.width}x{a.height} vs {b.width}x{b.height}");
                return false;
            }

            var pa = a.GetPixels32();
            var pb = b.GetPixels32();
            var differing = 0;
            var maxDelta = 0;
            var overTolerance = 0;
            for (var i = 0; i < pa.Length; i++)
            {
                var d = Mathf.Max(Mathf.Abs(pa[i].r - pb[i].r),
                    Mathf.Max(Mathf.Abs(pa[i].g - pb[i].g), Mathf.Abs(pa[i].b - pb[i].b)));
                if (d > 0) differing++;
                if (d > ChannelTolerance) overTolerance++;
                if (d > maxDelta) maxDelta = d;
            }

            var fraction = (double)overTolerance / pa.Length;
            var pass = fraction <= PixelFractionTolerance;
            Debug.Log($"[spike] {label}: differing={differing} overTolerance={overTolerance} ({fraction:P4}) maxDelta={maxDelta} -> {(pass ? "PASS" : "FAIL")}");

            // Sanity: an all-one-colour frame would "pass" trivially.
            var first = pa[0];
            var uniform = true;
            for (var i = 0; i < pa.Length && uniform; i += 997)
            {
                uniform = pa[i].Equals(first);
            }

            if (uniform)
            {
                Debug.LogError($"[spike] {label}: frame is a single colour — nothing rendered");
                return false;
            }

            return pass;
        }

        private static Camera BuildPrimitives()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camObj = new GameObject("SpikeCamera", typeof(Camera));
            var camera = camObj.GetComponent<Camera>();
            camera.transform.position = new Vector3(0f, 3f, -8f);
            camera.transform.LookAt(Vector3.zero);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.5f, 0.7f, 0.9f);
            var light = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.transform.localScale = new Vector3(3f, 1f, 3f);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = new Vector3(-1.5f, 0.5f, 0f);
            cube.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.position = new Vector3(1.5f, 0.6f, 0.5f);
            return camera;
        }

        private static Camera BuildWorld()
        {
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            var state = GameState.CreateNew();
            MapDataLoader.Apply(state);
            CameraReach.SyncToLiveMap(state);
            var root = WorldBuilder.Build(state);
            DogSpawner.SpawnDogs(state, root.transform);
            var camera = Camera.main;
            var rig = camera.GetComponent<CameraRig>() ?? camera.gameObject.AddComponent<CameraRig>();
            rig.ApplyConfiguration();
            return camera;
        }

        private static string ArgValue(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
