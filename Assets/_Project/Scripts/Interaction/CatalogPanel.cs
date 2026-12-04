using Tablero.Board;
using Tablero.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Panel lateral (UI Toolkit) con el catálogo de piezas y la barra de herramientas.
    /// Visible solo con la cámara enfocada en el tablero.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class CatalogPanel : MonoBehaviour
    {
        [SerializeField] private ComponentFactory _factory;
        [SerializeField] private PlacementController _placement;
        [SerializeField] private ToolSelector _tools;
        [SerializeField] private StyleSheet _styleSheet;

        private UIDocument _document;
        private VisualElement _catalog;
        private VisualElement _toolbar;
        private Label _hint;
        private Label _focusPrompt;

        private void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            var root = _document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            if (_styleSheet != null) root.styleSheets.Add(_styleSheet);
            root.AddToClassList("tb-root");

            _catalog = new VisualElement { name = "catalog" };
            _catalog.AddToClassList("tb-panel");
            _catalog.Add(new Label("Catálogo") { name = "catalog-title" });
            var list = new ScrollView();
            foreach (var def in _factory.Catalog)
            {
                var item = new Button(() => _placement.BeginCarry(def)) { tooltip = def.Description };
                item.AddToClassList("tb-item");
                var swatch = new VisualElement();
                swatch.AddToClassList("tb-swatch");
                swatch.style.backgroundColor = def.AccentColor;
                item.Add(swatch);
                var texts = new VisualElement();
                texts.Add(new Label(def.DisplayName) { name = "item-name" });
                texts.Add(new Label($"{def.WidthM * 1000f:0.#} mm · ${def.Price:0}") { name = "item-meta" });
                item.Add(texts);
                list.Add(item);
            }
            _catalog.Add(list);
            root.Add(_catalog);

            _toolbar = new VisualElement { name = "toolbar" };
            _toolbar.AddToClassList("tb-panel");
            AddToolButton("1  Mano", ToolKind.Hand);
            AddToolButton("2  Destornillador", ToolKind.Screwdriver);
            AddToolButton("3  Cable", ToolKind.Wire);
            root.Add(_toolbar);

            _hint = new Label { name = "hint" };
            _hint.AddToClassList("tb-hint");
            root.Add(_hint);

            _focusPrompt = new Label("E  Enfocar tablero") { name = "focus-prompt" };
            _focusPrompt.AddToClassList("tb-hint");
            root.Add(_focusPrompt);

            _tools.ToolChanged += OnToolChanged;
            OnToolChanged(_tools.Current);
        }

        private void OnDisable()
        {
            if (_tools != null) _tools.ToolChanged -= OnToolChanged;
        }

        private void Update()
        {
            var cam = _tools.CameraController;
            bool board = _tools.InBoardView;
            Show(_toolbar, board);
            Show(_catalog, board && _tools.Current == ToolKind.Hand);
            Show(_hint, board);
            Show(_focusPrompt, cam.Mode == CameraMode.FirstPerson && cam.Hovered != null);
        }

        private void AddToolButton(string text, ToolKind tool)
        {
            var b = new Button(() => _tools.Select(tool)) { text = text, userData = tool };
            b.AddToClassList("tb-tool");
            _toolbar.Add(b);
        }

        private void OnToolChanged(ToolKind tool)
        {
            foreach (var child in _toolbar.Children())
            {
                child.EnableInClassList("tb-tool--active", child.userData is ToolKind t && t == tool);
            }
            _hint.text = tool switch
            {
                ToolKind.Hand => "Clic en el catálogo y clic en un riel para encastrar · Arrastrá piezas montadas · Supr elimina · Clic der. orbita · Esc sale",
                ToolKind.Screwdriver => "Mantené clic sobre un tornillo para ajustar el torque",
                _ => "Clic en un borne y luego en otro para tender un cable",
            };
        }

        private static void Show(VisualElement e, bool visible) =>
            e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
