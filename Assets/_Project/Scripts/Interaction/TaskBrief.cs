using System;
using System.Collections.Generic;
using System.Linq;
using Tablero.Board;
using Tablero.Interaction.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Brief de una actividad: título, y tarjetas navegables (la situación, los datos, tu trabajo y, al final, los
    /// elementos 3D que se van a usar). La tarjeta activa es grande; las demás quedan como solapas a la derecha.
    /// Abajo: flecha para volver y botón de empezar.
    /// </summary>
    public static class TaskBrief
    {
        private static readonly string[] Names = { "La situación", "Los datos", "Tu trabajo" };

        public static VisualElement Build(TaskDefinition task, CatalogPreviews previews, Action back, Action start, string startText = "Empezar")
        {
            var root = new VisualElement { name = "brief" };
            root.AddToClassList("tb-panel");
            root.Add(new Label(task.Title) { name = "brief-title" });

            // Primer párrafo: la situación. Último: tu trabajo. Lo del medio (uno o varios): los datos.
            var paragraphs = task.Problem.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
            var texts = new List<(string name, string text)> { (Names[0], paragraphs[0]) };
            if (paragraphs.Length > 2) texts.Add((Names[1], string.Join("\n\n", paragraphs.Skip(1).Take(paragraphs.Length - 2))));
            if (paragraphs.Length > 1) texts.Add((Names[2], paragraphs[paragraphs.Length - 1]));
            var cards = new List<(string name, Func<VisualElement> content)>();
            foreach (var (name, text) in texts) cards.Add((name, () => Text(text)));
            var factory = UnityEngine.Object.FindFirstObjectByType<ComponentFactory>();
            if (factory != null && task.Parts.Count > 0) cards.Add(("Vas a usar", () => Parts(task, factory, previews)));

            var stage = new VisualElement { name = "brief-stage" };
            root.Add(stage);
            int current = 0;
            void Show(int index)
            {
                current = index;
                stage.Clear();
                var main = new VisualElement { name = "brief-card" };
                main.Add(new Label(cards[index].name) { name = "brief-subtitle" });
                var body = cards[index].content();
                body.AddToClassList("brief-body");
                main.Add(body);
                stage.Add(main);
                var tabs = new VisualElement { name = "brief-tabs" };
                for (int k = 0; k < cards.Count; k++)
                {
                    if (k == index) continue;
                    int target = k;
                    var tab = new Button(() => Show(target));
                    tab.AddToClassList("brief-tab");
                    tab.Add(new Label(cards[k].name) { name = "brief-tab-label", pickingMode = PickingMode.Ignore });
                    tabs.Add(tab);
                }
                stage.Add(tabs);
                // Aparece con un fundido corto.
                main.style.opacity = 0f;
                main.schedule.Execute(() => main.style.opacity = 1f);
            }
            Show(0);

            var bottom = new VisualElement { name = "brief-bottom" };
            var arrow = new Button(back) { name = "brief-back" };
            arrow.Add(new IconElement(HudIcon.Back));
            bottom.Add(arrow);
            if (start != null)
            {
                var go = new Button(start) { text = startText, name = "brief-start" };
                bottom.Add(go);
            }
            root.Add(bottom);
            return root;
        }

        private static VisualElement Text(string text)
        {
            var box = new VisualElement { name = "brief-text-box" };
            box.Add(new Label(text) { name = "brief-text" });
            return box;
        }

        private static VisualElement Parts(TaskDefinition task, ComponentFactory factory, CatalogPreviews previews)
        {
            var grid = new VisualElement { name = "brief-parts" };
            foreach (var group in task.Parts.GroupBy(p => p.id))
            {
                var def = factory.Catalog.FirstOrDefault(d => d.Id == group.Key);
                if (def == null) continue;
                var tile = new VisualElement();
                tile.AddToClassList("brief-part");
                var picture = new VisualElement { pickingMode = PickingMode.Ignore };
                picture.AddToClassList("brief-picture");
                var texture = previews != null ? previews.Get(def) : null;
                if (texture != null) picture.style.backgroundImage = Background.FromRenderTexture(texture);
                tile.Add(picture);
                tile.Add(new Label($"{group.Sum(p => p.count)} × {def.DisplayName}") { name = "brief-part-name", pickingMode = PickingMode.Ignore });
                string id = def.Id;
                if (previews != null)
                {
                    tile.RegisterCallback<PointerEnterEvent>(_ => previews.Hover(id));
                    tile.RegisterCallback<PointerLeaveEvent>(_ => previews.Hover(null));
                    tile.RegisterCallback<PointerMoveEvent>(e =>
                    {
                        var size = tile.layout.size;
                        previews.Look(new Vector2(e.localPosition.x / size.x, e.localPosition.y / size.y) * 2f - Vector2.one, e.deltaPosition);
                    });
                }
                grid.Add(tile);
            }
            return grid;
        }
    }
}
