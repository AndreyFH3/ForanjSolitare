using System;
using System.Threading;
using Solitaire.Application;
using Solitaire.Domain;
using Solitaire.Generation;
using Solitaire.Presentation;
using UnityEngine;

namespace Solitaire.Bootstrap
{
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] GameConfig config;
        [SerializeField] bool manualDeal;
        [SerializeField] TableFace[] bank = Array.Empty<TableFace>();
        [SerializeField, HideInInspector] Vector3[] clearedPositions = Array.Empty<Vector3>();
        GameController controller;
        TableView view;
#if UNITY_EDITOR
        BatchLog batchLog;
#endif
        CancellationTokenSource session;

        public DeckArt Deck => config ? config.deck : null;
        public GameModel CurrentModel => controller?.Model;
        public int CurrentSeed { get; private set; }
        public bool ManualDeal => manualDeal;
        public bool UsesProceduralLayout => !manualDeal && config && config.table && config.table.proceduralLayout;
        public bool FixedSeed => config && config.table && config.table.fixedSeed;

        public int ChooseSeed()
        {
            if (!config || !config.table) throw new InvalidOperationException("Assign GameConfig and TableSettings.");
            return FixedSeed ? config.table.seed : Environment.TickCount;
        }

        public int[][] AnalyzeLayout()
            => BoardAnalyzer.Analyze(ReadSceneCenters(), CardView.Width, CardView.Height);

        (float x, float y)[] ReadSceneCenters()
        {
            if (transform.childCount != 40) throw new InvalidOperationException("Expected 40 cards");
            var centers = new (float x, float y)[40];
            for (int i = 0; i < centers.Length; i++)
            {
                var point = transform.GetChild(i).localPosition;
                centers[i] = (point.x, point.y);
            }
            return centers;
        }

        public (Face[] faces, Face[] stock) ReadManualDeal()
        {
            if (bank.Length == 0) throw new InvalidOperationException("Set at least one bank card.");
            var faces = new Face[transform.childCount];
            for (int i = 0; i < faces.Length; i++)
            {
                var card = transform.GetChild(i).GetComponent<TableCard>();
                if (!card) throw new InvalidOperationException($"Card {i} is missing TableCard.");
                faces[i] = ReadFace(card.face, $"Card {i}");
            }
            var stock = new Face[bank.Length];
            for (int i = 0; i < stock.Length; i++) stock[i] = ReadFace(bank[i], $"Bank {i}");
            return (faces, stock);
        }

        static Face ReadFace(TableFace face, string label)
        {
            if ((int)face.rank < 1 || (int)face.rank > 13 || (int)face.suit < 0 || (int)face.suit > 3)
                throw new InvalidOperationException($"{label} needs a valid rank and suit.");
            return face.ToFace();
        }

        void Start()
        {
            if (!UsesProceduralLayout && transform.childCount == 0 && clearedPositions.Length > 0) return;
            int seed = ChooseSeed();
            CurrentSeed = seed;
            var centers = UsesProceduralLayout
                ? TableLayoutGenerator.Generate(seed)
                : ReadSceneCenters();
            var piles = BoardAnalyzer.Analyze(centers, CardView.Width, CardView.Height);
            var authored = manualDeal ? ReadManualDeal() : default;
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            view = new TableView((RectTransform)canvas.transform, centers, config.deck, config.table, config.hudPrefab);
#if UNITY_EDITOR
            if (BatchLog.Enabled) batchLog = new BatchLog(seed);
#endif
            if (manualDeal)
            {
                var faces = new System.Collections.Generic.Dictionary<int, Face>();
                for (int i = 0; i < authored.faces.Length; i++) faces.Add(i, authored.faces[i]);
                controller = new GameController(view, () => new GameModel(piles, faces, authored.stock));
            }
            else controller = new GameController(view, piles, seed);
            session = new CancellationTokenSource();
            view.Selected += Select;
            view.RestartRequested += Restart;
        }

#if UNITY_EDITOR
        void OnApplicationPause(bool paused)
        {
            if (paused) batchLog?.Save();
        }
#endif

        void Update()
        {
#if UNITY_EDITOR
            if (BatchLog.Enabled)
            {
                if (controller != null)
                {
                    batchLog ??= new BatchLog(CurrentSeed);
                    batchLog.Sample();
                }
            }
            else if (batchLog != null)
            {
                batchLog.Dispose();
                batchLog = null;
            }
#endif
            if (Input.touchCount > 0)
            {
                var touch = Input.GetTouch(0);
                if (touch.phase == TouchPhase.Began) Press(touch.position);
            }
            else if (Input.GetMouseButtonDown(0)) Press(Input.mousePosition);
        }

        void Press(Vector2 point) => view?.Press(point);

        async void Select(int? id)
        {
            var token = session.Token;
            try { await controller.PlayAsync(id, token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        }

        void Restart()
        {
            session.Cancel();
            session.Dispose();
            session = new CancellationTokenSource();
            controller.Restart();
        }

        void OnDestroy()
        {
            if (view != null)
            {
                view.Selected -= Select;
                view.RestartRequested -= Restart;
            }
#if UNITY_EDITOR
            batchLog?.Dispose();
#endif
            session?.Cancel();
            session?.Dispose();
        }
    }
}
