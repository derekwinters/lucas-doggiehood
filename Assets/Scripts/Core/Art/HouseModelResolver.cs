namespace Doggiehood.Core.Art
{
    /// <summary>
    /// The single source of truth for the model resource a house draws (#464):
    /// the same model-resource string WorldBuilder loads to render the house in
    /// the world. Both the world builder and the house-profile render-to-texture
    /// snapshot resolve through here, so a profile always shows the house's real
    /// model without a second, drift-prone copy of the rule.
    ///
    /// Engine-free so it lives beside the tables it composes; the Unity layer
    /// turns the returned name into a loaded, painted model.
    /// </summary>
    public static class HouseModelResolver
    {
        /// <summary>
        /// The model a house draws, at every level: its stored base's framing
        /// model (<c>base-NN-framing</c>) while vacant (#609), its finished
        /// Blender model (<c>base-NN-level1</c>) once a dog has moved in (#1111),
        /// as Core's resolved <see cref="World.HouseAppearance"/> names it (#777).
        /// #789 retired the Kenney per-level mesh ladder this used to resolve through.
        /// </summary>
        public static string ResolveModelName(World.House house)
        {
            if (house == null) throw new System.ArgumentNullException(nameof(house));
            return World.HouseAppearance.Resolve(house).ModelName;
        }

        /// <summary>
        /// #783: the installed pieces a house draws beside its base, in path order:
        /// each piece's fitted model at its attach point, in the base model's local
        /// ground frame (unmirrored; the view mirrors the frame with the base). The
        /// world and the house-profile thumbnail both draw these.
        /// </summary>
        public static System.Collections.Generic.IReadOnlyList<HousePieceModel> ResolvePieceModels(World.House house)
        {
            if (house == null) throw new System.ArgumentNullException(nameof(house));
            var models = new System.Collections.Generic.List<HousePieceModel>();
            foreach (var piece in World.HouseAppearance.Resolve(house).InstalledPieces)
            {
                var attach = World.HousePieces.AttachPoint(piece.BaseId, piece.Attach);
                models.Add(new HousePieceModel(piece.ModelName, BlenderModelAxes.BlenderToModelLocal(attach)));
            }

            return models;
        }
    }
}
