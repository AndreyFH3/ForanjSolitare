using UnityEngine;
using UnityEngine.UI;

namespace Solitaire.Presentation
{
    public sealed class TableHud : MonoBehaviour
    {
        [SerializeField] Text count;
        [SerializeField] Text current;
        [SerializeField] RectTransform restart;
        [SerializeField] GameObject dialog;
        [SerializeField] Text title;
        [SerializeField] string stockPrefix = "Банк · ";
        [SerializeField] string winTitle = "Победа!";
        [SerializeField] string lossTitle = "Нет ходов";
        [SerializeField] RectTransform again;

        public bool IsModal => dialog.activeSelf;
        public RectTransform RestartTarget => IsModal ? again : restart;

        public void SetStock(int size) => count.text = stockPrefix + size;
        public void HideResult() => SetModal(false);

        void SetModal(bool visible)
        {
            count.gameObject.SetActive(!visible);
            current.gameObject.SetActive(!visible);
            restart.gameObject.SetActive(!visible);
            dialog.SetActive(visible);
        }

        public void ShowResult(bool won)
        {
            title.text = won ? winTitle : lossTitle;
            SetModal(true);
        }
    }
}
