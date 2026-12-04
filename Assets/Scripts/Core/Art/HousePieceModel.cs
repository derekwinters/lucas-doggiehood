using Doggiehood.Core.World;

namespace Doggiehood.Core.Art
{
    /// <summary>
    /// One installed upgrade piece as the view draws it (#783): its per-base fitted
    /// model (<c>piece-garage-base-NN</c> etc.) and where that model's origin goes,
    /// its attach point, in the imported base model's local ground frame (X, Z). The
    /// view places it in the frame the base model is yawed and mirrored in, so the
    /// piece follows the base.
    /// </summary>
    public readonly struct HousePieceModel
    {
        public string ModelName { get; }
        public GridPoint ModelLocal { get; }

        public HousePieceModel(string modelName, GridPoint modelLocal)
        {
            ModelName = modelName;
            ModelLocal = modelLocal;
        }
    }
}
