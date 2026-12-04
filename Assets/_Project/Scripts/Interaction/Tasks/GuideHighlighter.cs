using System.Collections.Generic;
using System.Linq;
using Tablero.Board;
using UnityEngine;

namespace Tablero.Interaction.Tasks
{
    /// <summary>
    /// Señala en la escena lo que pide el paso actual: anillos que laten sobre los bornes, línea punteada del
    /// cable a hacer, recuadro de la pieza a configurar y lugar fantasma en el riel con línea punteada desde la
    /// pieza que se lleva en la mano.
    /// </summary>
    public sealed class GuideHighlighter : MonoBehaviour
    {
        private static readonly Color Ring = new Color(1f, 0.82f, 0.15f);
        private static readonly Color Path = new Color(0.3f, 0.85f, 1f);
        private static readonly Color Slot = new Color(0.35f, 1f, 0.45f);

        [SerializeField] private TaskRunner _runner;
        [SerializeField] private PlacementController _placement;

        private Material _dashed;
        private Material _solid;
        private readonly List<LineRenderer> _rings = new List<LineRenderer>();
        private LineRenderer _wireLine;
        private LineRenderer _carryLine;
        private LineRenderer _box;

        private void Awake()
        {
            var tex = new Texture2D(8, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            for (int x = 0; x < 8; x++) tex.SetPixel(x, 0, x < 5 ? Color.white : new Color(1, 1, 1, 0));
            tex.Apply();
            var shader = Shader.Find("Sprites/Default");
            _dashed = new Material(shader) { mainTexture = tex, renderQueue = 3100 };
            _solid = new Material(shader) { renderQueue = 3100 };

            _wireLine = NewLine("Guide Wire", _dashed, 0.0025f);
            _wireLine.textureMode = LineTextureMode.Tile;
            _wireLine.textureScale = new Vector2(60f, 1f);
            _carryLine = NewLine("Guide Carry", _dashed, 0.003f);
            _carryLine.textureMode = LineTextureMode.Tile;
            _carryLine.textureScale = new Vector2(50f, 1f);
            _box = NewLine("Guide Box", _solid, 0.002f);
            _box.loop = true;
        }

        private LineRenderer NewLine(string name, Material mat, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.widthMultiplier = width;
            lr.useWorldSpace = true;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        private void LateUpdate()
        {
            var t = _runner != null ? _runner.CurrentTarget : null;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);

            // Anillos sobre bornes
            int n = t?.Terminals.Count ?? 0;
            while (_rings.Count < n)
            {
                var r = NewLine("Guide Ring", _solid, 0.0016f);
                r.loop = true;
                r.positionCount = 24;
                _rings.Add(r);
            }
            for (int i = 0; i < _rings.Count; i++)
            {
                bool on = i < n && t.Terminals[i] != null;
                _rings[i].enabled = on;
                if (!on) continue;
                var term = t.Terminals[i].transform;
                Vector3 normal = Normal(t.Terminals[i].Owner);
                DrawCircle(_rings[i], term.position + normal * 0.003f, normal, 0.0065f + 0.002f * pulse);
                var c = Ring;
                c.a = 0.6f + 0.4f * pulse;
                _rings[i].startColor = _rings[i].endColor = c;
            }

            // Cable a hacer
            bool wire = t != null && t.WireFrom != null && t.WireTo != null;
            _wireLine.enabled = wire;
            if (wire) DrawArc(_wireLine, t.WireFrom, t.WireTo, Path);

            // Pieza a configurar
            bool box = t != null && t.Piece != null && t.Piece.Definition != null;
            if (box)
            {
                var p = t.Piece;
                DrawRect(_box, p.transform.position - p.transform.forward * (p.Definition.DepthM * 0.5f + 0.004f),
                    p.transform.right, p.transform.up, p.Definition.WidthM + 0.008f, p.Definition.HeightM + 0.008f);
                var c = Ring;
                c.a = 0.5f + 0.5f * pulse;
                _box.startColor = _box.endColor = c;
            }

            // Lugar en el riel para la pieza a colocar
            bool slot = t != null && t.PlaceRail != null && t.PlaceId != null;
            if (slot && !box)
            {
                var def = _runner.Context.Factory.Catalog.FirstOrDefault(d => d.Id == t.PlaceId);
                if (def != null)
                {
                    Pose pose = t.PlaceRail.PoseFor(t.PlaceCenter, def.DepthM);
                    var rot = pose.rotation;
                    Vector3 front = pose.position + rot * Vector3.back * (def.DepthM * 0.5f + 0.002f);
                    DrawRect(_box, front, rot * Vector3.right, rot * Vector3.up, def.WidthM, def.HeightM);
                    var c = Slot;
                    c.a = 0.45f + 0.45f * pulse;
                    _box.startColor = _box.endColor = c;
                    box = true;

                    var carried = _placement != null ? _placement.Carried : null;
                    bool line = carried != null && carried.Definition == def
                                && Vector3.Distance(carried.transform.position, pose.position) > 0.01f;
                    _carryLine.enabled = line;
                    if (line)
                    {
                        _carryLine.positionCount = 2;
                        _carryLine.SetPosition(0, carried.transform.position);
                        _carryLine.SetPosition(1, front);
                        _carryLine.startColor = _carryLine.endColor = Slot;
                    }
                }
            }
            else
            {
                _carryLine.enabled = false;
            }
            _box.enabled = box;
        }

        private static Vector3 Normal(DinMountable owner) =>
            owner != null ? -owner.transform.forward : Vector3.up;

        private static void DrawCircle(LineRenderer lr, Vector3 center, Vector3 normal, float radius)
        {
            Vector3 u = Vector3.Cross(normal, Vector3.up);
            if (u.sqrMagnitude < 1e-4f) u = Vector3.Cross(normal, Vector3.right);
            u.Normalize();
            Vector3 v = Vector3.Cross(normal, u);
            for (int i = 0; i < lr.positionCount; i++)
            {
                float a = i * Mathf.PI * 2f / lr.positionCount;
                lr.SetPosition(i, center + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius);
            }
        }

        private static void DrawRect(LineRenderer lr, Vector3 center, Vector3 right, Vector3 up, float w, float h)
        {
            lr.positionCount = 4;
            Vector3 x = right * (w * 0.5f), y = up * (h * 0.5f);
            lr.SetPosition(0, center - x - y);
            lr.SetPosition(1, center + x - y);
            lr.SetPosition(2, center + x + y);
            lr.SetPosition(3, center - x + y);
        }

        private static void DrawArc(LineRenderer lr, Terminal a, Terminal b, Color color)
        {
            const int segments = 24;
            lr.positionCount = segments + 1;
            Vector3 p0 = a.transform.position, p1 = b.transform.position;
            Vector3 n = (Normal(a.Owner) + Normal(b.Owner)).normalized;
            float lift = Mathf.Clamp(Vector3.Distance(p0, p1) * 0.25f, 0.01f, 0.06f);
            for (int i = 0; i <= segments; i++)
            {
                float s = i / (float)segments;
                lr.SetPosition(i, Vector3.Lerp(p0, p1, s) + n * (0.004f + lift * 4f * s * (1f - s)));
            }
            lr.startColor = lr.endColor = color;
        }
    }
}
