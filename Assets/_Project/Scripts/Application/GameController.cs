using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Solitaire.Domain;
using Solitaire.Generation;

namespace Solitaire.Application
{
    public interface IGameView
    {
        void Show(GameModel model);
        Task MoveAsync(int? id, GameModel model, CancellationToken token);
        void Finish(Outcome result);
    }

    public sealed class GameController
    {
        readonly IGameView view;
        readonly System.Func<GameModel> createModel;
        GameModel model;
        public GameModel Model => model;
        bool busy;

        public GameController(IGameView view, int[][] piles, int seed)
            : this(view, piles, LevelGenerator.Generate(piles, seed))
        {
        }

        GameController(IGameView view, int[][] piles, IReadOnlyList<Combination> deal)
            : this(view, () => CreateModel(piles, deal))
        {
        }

        public GameController(IGameView view, System.Func<GameModel> createModel)
        {
            this.view = view;
            this.createModel = createModel;
            Restart();
        }

        public static GameModel CreateModel(int[][] piles, IReadOnlyList<Combination> deal)
        {
            var faces = new Dictionary<int, Face>();
            var bank = new List<Face>();
            foreach (var group in deal)
            {
                bank.Add(new Face(group.BankRank, group.BankSuit));
                foreach (var step in group.Steps)
                    faces.Add(step.CardId, new Face(step.Rank, step.Suit));
            }
            return new GameModel(piles, faces, bank);
        }

        public void Restart()
        {
            model = createModel();
            busy = false;
            view.Show(model);
            if (model.Result != Outcome.Playing) view.Finish(model.Result);
        }

        public async Task PlayAsync(int? id, CancellationToken token)
        {
            if (token.IsCancellationRequested || busy || !model.TryPlay(id)) return;
            busy = true;
            try
            {
                await view.MoveAsync(id, model, token);
                token.ThrowIfCancellationRequested();
                if (model.Result != Outcome.Playing) view.Finish(model.Result);
            }
            finally
            {
                if (!token.IsCancellationRequested) busy = false;
            }
        }
    }
}
