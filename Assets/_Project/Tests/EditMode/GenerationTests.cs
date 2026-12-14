using System;
using NUnit.Framework;
using Solitaire.Domain;
using Solitaire.Generation;

namespace Solitaire.Tests
{
    public sealed class GenerationTests
    {
        [Test]
        public void ProceduralLayoutsVaryBySeedAndFitAboveTheBank()
        {
            var first = TableLayoutGenerator.Generate(42);
            CollectionAssert.AreEqual(first, TableLayoutGenerator.Generate(42));
            CollectionAssert.AreNotEqual(first, TableLayoutGenerator.Generate(43));

            for (int seed = 0; seed < 1000; seed++)
            {
                var centers = TableLayoutGenerator.Generate(seed);
                Assert.AreEqual(40, centers.Length);
                foreach (var (x, y) in centers)
                {
                    Assert.That(x, Is.InRange(-573f, 573f));
                    Assert.That(y, Is.InRange(-37f, 267f));
                }
                var piles = BoardAnalyzer.Analyze(centers, 134, 186);
                Assert.That(piles.Length, Is.InRange(4, 6));
            }
        }

        [Test]
        public void ManualCheckUsesStockInOrderAndRespectsCoveredCards()
        {
            var piles = new[] { new[] { 0, 1 } };
            var faces = new[] { new Face(7, 0), new Face(1, 0) };
            var king = new Face(13, 1);
            var six = new Face(6, 2);

            Assert.AreEqual(DealCheck.Solvable, ManualDealSolver.Check(piles, faces, new[] { six, king }));
            Assert.AreEqual(DealCheck.Unsolvable, ManualDealSolver.Check(piles, faces, new[] { king, six }));
        }

        [NUnit.Framework.Test]
        public void ReplayTenThousandDeals()
        {
            var piles = new int[4][];
            for (int p = 0; p < piles.Length; p++)
            {
                piles[p] = new int[10];
                for (int i = 0; i < 10; i++) piles[p][i] = p * 10 + i;
            }

            for (int seed = 0; seed < 10000; seed++)
            {
                var tops = new int[4];
                int total = 0;
                foreach (var group in LevelGenerator.Generate(piles, seed))
                {
                    if (group.Steps.Count < 1 || group.Steps.Count > 6)
                        throw new Exception($"Invalid length at seed {seed}");
                    int current = group.BankRank;
                    foreach (var step in group.Steps)
                    {
                        int p = step.CardId / 10;
                        if (step.CardId != piles[p][tops[p]++])
                            throw new Exception($"Covered card at seed {seed}");
                        int delta = Math.Abs(current - step.Rank);
                        if (step.Rank < 1 || step.Rank > 13 || (delta != 1 && delta != 12))
                            throw new Exception($"Invalid rank at seed {seed}");
                        current = step.Rank;
                        total++;
                    }
                }
                if (total != 40) throw new Exception($"Incomplete deal at seed {seed}");
            }
        }
    }
}
