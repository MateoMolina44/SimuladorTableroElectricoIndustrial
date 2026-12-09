using System;
using System.Collections.Generic;
using System.Linq;
using Tablero.Interaction.Tasks;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Brief de una actividad: título, tarjetas que se despliegan (la situación, los datos, tu trabajo), flecha para
    /// volver y botón de empezar.
    /// </summary>
    public static class TaskBrief
    {
        private const float Width = 704f, CardHeight = 380f;
        private static readonly string[] Names = { "La situación", "Los datos", "Tu trabajo" };

        public static VisualElement Build(TaskDefinition task, Action back, Action start)
        {
            var root = new VisualElement { name = "brief" };
            root.AddToClassList("tb-panel");
            root.Add(new Label(task.Title) { name = "brief-title" });

            // Primer párrafo: la situación. Último: tu trabajo. Lo del medio (uno o varios): los datos.
            var paragraphs = task.Problem.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
            var items = new List<Accordion.Item> { Card(Names[0], paragraphs[0]) };
            if (paragraphs.Length > 2) items.Add(Card(Names[1], string.Join("\n\n", paragraphs.Skip(1).Take(paragraphs.Length - 2))));
            if (paragraphs.Length > 1) items.Add(Card(Names[2], paragraphs[paragraphs.Length - 1]));
            var cards = new Accordion(Width, CardHeight, items);
            cards.AddToClassList("acc--text");
            root.Add(cards);

            var bottom = new VisualElement { name = "brief-bottom" };
            var arrow = new Button(back) { tooltip = "Volver" };
            arrow.AddToClassList("back-arrow");
            arrow.Add(new IconElement(HudIcon.Back));
            bottom.Add(arrow);
            if (start != null) bottom.Add(new Button(start) { text = "Empezar", name = "brief-start" });
            root.Add(bottom);
            return root;
        }

        private static Accordion.Item Card(string name, string text)
        {
            var content = new VisualElement();
            var subtitle = new Label(name) { pickingMode = PickingMode.Ignore };
            subtitle.AddToClassList("brief-subtitle");
            var body = new Label(text) { pickingMode = PickingMode.Ignore };
            body.AddToClassList("brief-text");
            content.Add(subtitle);
            content.Add(body);
            return new Accordion.Item { Title = name, Content = content };
        }
    }
}
