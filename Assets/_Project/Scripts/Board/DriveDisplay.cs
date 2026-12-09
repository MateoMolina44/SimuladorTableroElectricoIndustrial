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
            go.transform.localPosition = local + new Vector3(0f, 0f, -0.003f);
            go.transform.localRotation = Quaternion.identity;
            _text = go.AddComponent<TextMesh>();
            // Fuente y material explícitos: sin ellos el texto no se dibuja en el ejecutable.
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _text.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            _text.fontStyle = FontStyle.Bold;
            _text.anchor = TextAnchor.MiddleCenter;
            _text.alignment = TextAlignment.Center;
            _text.characterSize = 0.0011f;
            _text.fontSize = 64;
            _text.color = new Color(1f, 0.35f, 0.3f);
        }

        private void Update()
        {
            if (_text == null || _board == null || _piece == null) return;
            if (!_board.Energized) { _text.text = ""; return; }
            var rt = _board.Drive(_piece.name);
            _text.text = rt.FaultCode ?? rt.Hz.ToString("0.0", CultureInfo.InvariantCulture);
            // La pantalla del variador es oscura: dígitos encendidos.
            _text.color = rt.FaultCode != null ? new Color(1f, 0.8f, 0.2f) : new Color(1f, 0.35f, 0.3f);
        }
    }
}
