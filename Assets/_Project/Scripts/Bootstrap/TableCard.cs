using System;
using Solitaire.Domain;
using Solitaire.Presentation;
using UnityEngine;

namespace Solitaire.Bootstrap
{
    [Serializable]
    public struct TableFace
    {
        public enum Suit { Hearts, Diamonds, Spades, Clubs }
        public enum Rank { Unassigned, Ace, Two, Three, Four, Five, Six, Seven, Eight, Nine, Ten, Jack, Queen, King }

        public Rank rank;
        public Suit suit;

        public TableFace(int rank, int suit)
        {
            this.rank = (Rank)rank;
            this.suit = (Suit)suit;
        }

        public Face ToFace() => new Face((int)rank, (int)suit);

        public override string ToString() => rank == Rank.Unassigned ? "Unassigned" : $"{rank} {suit}";
    }

    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(CardView))]
    public sealed class TableCard : MonoBehaviour
    {
        public TableFace face;

#if UNITY_EDITOR
        // Edit Mode updates run when the scene changes. Play Mode belongs to TableView.
        void Update()
        {
            if (UnityEngine.Application.isPlaying || !transform.parent) return;
            if (!transform.parent.TryGetComponent<GameBootstrap>(out var board) || !board.Deck) return;
            var view = GetComponent<CardView>();
            view.Initialize(board.Deck);
            var preview = face;
            if (preview.rank == TableFace.Rank.Unassigned)
                preview.rank = TableFace.Rank.Ace;
            view.Paint(preview.ToFace());
        }
#endif
    }
}
