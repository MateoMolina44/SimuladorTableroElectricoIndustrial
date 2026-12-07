using System.Linq;
using Tablero.Board;
using Tablero.Interaction.Tasks;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>Presentación compacta de una tarea: situación en tarjetas, piezas con su modelo y conceptos.</summary>
    public static class TaskCard
    {
        private static readonly string[] Headings = { "LA SITUACIÓN", "LOS DATOS", "TU TRABAJO" };

        public static ScrollView Build(TaskDefinition task, CatalogPreviews previews)
        {
            var card = new ScrollView(ScrollViewMode.Vertical) { name = "guide-card" };
            card.AddToClassList("tb-panel");
            card.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            card.Add(new Label(TaskDefinition.DifficultyName(task.Difficulty)) { name = "card-chip" });
            card.Add(new Label(task.Title) { name = "card-title" });

            var parts = task.Problem.Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries);
            var story = Row(card);
            for (int i = 0; i < parts.Length; i++)
                Box(story, parts.Length == 3 ? Headings[i] : i == 0 ? Headings[0] : "DETALLE", parts[i]);

            var factory = UnityEngine.Object.FindFirstObjectByType<ComponentFactory>();
            if (factory != null && task.Parts.Count > 0)
            {
                card.Add(Heading("VAS A COLOCAR"));
                var row = Row(card);
                row.style.flexWrap = Wrap.Wrap;
                foreach (var group in task.Parts.GroupBy(p => p.id))
                {
                    var def = factory.Catalog.FirstOrDefault(d => d.Id == group.Key);
                    if (def == null) continue;
                    var tile = new VisualElement();
                    tile.AddToClassList("task-part");
                    var picture = new VisualElement();
                    picture.AddToClassList("task-picture");
                    var texture = previews != null ? previews.Get(def) : null;
                    if (texture != null) picture.style.backgroundImage = Background.FromRenderTexture(texture);
                    tile.Add(picture);
                    tile.Add(Text($"{group.Sum(p => p.count)} × {def.DisplayName}"));
                    row.Add(tile);
                }
            }

            if (task.Concepts.Count > 0)
            {
                card.Add(Heading("VAS A APRENDER"));
                VisualElement row = null;
                int n = 0;
                foreach (var (term, meaning) in task.Concepts)
                {
                    if (n++ % 3 == 0) row = Row(card);
                    Box(row, term.ToUpperInvariant(), meaning);
                }
            }
            return card;
        }

        private static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.AddToClassList("task-row");
            parent.Add(row);
            return row;
        }

        private static Label Heading(string text)
        {
            var l = new Label(text);
            l.AddToClassList("task-heading");
            l.style.marginTop = 12;
            l.style.marginLeft = 4;
            return l;
        }

        private static Label Text(string text)
        {
            var l = new Label(text);
            l.AddToClassList("task-text");
            return l;
        }

        private static void Box(VisualElement row, string heading, string text)
        {
            var box = new VisualElement();
            box.AddToClassList("task-box");
            var h = new Label(heading);
            h.AddToClassList("task-heading");
            h.style.whiteSpace = WhiteSpace.Normal;
            box.Add(h);
            box.Add(Text(text));
            row.Add(box);
        }
    }
}
