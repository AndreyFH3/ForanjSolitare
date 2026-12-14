using System;
using System.Threading;
using System.Threading.Tasks;
using DG.Tweening;
using Solitaire.Application;
using Solitaire.Domain;
using UnityEngine;

namespace Solitaire.Presentation
{
    public sealed class TableView : IGameView
    {
        readonly TableHud hud;
        readonly CardView[] cards;
        readonly CardView bank, active, moving;
        readonly TableSettings settings;
        public event Action<int?> Selected;
        public event Action RestartRequested;

        public TableView(RectTransform canvas, (float x, float y)[] centers, DeckArt art,
            TableSettings settings, TableHud hudPrefab)
        {
            this.settings = settings;
            cards = new CardView[centers.Length];
            // Clear leaves an empty board. Procedural games can still start from it.
            int existing = canvas.childCount;
            if (existing != 0 && existing != cards.Length)
                throw new InvalidOperationException("Expected a complete or empty board.");
            for (int i = 0; i < cards.Length; i++)
            {
                CardView card = null;
                if (existing != 0 && !canvas.GetChild(i).TryGetComponent(out card))
                    throw new InvalidOperationException($"Card {i} is missing CardView.");
                cards[i] = CreateCard("Card " + i, new Vector2(centers[i].x, centers[i].y), card);
            }

            bank = CreateCard("Bank", settings.bankPosition);
            bank.Paint(null);
            active = CreateCard("Active", settings.activePosition);
            moving = CreateCard("Moving", Vector2.zero);
            hud = UnityEngine.Object.Instantiate(hudPrefab, canvas, false);
            hud.name = "TableHUD";

            CardView CreateCard(string name, Vector2 position, CardView view = null)
            {
                if (!view) view = UnityEngine.Object.Instantiate(art.cardPrefab, canvas, false);
                view.name = name;
                view.Initialize(art);
                view.Rect.anchoredPosition = position;
                return view;
            }
        }

        // Screen Space Overlay uses screen pixels as world coordinates.
        public void Press(Vector2 screenPoint)
        {
            bool Hit(RectTransform rect) => rect.gameObject.activeInHierarchy &&
                rect.rect.Contains((Vector2)rect.InverseTransformPoint(screenPoint));

            if (Hit(hud.RestartTarget))
            {
                RestartRequested?.Invoke();
                return;
            }
            if (hud.IsModal) return;
            if (Hit(bank.Rect))
            {
                Selected?.Invoke(null);
                return;
            }

            // Only the frontmost card receives the press, including illegal moves.
            for (int i = cards.Length - 1; i >= 0; i--)
            {
                if (!Hit(cards[i].Rect)) continue;
                Selected?.Invoke(i);
                return;
            }
        }

        void Stock(int size)
        {
            bank.gameObject.SetActive(size > 0);
            hud.SetStock(size);
        }

        public void Show(GameModel model)
        {
            hud.HideResult();
            moving.gameObject.SetActive(false);
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].transform.localScale = Vector3.one;
                cards[i].gameObject.SetActive(true);
                cards[i].Paint(model.Exposed(i) ? model[i].Face : (Face?)null);
            }
            active.Paint(model.Current);
            Stock(model.Stock);
        }

        public void Finish(Outcome result)
        {
            hud.ShowResult(result == Outcome.Won);
        }

        static Tween Flip(CardView view, Face face, float seconds)
        {
            bool painted = false;
            return DOTween.To(() => 0f, t =>
            {
                if (!painted && t >= 0.5f) { view.Paint(face); painted = true; }
                view.transform.localScale = new Vector3(Mathf.Abs(1 - 2 * t), 1, 1);
            }, 1, seconds).SetEase(Ease.Linear);
        }

        public async Task MoveAsync(int? id, GameModel model, CancellationToken token)
        {
            var source = id.HasValue ? cards[id.Value] : bank;
            moving.transform.localScale = Vector3.one;
            moving.gameObject.SetActive(true);
            moving.Rect.anchoredPosition = source.Rect.anchoredPosition;
            moving.Paint(id.HasValue ? model.Current : (Face?)null);
            var sequence = DOTween.Sequence();
            sequence.Append(moving.Rect.DOAnchorPos(active.Rect.anchoredPosition, settings.travelSeconds));
            if (id.HasValue)
            {
                cards[id.Value].gameObject.SetActive(false);
                int? below = model[id.Value].Below;
                if (below.HasValue && model.Exposed(below.Value))
                    sequence.Join(Flip(cards[below.Value], model[below.Value].Face, settings.flipSeconds));
            }
            else
            {
                Stock(model.Stock);
                sequence.Join(Flip(moving, model.Current, settings.flipSeconds));
            }
            var done = new TaskCompletionSource<bool>();
            sequence.OnComplete(() => done.TrySetResult(true));
            sequence.OnKill(() => done.TrySetCanceled());
            using (token.Register(() => sequence.Kill()))
                await done.Task;
            token.ThrowIfCancellationRequested();
            active.Paint(model.Current);
            moving.gameObject.SetActive(false);
        }
    }
}
