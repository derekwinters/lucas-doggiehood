using System;
using System.Collections.Generic;

namespace Doggiehood.Core.World
{
    /// <summary>#813: the in-use pieces every fence style is built from
    /// (art-source/blender/environment/fences/README.md → Pieces).</summary>
    public enum FencePieceKind
    {
        /// <summary>One bay, post centre to post centre; contains no posts.</summary>
        Panel,

        /// <summary>The post at every joint inside a run.</summary>
        LinePost,

        /// <summary>The heavier post where two runs meet.</summary>
        CornerPost,

        /// <summary>The post where a connector meets the house.</summary>
        EndPost,
    }

    /// <summary>One drawn fence piece of a lot fence (#129, #813): which
    /// piece it is, where its ground pivot sits, the yaw it is drawn at and
    /// how much its length (model-local X) is scaled; height and thickness
    /// stay at scale 1 (the Blender models are in metres). Under Unity's yaw
    /// convention (degrees, clockwise from above) model-local +X lands on
    /// world (cos yaw, -sin yaw) and +Z on (sin yaw, cos yaw). A Blender fence
    /// piece's run follows Blender +X, which imports as model-local -X, and
    /// its finished face is Blender -Y, which imports as +Z
    /// (<see cref="Art.BlenderModelAxes"/>).</summary>
    public readonly struct FencePiece
    {
        public FencePieceKind Kind { get; }
        public GridPoint Position { get; }
        public float YawDegrees { get; }

        /// <summary>The length scale: a panel's share of a nominal bay; always 1 for a post.</summary>
        public float LengthScale { get; }

        public FencePiece(FencePieceKind kind, GridPoint position, float yawDegrees, float lengthScale)
        {
            Kind = kind;
            Position = position;
            YawDegrees = yawDegrees;
            LengthScale = lengthScale;
        }
    }

    /// <summary>
    /// Layout math for drawing a lot's <see cref="FenceRun"/>s from the
    /// approved Blender fence pieces (#813; first written for the Kenney
    /// fence piece, #129). Same Core-computes/Unity-instantiates pattern and
    /// same compress-to-fit rule as <see cref="WalkwayTiling"/>: a whole
    /// number of panels per run, each shrunk to exactly length/count (never
    /// stretched past a full bay), so the fence ends land precisely on the
    /// run ends; and a post on every joint (<see cref="LayOut"/>).
    /// <b>Invariant — a fence's panels always cover each run exactly, end to
    /// end, and a post stands on every joint; a panel is never stretched and
    /// a post is never scaled</b> (world-art.md → Fences).
    /// </summary>
    public static class FenceTiling
    {
        /// <summary>Model-local length of the retired Kenney fence piece
        /// (#129) along its local +X axis. With <see cref="Scale"/> it still
        /// fixes the nominal bay (<see cref="NominalPanelLength"/>).</summary>
        public const float PieceModelLength = 0.475f;

        /// <summary>
        /// The Kenney fence piece's uniform scale. Decision (#129,
        /// 2026-07-14): 5 — half the walkway/road ground-tile scale. The
        /// Blender fence pieces are drawn at scale 1 (#813), but the nominal
        /// bay keeps this length, and the Kenney yard trees still borrow the
        /// scale (<see cref="YardLandscaping.UniformScale"/>).
        /// </summary>
        public const float Scale = 5f;

        /// <summary>#813: one panel's nominal length, post centre to post
        /// centre — the Kenney piece's length at its x5 scale (2.375 m), so
        /// the whole-panel count per run is unchanged (world-art.md → Fences).</summary>
        public const float NominalPanelLength = PieceModelLength * Scale;

        private const float Epsilon = 0.001f;

        /// <summary>Keeps an exact multiple of the bay from picking up a
        /// superfluous panel to float error.</summary>
        private const float CountTolerance = 0.0001f;

        private const float HalfPanel = 0.5f;
        private const float HalfTurnDegrees = 180f;
        private const float RadiansToDegrees = (float)(180.0 / Math.PI);

        /// <summary>A post is drawn at its real size.</summary>
        private const float PostLengthScale = 1f;

        /// <summary>The panels tiling <paramref name="run"/> from its A
        /// end to its B end, in order.</summary>
        public static IReadOnlyList<FencePiece> PiecesAlong(FenceRun run)
        {
            var length = run.Length;
            if (length < Epsilon)
            {
                return Array.Empty<FencePiece>();
            }

            var (count, pieceLength) = Bays(length);
            var (dirX, dirZ) = Direction(run);
            var yawDegrees = RunYawDegrees(dirX, dirZ);

            var pieces = new List<FencePiece>(count);
            for (var i = 0; i < count; i++)
            {
                pieces.Add(new FencePiece(FencePieceKind.Panel, Along(run, dirX, dirZ, (i + HalfPanel) * pieceLength),
                    yawDegrees, pieceLength / NominalPanelLength));
            }

            return pieces;
        }

