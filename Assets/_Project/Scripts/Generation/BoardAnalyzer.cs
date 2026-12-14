using System;
using System.Collections.Generic;

namespace Solitaire.Generation
{
    public static class BoardAnalyzer
    {
        // Scene sibling index is both the card ID and its draw order, back to front.
        public static int[][] Analyze((float x, float y)[] centers, float width, float height)
        {
            if (centers == null || centers.Length == 0 || width <= 0 || height <= 0)
                throw new ArgumentException("Invalid board dimensions");
            // The nearest overlap is the direct neighbour. Deeper overlaps must belong to its chain.
            var below = new int[centers.Length];
            var covered = new bool[centers.Length];
            for (int id = 0; id < centers.Length; id++)
            {
                below[id] = -1;
                int ancestor = -1;
                for (int other = id - 1; other >= 0; other--)
                {
                    if (Math.Abs(centers[id].x - centers[other].x) >= width ||
                        Math.Abs(centers[id].y - centers[other].y) >= height) continue;
                    if (below[id] < 0)
                    {
                        if (covered[other])
                            throw new ArgumentException($"Card {other} has multiple direct blockers");
                        below[id] = ancestor = other;
                        covered[other] = true;
                    }
                    while (ancestor > other) ancestor = below[ancestor];
                    if (ancestor != other)
                        throw new ArgumentException($"Card {id} bridges {other} and {below[id]}");
                }
            }

            var paths = new List<int[]>();
            for (int top = 0; top < centers.Length; top++)
            {
                if (covered[top]) continue;
                var path = new List<int>();
                for (int id = top; id >= 0; id = below[id]) path.Add(id);
                paths.Add(path.ToArray());
            }
            paths.Sort((a, b) => a[a.Length - 1].CompareTo(b[b.Length - 1]));
            return paths.ToArray();
        }
    }
}
