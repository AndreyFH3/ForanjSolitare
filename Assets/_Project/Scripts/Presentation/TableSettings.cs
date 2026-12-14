using UnityEngine;

namespace Solitaire.Presentation
{
    [CreateAssetMenu(menuName = "Solitaire/Table settings")]
    public sealed class TableSettings : ScriptableObject
    {
        [Tooltip("Generate card positions at startup when Manual Deal is off.")]
        public bool proceduralLayout = true;
        public bool fixedSeed;
        public int seed = 42;
        [Min(0.01f)] public float travelSeconds = 0.26f;
        [Min(0.01f)] public float flipSeconds = 0.2f;
        public Vector2 bankPosition = new Vector2(-115, -223);
        public Vector2 activePosition = new Vector2(69, -223);
    }
}
