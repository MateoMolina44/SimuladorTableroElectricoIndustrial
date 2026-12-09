using System;
using Tablero.Interaction.Tasks;
using Tablero.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Tutorial: explica cada función oscureciendo suavemente todo menos la zona de la que habla.
    /// El recorte se desliza de un elemento al siguiente.
    /// </summary>
    public sealed class Tutorial : MonoBehaviour
    {
        private struct Page
        {
            public string Title, Text;
            public Func<VisualElement, Rect> Area;
            public bool Store, Centered;
        }

        private VisualElement _root, _shade, _card;
        private Label _title, _text, _count;
        private Button _next;
        private CatalogPanel _catalog;
        private Page[] _pages;
        private int _index;
        private Rect _hole;
        private float _alpha;
        private bool _closing;

        private static Func<VisualElement, Rect> Element(string name) => root =>
        {
            var e = root.Q(name);
            return e != null ? Inflate(root.WorldToLocal(e.worldBound), 8f) : default;
        };

        private static Func<VisualElement, Rect> Tool(int index) => root =>
        {
            var column = root.Q("tool-column");
            return column != null && column.childCount > index ? Inflate(root.WorldToLocal(column[index].worldBound), 4f) : default;
        };

        private static Func<VisualElement, Rect> Screen(float x, float y, float w, float h) => root =>
        {
            var s = root.layout.size;
            return new Rect(s.x * x, s.y * y, s.x * w, s.y * h);
        };

        private static Rect Breaker(VisualElement root)
        {
            var breaker = MainBreaker.Instance;
            var cam = UnityEngine.Camera.main;
            if (breaker == null || cam == null || root.panel == null) return default;
            var b = breaker.Bounds;
            var r = new Rect();
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var sp = cam.WorldToScreenPoint(corner);
                var p = root.WorldToLocal(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(sp.x, UnityEngine.Screen.height - sp.y)));
                if (i == 0) r = new Rect(p, Vector2.zero);
                else r = Rect.MinMaxRect(Mathf.Min(r.xMin, p.x), Mathf.Min(r.yMin, p.y), Mathf.Max(r.xMax, p.x), Mathf.Max(r.yMax, p.y));
            }
            return Inflate(r, 10f);
        }

        private static Rect Inflate(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + by * 2f, r.height + by * 2f);

        public void Init(UIDocument ui, CatalogPanel catalog)
        {
            _root = ui.rootVisualElement;
            _catalog = catalog;
            _pages = new[]
            {
                P("El tablero", "Acá se arma el circuito. Rueda del mouse: zoom. Botón derecho o WASD: moverse. Tecla 0: ver todo.",
                    Screen(0.15f, 0.01f, 0.73f, 0.98f), centered: true),
                P("El seguimiento", "El paso actual con sus mini-pasos: se tachan a medida que los completás. La lamparita te da una ayuda y acerca la cámara.",
                    Element("track")),
                P("El almacén", "Acercá el mouse abajo de todo para abrirlo. Arrastrá una pieza hasta un riel y soltala para encastrarla.",
                    Element("catalog"), true),
                P("Mano (1)", "Mueve las piezas montadas, abre su configuración con un clic, tironea cables y, con el tablero energizado, acciona palancas y pulsadores.", Tool(0)),
                P("Destornillador (2)", "Mantené el clic sobre un tornillo para ajustarlo. Shift + clic afloja. Un borne flojo se calienta.", Tool(1)),
                P("Cable (3)", "Arrastrá desde un borne, llevá el cable por las canaletas y soltalo sobre el otro. La sección y el color salen solos.", Tool(2)),
                P("Multímetro (4)", "Mide tensión entre dos bornes o, con la pinza, la corriente de un cable.", Tool(3)),
                P("Parámetros", "Cambia la carga, el largo del cable, la temperatura y la sección del alimentador, y muestra la coordinación.", Tool(4)),
                P("Térmica general", "Está al costado del tablero: un clic la sube y da tensión. Recién ahí funcionan los pulsadores, la máquina y las protecciones. Para modificar algo, bajala.",
                    Breaker),
                P("¡Listo!", "Escape abre las opciones (ahí podés releer el problema, repetir este tutorial o volver al menú). Ahora seguí los pasos.", _ => default),
            };

            _shade = new VisualElement { name = "tutorial-shade" };   // además frena los clics al juego
            _shade.generateVisualContent += DrawShade;
            _root.Add(_shade);

            _card = new VisualElement { name = "tutorial-card" };
            _count = new Label { name = "tutorial-count" };
            _title = new Label { name = "tutorial-title" };
            _text = new Label { name = "tutorial-text" };
            var buttons = new VisualElement { name = "card-buttons" };
            var skip = new Button(() => _closing = true) { text = "Saltar" };
            skip.AddToClassList("card-button");
            _next = new Button(() => Go(_index + 1)) { text = "Siguiente" };
            _next.AddToClassList("card-button");
            _next.AddToClassList("card-button--primary");
            buttons.Add(skip);
            buttons.Add(_next);
            _card.Add(_count);
            _card.Add(_title);
            _card.Add(_text);
            _card.Add(buttons);
            _root.Add(_card);
            Go(0);
        }

        private static Page P(string title, string text, Func<VisualElement, Rect> area, bool store = false, bool centered = false) =>
            new Page { Title = title, Text = text, Area = area, Store = store, Centered = centered };

        public void Go(int index)
        {
            if (index >= _pages.Length) { _closing = true; return; }
            _index = index;
            var page = _pages[index];
            _count.text = $"{index + 1} / {_pages.Length}";
            _title.text = page.Title;
            _text.text = page.Text;
            _next.text = index == _pages.Length - 1 ? "Empezar" : "Siguiente";
            _catalog.ForceStore = page.Store;
            // Primero se ve el tablero entero; al terminar la guía vuelve a acercar.
            var guide = FindFirstObjectByType<GuidePanel>();
            if (guide != null) guide.HoldFocus = true;
            if (index == 0) FindFirstObjectByType<TableCamera>()?.Overview();
        }

        private void Update()
        {
            if (_shade == null) return;
            float dt = Time.unscaledDeltaTime;
            _alpha = Mathf.MoveTowards(_alpha, _closing ? 0f : 1f, dt * 2.2f);
            if (_closing && _alpha <= 0f)
            {
                _catalog.ForceStore = false;
                var guide = FindFirstObjectByType<GuidePanel>();
                if (guide != null) guide.HoldFocus = false;
                _shade.RemoveFromHierarchy();
                _card.RemoveFromHierarchy();
                Destroy(this);
                return;
            }
            var size = _root.layout.size;
            Rect goal = _pages[_index].Area(_root);
            if (goal.width <= 0f || float.IsNaN(goal.width)) goal = new Rect(size.x * 0.5f, size.y * 0.5f, 0f, 0f);
            if (_hole == default) _hole = goal;
            float k = 1f - Mathf.Exp(-9f * dt);
            _hole = new Rect(Mathf.Lerp(_hole.x, goal.x, k), Mathf.Lerp(_hole.y, goal.y, k),
                Mathf.Lerp(_hole.width, goal.width, k), Mathf.Lerp(_hole.height, goal.height, k));
            _shade.BringToFront();
            _card.BringToFront();
            _shade.MarkDirtyRepaint();
            _card.style.opacity = _alpha;

            // La tarjeta se ubica al lado del recorte sin taparlo.
            const float w = 380f;
            float h = _card.layout.height > 0f ? _card.layout.height : 200f;
            float x, y;
            if (goal.width <= 0f || _pages[_index].Centered) { x = (size.x - w) * 0.5f; y = (size.y - h) * 0.5f; }
            else if (goal.xMax + w + 24f < size.x) { x = goal.xMax + 18f; y = goal.center.y - h * 0.5f; }
            else if (goal.x - w - 24f > 0f) { x = goal.x - w - 18f; y = goal.center.y - h * 0.5f; }
            else { x = (size.x - w) * 0.5f; y = goal.y > h + 24f ? goal.y - h - 18f : goal.yMax + 18f; }
            _card.style.left = Mathf.Clamp(x, 12f, Mathf.Max(12f, size.x - w - 12f));
            _card.style.top = Mathf.Clamp(y, 12f, Mathf.Max(12f, size.y - h - 12f));
        }

        private void DrawShade(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var full = _shade.contentRect;
            // Varias capas con el recorte cada vez más chico: el borde del sombreado queda difuminado.
            for (int layer = 0; layer < 5; layer++)
            {
                var hole = Inflate(_hole, (4 - layer) * 7f);
                p.fillColor = new Color(0f, 0f, 0f, (layer == 0 ? 0.5f : 0.09f) * _alpha);
                p.BeginPath();
                Path(p, full);
                if (_hole.width > 1f) Path(p, hole);
                p.Fill(FillRule.OddEven);
            }
            if (_hole.width <= 1f) return;
            p.strokeColor = new Color(1f, 1f, 1f, 0.9f * _alpha);
            p.lineWidth = 2f;
            p.BeginPath();
            Path(p, _hole);
            p.Stroke();
        }

        private static void Path(Painter2D p, Rect r)
        {
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
        }
    }
}
