namespace Doggiehood.Core.World
{
    /// <summary>Which size a yard landscaping pick renders at (#170, #811): a
    /// large tree or a young one, drawn as its species' model
    /// (<see cref="TreeModels"/>). (The planter kind was removed in #243 — it
    /// placed oddly in the yard, so the whole code path is gone and only the
    /// two tree sizes remain.)</summary>
    public enum YardTreeKind
    {
        TreeLarge,
        TreeSmall,
    }
}
