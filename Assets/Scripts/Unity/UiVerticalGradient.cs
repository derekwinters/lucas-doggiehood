using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Doggiehood.Unity
{
    /// <summary>
    /// #966: a top-to-bottom two-colour gradient across a UGUI graphic, done as a
    /// vertex-colour mesh effect so it needs no texture and no custom shader
    /// (the default UI material, device-safe like the rest of the chrome).
    /// The graphic's own alpha is kept; the graphic's colour is ignored while
    /// the effect is enabled.
    /// </summary>
    public sealed class UiVerticalGradient : BaseMeshEffect
    {
        [SerializeField] private Color top = Color.white;
        [SerializeField] private Color bottom = Color.white;

        private static readonly List<UIVertex> Vertices = new List<UIVertex>();

        public Color Top => top;

        public Color Bottom => bottom;

        public void Set(Color topColor, Color bottomColor)
        {
            top = topColor;
            bottom = bottomColor;
            if (graphic != null)
            {
                graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0)
            {
                return;
            }

            Vertices.Clear();
            vh.GetUIVertexStream(Vertices);

            var minY = float.MaxValue;
            var maxY = float.MinValue;
            foreach (var vertex in Vertices)
            {
                minY = Mathf.Min(minY, vertex.position.y);
                maxY = Mathf.Max(maxY, vertex.position.y);
            }

            var span = Mathf.Max(maxY - minY, Mathf.Epsilon);
            for (var i = 0; i < Vertices.Count; i++)
            {
                var vertex = Vertices[i];
                var t = (vertex.position.y - minY) / span;
                var color = Color.Lerp(bottom, top, t);
                color.a *= vertex.color.a / (float)byte.MaxValue;
                vertex.color = color;
                Vertices[i] = vertex;
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(Vertices);
        }
    }
}
