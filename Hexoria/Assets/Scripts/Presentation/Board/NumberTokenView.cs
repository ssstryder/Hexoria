using Hexoria.Core.Board;
using TMPro;
using UnityEngine;

namespace Hexoria.Presentation.Board
{
    public sealed class NumberTokenView : MonoBehaviour
    {
        [SerializeField] private TextMeshPro number;
        [SerializeField] private TextMeshPro pips;
        [SerializeField] private Color normalColor = new Color(0.13f, 0.15f, 0.17f);
        [SerializeField] private Color hotColor = new Color(0.64f, 0.20f, 0.10f);

        public string Text => number.text;

        public void Show(int value)
        {
            Color color = DiceOdds.IsHot(value) ? hotColor : normalColor;
            number.SetText("{0}", value);
            number.color = color;
            // Dots repeat the odds without relying on colour.
            pips.text = new string('•', DiceOdds.Pips(value));
            pips.color = color;
        }
    }
}
