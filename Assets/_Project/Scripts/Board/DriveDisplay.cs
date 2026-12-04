using System.Globalization;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>Texto del display del variador: frecuencia, falla o apagado.</summary>
    public sealed class DriveDisplay : MonoBehaviour
    {
        private DinMountable _piece;
        private BoardSimulation _board;
        private TextMesh _text;

        private void Start()
        {
            _piece = GetComponent<DinMountable>();
            _board = FindFirstObjectByType<BoardSimulation>();
            var display = DinMountable.FindDeep(transform, "Display");
            var go = new GameObject("Display Text");
            go.transform.SetParent(transform, false);
            // Frente del aparato = -Z local. El texto mira hacia afuera, centrado en el display.
            Vector3 local = display != null ? transform.InverseTransformPoint(display.position) : Vector3.zero;
            go.transform.localPosition = local + new Vector3(0f, 0f, -0.0015f);
            go.transform.localRotation = Quaternion.identity;
            _text = go.AddComponent<TextMesh>();
            _text.anchor = TextAnchor.MiddleCenter;
            _text.alignment = TextAlignment.Center;
            _text.characterSize = 0.0011f;
            _text.fontSize = 64;
            _text.color = new Color(0.08f, 0.2f, 0.1f);
        }

        private void Update()
        {
            if (_text == null || _board == null || _piece == null) return;
            if (!_board.Energized) { _text.text = ""; return; }
            var rt = _board.Drive(_piece.name);
            _text.text = rt.FaultCode ?? rt.Hz.ToString("0.0", CultureInfo.InvariantCulture);
            _text.color = rt.FaultCode != null ? new Color(0.6f, 0.05f, 0.05f) : new Color(0.05f, 0.18f, 0.08f);
        }
    }
}