        /// <summary>
        /// #813: every piece of a fence along <paramref name="runs"/>, in the
        /// order the Blender lay-out (dh_fences.lay_runs) places them: for each
        /// run its panels (<see cref="PiecesAlong"/>) and a line post between
        /// every two of them, then a post on each of its ends not already
        /// posted. An end two runs share gets a corner post, turned with the run
        /// that arrives there first; an end only one run touches (where a
        /// connector meets the house) gets an end post, its body (Blender +X,
        /// model-local -X) pointing down the run, away from the house. Panels
        /// and line posts take the run's yaw, which turns their finished face
        /// (model-local +Z) to the run's left: out of the yard for the way
        /// <see cref="LotFence"/> traces its runs.
        /// </summary>
        public static IReadOnlyList<FencePiece> LayOut(IReadOnlyList<FenceRun> runs)
        {
            if (runs == null)
            {
                throw new ArgumentNullException(nameof(runs));
            }

            var pieces = new List<FencePiece>();
            var posted = new List<GridPoint>();
            foreach (var run in runs)
            {
                var length = run.Length;
                if (length < Epsilon)
                {
                    continue;
                }

                var panels = PiecesAlong(run);
                pieces.AddRange(panels);
                var (dirX, dirZ) = Direction(run);
                var yawDegrees = RunYawDegrees(dirX, dirZ);
                var pieceLength = length / panels.Count;
                for (var i = 1; i < panels.Count; i++)
                {
                    pieces.Add(new FencePiece(FencePieceKind.LinePost, Along(run, dirX, dirZ, i * pieceLength),
                        yawDegrees, PostLengthScale));
                }

                foreach (var (end, awayX, awayZ) in new[] { (run.A, dirX, dirZ), (run.B, -dirX, -dirZ) })
                {
                    if (posted.Exists(p => Near(p, end)))
                    {
                        continue;
                    }

                    posted.Add(end);
                    pieces.Add(SharedByAnotherRun(runs, run, end)
                        ? new FencePiece(FencePieceKind.CornerPost, end, yawDegrees, PostLengthScale)
                        : new FencePiece(FencePieceKind.EndPost, end, EndPostYawDegrees(awayX, awayZ), PostLengthScale));
                }
            }

            return pieces;
        }

        /// <summary>Enough whole bays to cover <paramref name="length"/>, each
        /// compressed to exactly length/count, never stretched.</summary>
        private static (int Count, float PieceLength) Bays(float length)
        {
            var count = Math.Max(1, (int)Math.Ceiling(length / NominalPanelLength - CountTolerance));
            return (count, length / count);
        }

        private static (float X, float Z) Direction(FenceRun run)
        {
            var length = run.Length;
            return ((run.B.X - run.A.X) / length, (run.B.Z - run.A.Z) / length);
        }

        /// <summary>Local +X maps to world (cos yaw, -sin yaw) under Unity's
        /// clockwise-from-above yaw, so pointing it down the run means
        /// yaw = atan2(-dirZ, dirX).</summary>
        private static float RunYawDegrees(float dirX, float dirZ) =>
            (float)Math.Atan2(-dirZ, dirX) * RadiansToDegrees;

        /// <summary>The yaw that points model-local -X (world (-cos yaw, sin yaw))
        /// along (<paramref name="awayX"/>, <paramref name="awayZ"/>): the run's
        /// own yaw turned by a half turn.</summary>
        private static float EndPostYawDegrees(float awayX, float awayZ) =>
            RunYawDegrees(awayX, awayZ) + HalfTurnDegrees;

        private static GridPoint Along(FenceRun run, float dirX, float dirZ, float distance) =>
            new GridPoint(run.A.X + dirX * distance, run.A.Z + dirZ * distance);

        private static bool SharedByAnotherRun(IReadOnlyList<FenceRun> runs, FenceRun self, GridPoint end)
        {
            foreach (var other in runs)
            {
                if (Near(other.A, self.A) && Near(other.B, self.B))
                {
                    continue;
                }

                if (Near(other.A, end) || Near(other.B, end))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Near(GridPoint a, GridPoint b) =>
            Math.Abs(a.X - b.X) < Epsilon && Math.Abs(a.Z - b.Z) < Epsilon;
    }
}
