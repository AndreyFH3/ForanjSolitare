using System.Collections.Generic;
using Solitaire.Domain;

namespace Solitaire.Generation
{
    public enum DealCheck { Solvable, Unsolvable, SearchLimit }

    public static class ManualDealSolver
    {
        // IDs are consecutive scene sibling indices (0–39).
        public static DealCheck Check(int[][] piles, Face[] faces, Face[] bank)
        {
            const int limit = 100_000;
            var layout = new CardLayout(piles);
            var blockers = new ulong[faces.Length];
            foreach (var pair in layout.Blockers)
                foreach (int above in pair.Value) blockers[pair.Key] |= 1UL << above;
            var visited = new HashSet<(ulong removed, int rank, int bankIndex)>();
            return Search(0, faces.Length, bank[0], 0);

            DealCheck Search(ulong removed, int remaining, Face current, int bankIndex)
            {
                if (remaining == 0) return DealCheck.Solvable;
                var state = (removed, current.Rank, bankIndex);
                if (visited.Contains(state)) return DealCheck.Unsolvable;
                if (visited.Count >= limit || bankIndex >= 512) return DealCheck.SearchLimit;
                visited.Add(state);

                for (int id = 0; id < faces.Length; id++)
                {
                    ulong bit = 1UL << id;
                    if ((removed & bit) != 0 || (blockers[id] & ~removed) != 0) continue;
                    if (!current.Accepts(faces[id])) continue;
                    var result = Search(removed | bit, remaining - 1, faces[id], bankIndex);
                    if (result != DealCheck.Unsolvable) return result;
                }

                return bankIndex + 1 < bank.Length
                    ? Search(removed, remaining, bank[bankIndex + 1], bankIndex + 1)
                    : DealCheck.Unsolvable;
            }
        }
    }
}
