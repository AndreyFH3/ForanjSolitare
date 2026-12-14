using System;
using Solitaire.Bootstrap;
using Solitaire.Domain;
using Solitaire.Generation;
using Solitaire.Presentation;
using UnityEditor;
using UnityEngine;

namespace Solitaire.Editor
{
    [CustomEditor(typeof(GameBootstrap))]
    public sealed class TableInspector : UnityEditor.Editor
    {
        string message;
        MessageType severity;
        bool diagnostics;

        public override bool RequiresConstantRepaint() => EditorApplication.isPlaying;

        public override void OnInspectorGUI()
        {
            var board = (GameBootstrap)target;
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (DrawDefaultInspector()) message = null;
                if (!EditorApplication.isPlaying)
                {
                    if (board.ManualDeal)
                        EditorGUILayout.HelpBox("Manual Deal uses saved cards and positions. Turn it off to use Procedural Layout and Seed at startup.", MessageType.Info);
                    else
                    {
                        string layout = board.UsesProceduralLayout ? "Procedural layout" : "Scene positions";
                        string seedMode = board.FixedSeed ? $"Fixed seed {board.ChooseSeed()}" : "Random seed on Generate and Play";
                        EditorGUILayout.HelpBox($"{layout} · {seedMode}. Enable Manual Deal to play the saved preview.", MessageType.Info);
                    }
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Clear")) Run(() => Clear(board));
                    if (GUILayout.Button("Generate")) Run(() => Generate(board));
                    if (GUILayout.Button("Check")) Run(() => Check(board));
                }
            }

            if (message != null) EditorGUILayout.HelpBox(message, severity);
            diagnostics = EditorGUILayout.Foldout(diagnostics, "Table diagnostics", true);
            if (diagnostics) DrawDiagnostics(board);
        }

        void Run(Action operation)
        {
            message = null;
            try { operation(); }
            catch (Exception error) when (error is InvalidOperationException || error is ArgumentException)
            {
                message = error.Message;
                severity = MessageType.Error;
            }
        }

