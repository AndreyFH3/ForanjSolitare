using System;
using System.Collections.Generic;

namespace Solitaire.Generation
{
    public readonly struct DealStep
    {
        public int CardId { get; }
        public int Rank { get; }
        public int Suit { get; }

        public DealStep(int cardId, int rank, int suit)
        {
            CardId = cardId;
            Rank = rank;
            Suit = suit;
        }
    }

    public sealed class Combination
    {
        public int BankRank { get; }
        public int BankSuit { get; }
        public IReadOnlyList<DealStep> Steps { get; }

        internal Combination(int rank, int suit, DealStep[] steps)
        {
            BankRank = rank;
            BankSuit = suit;
            Steps = Array.AsReadOnly(steps);
        }
    }

    public static class LevelGenerator
    {
        // Each pile lists scene IDs from the exposed card down.
        public static IReadOnlyList<Combination> Generate(IReadOnlyList<int[]> piles, int seed)
        {
            if (piles == null) throw new ArgumentNullException(nameof(piles));
            var layout = new Solitaire.Domain.CardLayout(piles);
            var active = layout.Tops;
            int remaining = layout.Below.Count;
            if (remaining == 0) throw new ArgumentException("Empty layout", nameof(piles));
            var random = new Random(seed);
            var result = new List<Combination>();
            while (remaining > 0)
            {
                // One bank card plus one to six field cards.
                int count = random.Next(1, Math.Min(6, remaining) + 1);
                int bank = random.Next(1, 14);
                int rank = bank;
                int direction = random.Next(100) < 65 ? 1 : -1;
                int turn = count > 1 && random.Next(100) < 15 ? random.Next(1, count) : -1;
                var steps = new DealStep[count];
                for (int i = 0; i < count; i++)
                {
                    if (i == turn) direction = -direction;
                    rank = (rank + direction + 12) % 13 + 1;
                    int index = random.Next(active.Count);
                    int id = active[index];
                    steps[i] = new DealStep(id, rank, random.Next(4));
                    var below = layout.Below[id];
                    if (below.HasValue)
                        active[index] = below.Value;
                    else active.RemoveAt(index);
                }
                result.Add(new Combination(bank, random.Next(4), steps));
                remaining -= count;
            }
            return result.AsReadOnly();
        }
    }
}
