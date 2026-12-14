using NUnit.Framework;
using Solitaire.Application;
using Solitaire.Domain;
using Solitaire.Generation;

namespace Solitaire.Tests
{
    public sealed class RulesTests
    {
        [Test]
        public void ReplayThroughModel()
        {
            for (int seed = 0; seed < 10000; seed++)
            {
                var piles = BoardAnalyzer.Analyze(TableLayoutGenerator.Generate(seed),134,186);
                var deal = LevelGenerator.Generate(piles,seed);
                var model = GameController.CreateModel(piles,deal);
                var seen = new bool[40];
                int total = 0;
                foreach (var pile in piles)
                {
                    for (int i = 0; i < pile.Length; i++)
                    {
                        int id = pile[i];
                        var card = model[id];
                        if (seen[id] || card.Blockers.Count != (i == 0 ? 0 : 1) ||
                            (i > 0 && card.Blockers[0] != pile[i - 1]) ||
                            card.Below != (i + 1 < pile.Length ? pile[i + 1] : (int?)null))
                            Assert.Fail($"Invalid neighbours at seed {seed}, card {id}");
                        seen[id] = true;
                        total++;
                    }
                }
                if (total != 40) Assert.Fail($"Incomplete layout at seed {seed}");
                if (model.Exposed(0) || model.TryPlay(0)) Assert.Fail("Covered card");
                for (int i = 0; i < deal.Count; i++)
                {
                    if (i > 0 && !model.TryPlay(null)) Assert.Fail("Empty stock");
                    foreach (var step in deal[i].Steps)
                        if (!model.TryPlay(step.CardId)) Assert.Fail($"Seed {seed}");
                }
                if (model.Result != Outcome.Won) Assert.Fail($"Seed {seed}");
            }
        }

        [Test]
        public void AllFacesWrapAndIgnoreSuit()
        {
            for (int rank = 1; rank <= 13; rank++)
                for (int suit = 0; suit < 4; suit++)
                {
                    var face = new Face(rank,suit);
                    Assert.IsTrue(face.Accepts(new Face(rank % 13 + 1,0)));
                    Assert.IsTrue(face.Accepts(new Face(rank == 1 ? 13 : rank - 1,3)));
                    Assert.IsFalse(face.Accepts(face));
                }
        }

        [Test]
        public void ExhaustedStockWithoutMovesLoses()
        {
            var model = new GameModel(new[] { new[] {0} },
                new System.Collections.Generic.Dictionary<int, Face> { [0] = new Face(5,0) },
                new[] {new Face(7,1)});
            Assert.AreEqual(Outcome.Lost,model.Result);
            Assert.IsFalse(model.TryPlay(null));
        }

        [Test]
        public void RejectsFork()
        {
            Assert.Throws<System.ArgumentException>(() =>
                BoardAnalyzer.Analyze(new[] {(0f,0f),(-75f,40f),(75f,40f)},134,186));
        }

        [Test]
        public void RejectsRepeatedCardsWithoutGeometry()
        {
            Assert.Throws<System.ArgumentException>(() =>
                new CardLayout(new[] { new[] {1,0}, new[] {2,0} }));
            Assert.Throws<System.ArgumentException>(() => new CardLayout(new[] { new[] {1,0,1} }));
        }

        [Test]
        public void RejectsBridge()
        {
            Assert.Throws<System.ArgumentException>(() =>
                BoardAnalyzer.Analyze(new[] {(0f,0f),(150f,0f),(75f,0f)},100,100));
        }
    }
}
