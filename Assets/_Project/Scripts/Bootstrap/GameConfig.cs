using UnityEngine;
using Solitaire.Presentation;

namespace Solitaire.Bootstrap
{
    [CreateAssetMenu(menuName = "Solitaire/Game config")]
    public sealed class GameConfig : ScriptableObject
    {
        public DeckArt deck;
        public TableSettings table;
        public TableHud hudPrefab;
    }
}
