using System;
using System.Collections.Generic;
using Doggiehood.Core.Ui;
using UnityEngine;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #957: loads the approved vector chrome kit (#842) sprites named by
    /// Core's <see cref="UiChromeKit"/> catalog, from Resources, once each.
    /// A sprite that cannot load comes back null, and the painters then draw
    /// the active theme's procedural paint instead (the same way the world
    /// keeps its graybox fallback). EditMode tests swap the loader to simulate
    /// a missing sprite.
    /// </summary>
    public static class ChromeKitSprites
    {
        private static readonly Func<string, Sprite> DefaultLoader = Resources.Load<Sprite>;
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        private static Func<string, Sprite> loader = DefaultLoader;

        /// <summary>The sprite for <paramref name="kit"/>, or null when it is
        /// missing. Misses are remembered too, so an IMGUI overlay that asks
        /// every frame does not hit Resources every frame.</summary>
        public static Sprite Load(UiKitSprite kit)
        {
            var path = kit.ResourcePath;
            if (Cache.TryGetValue(path, out var cached))
            {
                if (ReferenceEquals(cached, null))
                {
                    return null;
                }

                if (cached != null)
                {
                    return cached;
                }

                // Loaded once but since unloaded: load it again below.
            }

            var sprite = loader(path);
            Cache[path] = sprite;
            return sprite;
        }

        /// <summary>Test seam: load sprites through <paramref name="testLoader"/>
        /// (return null to simulate a sprite that cannot load).</summary>
        public static void OverrideLoaderForTests(Func<string, Sprite> testLoader)
        {
            loader = testLoader ?? DefaultLoader;
            Cache.Clear();
        }

        /// <summary>Back to loading from Resources, with a cold cache.</summary>
        public static void ResetLoader()
        {
            loader = DefaultLoader;
            Cache.Clear();
        }
    }
}