        static void Clear(GameBootstrap board)
        {
            var cards = new Transform[board.transform.childCount];
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i] = board.transform.GetChild(i);
                if (!cards[i].GetComponent<TableCard>())
                    throw new InvalidOperationException($"Child {i} is missing TableCard.");
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            const string action = "Clear table";
            Undo.SetCurrentGroupName(action);
            var settings = new SerializedObject(board);
            settings.FindProperty("bank").arraySize = 0;
            if (cards.Length > 0)
            {
                var positions = settings.FindProperty("clearedPositions");
                positions.arraySize = cards.Length;
                for (int i = 0; i < cards.Length; i++)
                    positions.GetArrayElementAtIndex(i).vector3Value = cards[i].localPosition;
            }
            settings.ApplyModifiedProperties();
            for (int i = cards.Length - 1; i >= 0; i--)
                Undo.DestroyObjectImmediate(cards[i].gameObject);
            Undo.CollapseUndoOperations(group);
        }

        void Generate(GameBootstrap board)
        {
            if (!board.Deck || !board.Deck.cardPrefab || !board.Deck.cardPrefab.GetComponent<TableCard>())
                throw new InvalidOperationException("Assign a Card prefab with TableCard in DeckArt.");
            int seed = board.ChooseSeed();
            bool create = board.transform.childCount == 0;
            if (!create && !board.UsesProceduralLayout)
            {
                WriteDeal(board, LevelGenerator.Generate(board.AnalyzeLayout(), seed));
                return;
            }

            var settings = new SerializedObject(board);
            var saved = settings.FindProperty("clearedPositions");
            if (!board.UsesProceduralLayout && saved.arraySize != 40)
                throw new InvalidOperationException("Generate needs 40 saved card positions.");

            var positions = new Vector3[TableLayoutGenerator.CardCount];
            var centers = board.UsesProceduralLayout
                ? TableLayoutGenerator.Generate(seed)
                : new (float x, float y)[positions.Length];
            if (!create && board.transform.childCount != positions.Length)
                throw new InvalidOperationException("Expected 40 cards. Clear the table before generating.");
            for (int i = 0; i < positions.Length; i++)
            {
                if (!create && !board.transform.GetChild(i).GetComponent<TableCard>())
                    throw new InvalidOperationException($"Card {i} is missing TableCard.");
                if (board.UsesProceduralLayout)
                    positions[i] = new Vector3(centers[i].x, centers[i].y);
                else
                {
                    positions[i] = saved.GetArrayElementAtIndex(i).vector3Value;
                    centers[i] = (positions[i].x, positions[i].y);
                }
            }
            var piles = BoardAnalyzer.Analyze(centers, CardView.Width, CardView.Height);
            var deal = LevelGenerator.Generate(piles, seed);

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            const string action = "Generate deal";
            Undo.SetCurrentGroupName(action);
            for (int i = 0; i < positions.Length; i++)
            {
                if (!create)
                {
                    var marker = board.transform.GetChild(i);
                    Undo.RecordObject(marker, action);
                    marker.localPosition = positions[i];
                    PrefabUtility.RecordPrefabInstancePropertyModifications(marker);
                    continue;
                }
                var card = (GameObject)PrefabUtility.InstantiatePrefab(board.Deck.cardPrefab.gameObject, board.transform);
                card.name = $"Card {i}";
                card.transform.localPosition = positions[i];
                PrefabUtility.RecordPrefabInstancePropertyModifications(card);
                PrefabUtility.RecordPrefabInstancePropertyModifications(card.transform);
                Undo.RegisterCreatedObjectUndo(card, action);
            }
            WriteDeal(board, deal);
            Undo.CollapseUndoOperations(group);
            message = $"Preview seed {seed} · {piles.Length} piles";
            severity = MessageType.Info;
        }

        static void WriteDeal(GameBootstrap board, System.Collections.Generic.IReadOnlyList<Combination> deal)
        {
            var cards = new TableCard[board.transform.childCount];
            var objects = new UnityEngine.Object[cards.Length + 1];
            objects[0] = board;
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i] = board.transform.GetChild(i).GetComponent<TableCard>();
                if (!cards[i]) throw new InvalidOperationException($"Card {i} is missing TableCard.");
                objects[i + 1] = cards[i];
            }

            var faces = new TableFace[cards.Length];
            var bank = new TableFace[deal.Count];
            for (int i = 0; i < bank.Length; i++)
            {
                var group = deal[i];
                bank[i] = new TableFace(group.BankRank, group.BankSuit);
                foreach (var step in group.Steps)
                    faces[step.CardId] = new TableFace(step.Rank, step.Suit);
            }

            Undo.RecordObjects(objects, "Generate deal");
            var settings = new SerializedObject(board);
            var stock = settings.FindProperty("bank");
            stock.arraySize = bank.Length;
            for (int i = 0; i < bank.Length; i++)
            {
                var item = stock.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("rank").enumValueIndex = (int)bank[i].rank;
                item.FindPropertyRelative("suit").enumValueIndex = (int)bank[i].suit;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].face = faces[i];
                PrefabUtility.RecordPrefabInstancePropertyModifications(cards[i]);
            }
        }

        void Check(GameBootstrap board)
        {
            if (board.transform.childCount == 0)
                throw new InvalidOperationException("The table is empty. Generate a deal before checking.");
            var piles = board.AnalyzeLayout();
            var (faces, bank) = board.ReadManualDeal();
            var result = ManualDealSolver.Check(piles, faces, bank);
            (message, severity) = result switch
            {
                DealCheck.Solvable => ("The saved deal can be cleared.", MessageType.Info),
                DealCheck.Unsolvable => ("The saved deal cannot be cleared.", MessageType.Error),
                _ => ("Search limit reached. Solvability is unknown.", MessageType.Warning)
            };
        }

        static void DrawDiagnostics(GameBootstrap board)
        {
            var model = board.CurrentModel;
            if (model != null)
            {
                EditorGUILayout.LabelField("Seed", board.CurrentSeed.ToString());
                EditorGUILayout.LabelField("Result", model.Result.ToString());
                EditorGUILayout.LabelField("Active / stock", $"{Format(model.Current)} / {model.Stock}");
                for (int id = 0; id < 40; id++)
                {
                    var card = model[id];
                    string state = card.Removed ? "Removed" : model.Exposed(id)
                        ? (model.Current.Accepts(card.Face) ? "Playable" : "Exposed") : "Covered";
                    EditorGUILayout.LabelField($"Card {id}", $"{Format(card.Face)} · Above {string.Join(",", card.Blockers)} · Below {Link(card.Below)} · {state}");
                }
                return;
            }

            if (board.transform.childCount == 0)
            {
                EditorGUILayout.LabelField("The table is empty.");
                return;
            }

            try
            {
                var piles = board.AnalyzeLayout();
                EditorGUILayout.LabelField("Card IDs, top to bottom", EditorStyles.boldLabel);
                foreach (var pile in piles) EditorGUILayout.LabelField(string.Join(" → ", pile));
            }
            catch (ArgumentException error) { EditorGUILayout.HelpBox(error.Message, MessageType.Error); }
            catch (InvalidOperationException error) { EditorGUILayout.HelpBox(error.Message, MessageType.Error); }
        }

        static string Format(Face face) => new TableFace(face.Rank, face.Suit).ToString();
        static string Link(int? id) => id?.ToString() ?? "—";
    }

    [CustomEditor(typeof(TableCard))]
    public sealed class TableCardInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var card = (TableCard)target;
            EditorGUILayout.LabelField("Card ID", card.transform.GetSiblingIndex().ToString());
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                DrawDefaultInspector();

            if (!EditorApplication.isPlayingOrWillChangePlaymode && card.face.rank == TableFace.Rank.Unassigned)
                EditorGUILayout.HelpBox("Preview only: Ace of the selected suit. Set Rank for a manual deal.", MessageType.Info);
        }
    }
}
