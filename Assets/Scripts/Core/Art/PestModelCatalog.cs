namespace Doggiehood.Core.Art
{
    /// <summary>
    /// #927: where the approved bug model (#334) lives in the game and what
    /// it is called. One file holds the bug's mesh and its looping WingFlap
    /// clip; the Unity <c>BugSwarmView</c> loads it by these names.
    /// </summary>
    public static class PestModelCatalog
    {
        /// <summary>The bug's <c>Resources.Load</c> path.</summary>
        public const string BugResourcePath = "pest_bug";

        /// <summary>The bug's asset path, under the pests model root.</summary>
        public const string BugAssetPath = "Assets/Art/Pests/bug/Resources/" + BugResourcePath + ".gltf";

        /// <summary>The bug's root node in the export. The clip's curve paths
        /// start at it, so the model instance carries this name under the
        /// node that plays the clip.</summary>
        public const string BugRootNodeName = "pest_bug";

        /// <summary>The bug's body node, the root node's child; it bobs, and
        /// the wings hang from it.</summary>
        public const string BugBodyNodeName = "pest_bug_body";

        /// <summary>The bug's one looping clip: the wings beat, the body bobs.</summary>
        public const string WingFlapClipName = "WingFlap";
    }
}
