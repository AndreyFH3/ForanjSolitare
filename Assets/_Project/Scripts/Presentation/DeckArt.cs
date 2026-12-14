using System;
using UnityEngine;

namespace Solitaire.Presentation
{
    [CreateAssetMenu(menuName = "Solitaire/Deck art")]
    public sealed class DeckArt : ScriptableObject
    {
        public CardView cardPrefab;
        [Header("Rank illustrations")]
        public Sprite ace;
        public Sprite two;
        public Sprite three;
        public Sprite four;
        public Sprite five;
        public Sprite six;
        public Sprite seven;
        public Sprite eight;
        public Sprite nine;
        public Sprite ten;
        public Sprite jack;
        public Sprite queen;
        public Sprite king;
        [Header("Rank symbols (A, 2–10, J, Q, K)")]
        [SerializeField] Sprite[] rankSymbols = new Sprite[13];
        public Sprite RankSymbol(int rank) => rankSymbols[rank - 1];

        [Header("Suits")]
        public Sprite hearts;
        public Sprite diamonds;
        public Sprite spades;
        public Sprite clubs;
        [Header("Table")]
        public Sprite back;
        public Color red = new Color32(185, 34, 33, 255);
        public Color black = new Color32(23, 28, 54, 255);

        public Color RankColor(int suit) => suit < 2 ? red : black;

        public Sprite Illustration(int rank) => rank switch
        {
            1 => ace,
            2 => two,
            3 => three,
            4 => four,
            5 => five,
            6 => six,
            7 => seven,
            8 => eight,
            9 => nine,
            10 => ten,
            11 => jack,
            12 => queen,
            13 => king,
            _ => throw new ArgumentOutOfRangeException(nameof(rank))
        };

        public Sprite Suit(int suit) => suit switch
        {
            0 => hearts,
            1 => diamonds,
            2 => spades,
            3 => clubs,
            _ => throw new ArgumentOutOfRangeException(nameof(suit))
        };
    }
}
