using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Solitaire.Tests
{
    public sealed class SceneTests
    {
#if UNITY_EDITOR
        [Test]
        public void DeckHasAllCardParts()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                "Assets/_Project/Configs/DeckArt.asset");
            var deck = new UnityEditor.SerializedObject(asset);
            var symbols = deck.FindProperty("rankSymbols");
            Assert.AreEqual(13, symbols.arraySize);
            for (int i = 0; i < 13; i++)
                Assert.IsInstanceOf<Sprite>(symbols.GetArrayElementAtIndex(i).objectReferenceValue);
            Assert.IsNotNull(deck.FindProperty("back").objectReferenceValue);
            Assert.IsNotNull(deck.FindProperty("cardPrefab").objectReferenceValue);
            foreach (string key in "ace two three four five six seven eight nine ten jack queen king hearts diamonds spades clubs".Split(' '))
                Assert.IsInstanceOf<Sprite>(deck.FindProperty(key).objectReferenceValue, key);
        }
#endif

        [UnityTest]
        public IEnumerator InitialDeal()
        {
            yield return SceneManager.LoadSceneAsync("SampleScene");
            yield return null;
            yield return null;
            var board = GameObject.Find("Solitaire Board");
            var layer = board.transform;
            Assert.AreEqual(44, layer.childCount, "40 cards, Bank, Active, Moving and HUD");
            Assert.IsNull(GameObject.Find("Cards"));
            var back = layer.Find("Bank/Artwork").GetComponent<UnityEngine.UI.Image>().sprite;
            Assert.IsNotNull(back);
            int open = 0;
            for (int i = 0; i < 40; i++)
            {
                var card = layer.Find("Card " + i);
                var art = card.Find("Artwork").GetComponent<UnityEngine.UI.Image>();
                var icon = card.Find("Suit").GetComponent<UnityEngine.UI.Image>();
                var rank = card.Find("Rank").GetComponent<UnityEngine.UI.Image>();
                Assert.IsNotNull(art.sprite);
                Assert.AreEqual(art.sprite != back, rank.enabled);
                Assert.AreEqual(rank.enabled, icon.enabled);
                if (rank.enabled)
                {
                    Assert.IsNotNull(rank.sprite);
                    Assert.IsNotNull(icon.sprite);
                    open++;
                }
            }
            Assert.That(open, Is.InRange(4, 6));
            Assert.AreNotEqual(back, layer.Find("Active/Artwork").GetComponent<UnityEngine.UI.Image>().sprite);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, layer.GetComponent<Canvas>().renderMode);
            Assert.IsNull(layer.GetComponent<UnityEngine.UI.GraphicRaycaster>());
            var hud = layer.Find("TableHUD");
            Assert.IsNotNull(hud.GetComponent<Canvas>());
            var stock = hud.Find("BankCount").GetComponent<UnityEngine.UI.Text>();
            Assert.IsNotNull(stock.font);
            string before = stock.text;
            board.SendMessage("Press", (Vector2)layer.Find("Bank").position);
            yield return null;
            Assert.AreNotEqual(before, stock.text);
            board.SendMessage("Press", (Vector2)hud.Find("Restart").position);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(before, stock.text);
            Assert.IsFalse(layer.Find("Moving").gameObject.activeSelf);

            var result = hud.Find("Result");
            var title = result.Find("Window/Title").GetComponent<UnityEngine.UI.Text>();
            Assert.IsFalse(result.gameObject.activeSelf);
            foreach (bool won in new[] { true, false })
            {
                hud.SendMessage("ShowResult", won);
                Assert.IsTrue(result.gameObject.activeSelf);
                Assert.AreEqual(won ? "Победа!" : "Нет ходов", title.text);
                board.SendMessage("Press", (Vector2)layer.Find("Bank").position);
                Assert.AreEqual(before, stock.text);
                board.SendMessage("Press", (Vector2)result.Find("Window/Again").position);
                Assert.IsFalse(result.gameObject.activeSelf);
            }
        }
    }
}
