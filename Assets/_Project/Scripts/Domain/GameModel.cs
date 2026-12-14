using System;
using System.Collections.Generic;

namespace Solitaire.Domain
{
    public enum Outcome { Playing, Won, Lost }

    public readonly struct Face
    {
        public readonly int Rank, Suit;
        public Face(int rank, int suit)
        {
            if (rank < 1 || rank > 13 || suit < 0 || suit > 3)
                throw new ArgumentOutOfRangeException();
            Rank = rank;
            Suit = suit;
        }

        public bool Accepts(Face next)
        {
            int delta = Math.Abs(Rank - next.Rank);
            return delta == 1 || delta == 12;
        }
    }

    public sealed class Card
    {
        public Face Face { get; }
        public IReadOnlyList<int> Blockers { get; }
        public int? Below { get; }
        public bool Removed { get; internal set; }

        internal Card(Face face, int? below, IReadOnlyList<int> blockers)
        {
            Blockers = blockers;
            Face = face;
            Below = below;
        }
    }

    public sealed class CardLayout
    {
        public readonly Dictionary<int, int?> Below = new Dictionary<int, int?>();
        public readonly Dictionary<int, List<int>> Blockers = new Dictionary<int, List<int>>();
        public readonly List<int> Tops = new List<int>();

        public CardLayout(IReadOnlyList<int[]> paths)
        {
            foreach (var path in paths)
            {
                if (path == null || path.Length == 0) throw new ArgumentException("Empty pile");
                Tops.Add(path[0]);
                for (int i = path.Length - 1; i >= 0; i--)
                {
                    int id = path[i];
                    int? next = i + 1 < path.Length ? path[i + 1] : (int?)null;
                    if (Below.ContainsKey(id))
                        throw new ArgumentException($"Repeated card {id} in layout");
                    Below.Add(id, next);
                    Blockers.Add(id, new List<int>());
                    if (next.HasValue) Blockers[next.Value].Add(id);
                }
            }
        }
    }

    public sealed class GameModel
    {
        readonly Dictionary<int, Card> cards = new Dictionary<int, Card>();
        readonly Queue<Face> bank;
        int remaining;
        public Card this[int id] => cards[id];
        public Face Current { get; private set; }
        public int Stock => bank.Count;

        public GameModel(int[][] piles, IDictionary<int, Face> faces, IEnumerable<Face> stock)
        {
            bank = new Queue<Face>(stock);
            Current = bank.Dequeue();
            var layout = new CardLayout(piles);
            foreach (var pair in layout.Below)
            {
                var card = new Card(faces[pair.Key], pair.Value, layout.Blockers[pair.Key]);
                cards.Add(pair.Key, card);
            }
            remaining = cards.Count;
        }

        public bool Exposed(int id)
        {
            Card card = cards[id];
            if (card.Removed) return false;
            foreach (int blocker in card.Blockers)
                if (!cards[blocker].Removed) return false;
            return true;
        }

        public Outcome Result
        {
            get
            {
                if (remaining == 0) return Outcome.Won;
                if (Stock > 0) return Outcome.Playing;
                foreach (var pair in cards)
                    if (Exposed(pair.Key) && Current.Accepts(pair.Value.Face)) return Outcome.Playing;
                return Outcome.Lost;
            }
        }

        public bool TryPlay(int? id)
        {
            if (remaining == 0) return false;
            if (!id.HasValue)
            {
                if (Stock == 0) return false;
                Current = bank.Dequeue();
                return true;
            }
            if (!cards.TryGetValue(id.Value, out Card card) || !Exposed(id.Value) ||
                !Current.Accepts(card.Face)) return false;
            card.Removed = true;
            remaining--;
            Current = card.Face;
            return true;
        }
    }
}
