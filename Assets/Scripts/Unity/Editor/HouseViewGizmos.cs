using Doggiehood.Core.World;
using UnityEditor;
using UnityEngine;

namespace Doggiehood.Unity.Editor
{
    /// <summary>
    /// #126 bonus: door-position overlays for the real neighborhood houses,
    /// drawn in the Editor scene view only. A static [DrawGizmo] drawer
    /// rather than OnDrawGizmos on HouseView, so no gizmo code ships in the
    /// player assembly at all and HouseView stays logic-free. Since #1111 the
    /// door is the drawn Blender base's own (Core's
    /// <see cref="HouseSite.FrontDoorModelLocal"/>) carried by the house's
    /// actual placed "Model" transform — its position, yaw and mirror — never
    /// re-derived math.
    /// </summary>
    public static class HouseViewGizmos
    {
        [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected, typeof(HouseView))]
        private static void DrawDoorOverlay(HouseView view, GizmoType gizmoType)
        {
            if (!TryGetDoorWorldPosition(view, out var door))
            {
                return;
            }

            Gizmos.color = new Color(0.9f, 0.15f, 0.15f);
            Gizmos.DrawSphere(door, 0.3f);
            Gizmos.DrawLine(door, door + Vector3.up * 2f);
        }

        /// <summary>
        /// Where this placed house's front door is: its base's door point in the
        /// model's local frame, through the house's actual "Model" child
        /// transform. False for graybox-fallback houses (no model transform to
        /// read) and for views initialised without a base.
        /// </summary>
        public static bool TryGetDoorWorldPosition(HouseView view, out Vector3 door)
        {
            door = default;

            var visual = view.transform.Find(WorldBuilder.HouseModelChildName);
            if (visual == null || view.BaseId < HouseBases.FirstBaseId || view.BaseId > HouseBases.Count)
            {
                return false;
            }

            var local = HouseSite.FrontDoorModelLocal(view.BaseId);
            var point = visual.TransformPoint(new Vector3(local.X, 0f, local.Z));
            door = new Vector3(point.x, 0f, point.z);
            return true;
        }
    }
}
