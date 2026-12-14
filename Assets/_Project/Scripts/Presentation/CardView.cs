using Solitaire.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Solitaire.Presentation
{
    public sealed class CardView : MonoBehaviour
    {
        public const int Width = 134, Height = 186;
        [Header("Card images")]
        [Tooltip("Illustration or back. Adjust the child RectTransform in Prefab Mode.")]
        [SerializeField] Image artwork;
        [Tooltip("Suit icon from DeckArt. Hidden on the back.")]
        [SerializeField] Image suit;
        [Tooltip("Rank symbol from DeckArt, tinted by suit. Hidden on the back.")]
        [SerializeField] Image rank;

        DeckArt deck;

        public void Initialize(DeckArt art) => deck = art;

        public RectTransform Rect => (RectTransform)transform;

        public void Paint(Face? face)
        {
            rank.enabled = suit.enabled = face.HasValue;
            if (!face.HasValue)
            {
                artwork.sprite = deck.back;
                return;
            }

            Face card = face.Value;
            artwork.sprite = deck.Illustration(card.Rank);
            suit.sprite = deck.Suit(card.Suit);
            rank.sprite = deck.RankSymbol(card.Rank);
            rank.color = deck.RankColor(card.Suit);
        }
    }
}
