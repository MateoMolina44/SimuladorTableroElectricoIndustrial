using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Fila de tarjetas en su orden fijo: la elegida se despliega en horizontal y las demás quedan angostas con el
    /// título de costado. El contenido tiene siempre el ancho de la tarjeta abierta y se recorta, así no se
    /// reacomoda mientras se anima ni se escapa del contenedor.
    /// </summary>
    public sealed class Accordion : VisualElement
    {
        public const float Collapsed = 60f;
        private const float Gap = 8f;

        public struct Item
        {
            public string Title;                // título de costado cuando está angosta
            public VisualElement Background;    // opcional (foto)
            public VisualElement Content;       // lo que se ve abierta
            public VisualElement Action;        // opcional: control encima de la tarjeta abierta
        }

        private readonly List<VisualElement> _cards = new List<VisualElement>();
        private readonly List<VisualElement> _actions = new List<VisualElement>();
        private readonly float _openWidth;

        public int Open { get; private set; } = -1;
        public event Action<int> Opened;

        /// <param name="activate">Clic sobre la tarjeta que ya está abierta.</param>
        public Accordion(float width, float height, IReadOnlyList<Item> items, Action<int> activate = null)
        {
            AddToClassList("acc");
            style.width = width;
            style.height = height;
            _openWidth = width - (items.Count - 1) * (Collapsed + Gap);
            for (int i = 0; i < items.Count; i++)
            {
                int index = i;
                var item = items[i];
                var card = new VisualElement();
                card.AddToClassList("acc-card");
                card.style.height = height;
                card.style.marginRight = i < items.Count - 1 ? Gap : 0f;

                if (item.Background != null)
                {
                    item.Background.pickingMode = PickingMode.Ignore;
                    card.Add(item.Background);
                }

                item.Content.AddToClassList("acc-content");
                item.Content.style.width = _openWidth;
                item.Content.style.height = height;
                item.Content.pickingMode = PickingMode.Ignore;
                card.Add(item.Content);

                var spine = new Label(item.Title) { pickingMode = PickingMode.Ignore };
                spine.AddToClassList("acc-spine");
                spine.style.width = height - 24f;
                spine.style.height = Collapsed;
                spine.style.left = (Collapsed - (height - 24f)) * 0.5f;
                spine.style.top = (height - Collapsed) * 0.5f;
                card.Add(spine);

                var hit = new Button(() =>
                {
                    if (Open != index) Select(index);
                    else activate?.Invoke(index);
                });
                hit.AddToClassList("acc-hit");
                card.Add(hit);

                if (item.Action != null) card.Add(item.Action);
                _actions.Add(item.Action);
                _cards.Add(card);
                Add(card);
            }
            Select(0);
        }

        public void Select(int index)
        {
            if (index == Open) return;
            Open = index;
            for (int i = 0; i < _cards.Count; i++)
            {
                bool open = i == index;
                _cards[i].EnableInClassList("acc--open", open);
                _cards[i].style.width = open ? _openWidth : Collapsed;
                if (_actions[i] != null) _actions[i].style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            }
            Opened?.Invoke(index);
        }
    }
}
