using System;
using System.Collections.Generic;

namespace WeaveKit.Core
{
    public enum GridConnectivity { Four, Eight }

    public interface IRegionRoutePlanner
    {
        IReadOnlyList<int> Build(BoardState state, int seed, int color);
    }

    /// <summary>Prefer continuous courses of V stitches. Branch changes travel on the reverse side of the fabric.</summary>
    public sealed class KnitRegionRoutePlanner : IRegionRoutePlanner
    {
        // Preferred horizontal direction reverses on alternate courses. Explore
        // vertical neighbours before diagonal stitches at a colour boundary.
        private static readonly int[] Across = { 1, -1, 0, 0, 1, -1, 1, -1 };
        private static readonly int[] Down   = { 0,  0, 1,-1, 1,  1,-1, -1 };

        public IReadOnlyList<int> Build(BoardState state, int seed, int color)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var route = new List<int>();
            if (!state.CanFill(seed, color)) return route;

            var width = state.Definition.Width;
            var height = state.Definition.Height;
            var visited = new HashSet<int>();
            var frontier = new Stack<int>();
            frontier.Push(seed);
            while (frontier.Count > 0)
            {
                var index = frontier.Pop();
                if (!visited.Add(index)) continue;
                route.Add(index);
                var x = index % width;
                var y = index / width;
                var direction = (y & 1) == 0 ? 1 : -1;
                // Push in reverse priority so the nearest stitch on this row is next.
                for (var i = Across.Length - 1; i >= 0; i--)
                {
                    var nextX = x + direction * Across[i];
                    var nextY = y + Down[i];
                    if (nextX < 0 || nextY < 0 || nextX >= width || nextY >= height) continue;
                    var next = nextY * width + nextX;
                    if (!visited.Contains(next) && state.CanFill(next, color)) frontier.Push(next);
                }
            }
            return route;
        }
    }

    /// <summary>Deterministic DFS with explicit backtracking so the thread never jumps across a gap.</summary>
    public sealed class DepthFirstRegionRoutePlanner : IRegionRoutePlanner
    {
        public GridConnectivity Connectivity { get; }
        public DepthFirstRegionRoutePlanner(GridConnectivity connectivity = GridConnectivity.Eight)
        {
            if (connectivity != GridConnectivity.Four && connectivity != GridConnectivity.Eight)
                throw new ArgumentOutOfRangeException(nameof(connectivity));
            Connectivity = connectivity;
        }

        public IReadOnlyList<int> Build(BoardState state, int seed, int color)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var route = new List<int>();
            if (!state.CanFill(seed, color)) return route.AsReadOnly();
            var definition = state.Definition;
            var visited = new HashSet<int> { seed };
            var stack = new Stack<int>(); stack.Push(seed); route.Add(seed);
            while (stack.Count > 0)
            {
                var current = stack.Peek(); var next = -1;
                for (var dy = -1; dy <= 1 && next < 0; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    if (Connectivity == GridConnectivity.Four && Math.Abs(dx) + Math.Abs(dy) != 1) continue;
                    var x = current % definition.Width + dx; var y = current / definition.Width + dy;
                    if (x < 0 || y < 0 || x >= definition.Width || y >= definition.Height) continue;
                    var candidate = y * definition.Width + x;
                    if (state.CanFill(candidate, color) && visited.Add(candidate)) { next = candidate; break; }
                }
                if (next >= 0) { stack.Push(next); route.Add(next); }
                else { stack.Pop(); if (stack.Count > 0) route.Add(stack.Peek()); }
            }
            return route.AsReadOnly();
        }
    }
}
