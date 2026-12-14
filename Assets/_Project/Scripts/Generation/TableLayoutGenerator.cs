using System;

namespace Solitaire.Generation
{
    public static class TableLayoutGenerator
    {
        public const int CardCount = 40;

        // Centers are in 1280 × 720 canvas units relative to its center, with Y pointing up.
        public static (float x, float y)[] Generate(int seed)
        {
            var random = new Random(seed);
            int lanes = random.Next(4, 7);
            var centers = new (float x, float y)[CardCount];
            float width = 1220f / lanes;
            int id = 0;
            for (int lane = 0; lane < lanes; lane++)
            {
                int count = CardCount / lanes + (lane < CardCount % lanes ? 1 : 0);
                float x = width * (lane - (lanes - 1) / 2f);
                float y = random.Next(112, 156);
                int direction = random.Next(2) == 0 ? 1 : -1;
                float reach = width / 2 - 74;
                float offset = reach * random.Next(65, 101) / 100f;
                if (random.Next(2) == 0) offset = -offset;

                for (int i = 0; i < count; i++)
                {
                    float t = 2f * i / (count - 1) - 1;
                    centers[id++] = (x + offset * t, y + direction * 104 * t);
                }
            }
            return centers;
        }
    }
}
