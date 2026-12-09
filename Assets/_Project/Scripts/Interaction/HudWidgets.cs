using System.Collections.Generic;
using Tablero.Board;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    public enum HudIcon { Hand, Screwdriver, Wire, Multimeter, Params, Power, Info, Back, Bulb, Check }

    /// <summary>Icono vectorial del HUD (dibujado con Painter2D, sin texturas).</summary>
    public sealed class IconElement : VisualElement
    {
        private HudIcon _icon;
        public HudIcon Icon
        {
            get => _icon;
            set { _icon = value; MarkDirtyRepaint(); }
        }

        public IconElement(HudIcon icon)
        {
            _icon = icon;
            pickingMode = PickingMode.Ignore;
            AddToClassList("hud-icon");
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext ctx)
        {
            float s = Mathf.Min(contentRect.width, contentRect.height);
            if (s <= 0f) return;
            var p = ctx.painter2D;
            p.strokeColor = resolvedStyle.color;
            p.lineWidth = s * 0.09f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            void Line(params float[] v)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(v[0], v[1]) * s);
                for (int i = 2; i < v.Length; i += 2) p.LineTo(new Vector2(v[i], v[i + 1]) * s);
                p.Stroke();
            }
            void Circle(float x, float y, float r)
            {
                p.BeginPath();
                p.Arc(new Vector2(x, y) * s, r * s, 0f, 360f);
                p.Stroke();
            }
            switch (_icon)
            {
                case HudIcon.Hand:
                    Line(.32f, .58f, .32f, .22f);
                    Line(.46f, .5f, .46f, .12f);
                    Line(.6f, .5f, .6f, .16f);
                    Line(.74f, .56f, .74f, .28f);
                    Line(.16f, .52f, .32f, .7f, .38f, .9f, .68f, .9f, .74f, .56f);
                    break;
                case HudIcon.Screwdriver:
                    p.lineWidth = s * 0.22f;
                    Line(.72f, .28f, .84f, .16f);
                    p.lineWidth = s * 0.08f;
                    Line(.66f, .34f, .22f, .78f);
                    Line(.12f, .76f, .24f, .88f);
                    break;
                case HudIcon.Wire:
                    Circle(.18f, .8f, .09f);
                    Circle(.82f, .2f, .09f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(.26f, .78f) * s);
                    p.BezierCurveTo(new Vector2(.8f, .8f) * s, new Vector2(.2f, .2f) * s, new Vector2(.74f, .22f) * s);
                    p.Stroke();
                    break;
                case HudIcon.Multimeter:
                    Line(.24f, .1f, .76f, .1f, .76f, .9f, .24f, .9f, .24f, .1f);
                    Line(.34f, .22f, .66f, .22f, .66f, .4f, .34f, .4f, .34f, .22f);
                    Circle(.5f, .66f, .12f);
                    Line(.5f, .66f, .57f, .59f);
                    break;
                case HudIcon.Params:
                    Line(.14f, .25f, .86f, .25f);
                    Line(.14f, .5f, .86f, .5f);
                    Line(.14f, .75f, .86f, .75f);
                    Circle(.34f, .25f, .08f);
                    Circle(.66f, .5f, .08f);
                    Circle(.44f, .75f, .08f);
                    break;
                case HudIcon.Bulb:
                    Circle(.5f, .38f, .26f);
                    Line(.39f, .62f, .39f, .74f, .61f, .74f, .61f, .62f);
                    Line(.42f, .88f, .58f, .88f);
                    break;
                case HudIcon.Check:
                    Line(.16f, .52f, .42f, .78f, .86f, .24f);
                    break;
                case HudIcon.Back:
                    Line(.82f, .5f, .2f, .5f);
                    Line(.45f, .24f, .2f, .5f, .45f, .76f);
                    break;
                case HudIcon.Info:
                    Circle(.5f, .5f, .4f);
                    Line(.5f, .46f, .5f, .72f);
                    Line(.5f, .29f, .5f, .3f);
                    break;
                case HudIcon.Power:
                    Line(.58f, .08f, .24f, .56f, .5f, .56f, .4f, .92f, .76f, .4f, .5f, .4f, .58f, .08f);
                    break;
            }
        }
    }

    /// <summary>
    /// Miniaturas 3D del catálogo: cada pieza tiene su cámara propia lejos de la mesa, que renderiza una vez a una
    /// textura; mientras el cursor está encima, la pieza gira y se agranda.
    /// </summary>
    public sealed class CatalogPreviews : MonoBehaviour
    {
        private sealed class Stage
        {
            public Camera Camera;
            public Transform Pivot;
            public RenderTexture Texture;
            public int Warmup;
            public float Size;
            public Vector2 Angle = new Vector2(25f, 0f), Velocity;
        }

        private readonly Dictionary<string, Stage> _stages = new Dictionary<string, Stage>();
        private Stage _hovered;
        private Vector2 _look;

        public RenderTexture Get(ComponentDefinition def)
        {
            if (def.Model == null) return null;
            if (!_stages.TryGetValue(def.Id, out var s)) _stages[def.Id] = s = Build(def, _stages.Count);
            s.Warmup = 3;
            return s.Texture;
        }

        public void Hover(string id)
        {
            _hovered = id != null && _stages.TryGetValue(id, out var s) ? s : null;
            _look = Vector2.zero;
        }

        /// <summary>Posición del cursor sobre la tarjeta (-1..1) y cuánto se movió: la pieza mira hacia ahí.</summary>
        public void Look(Vector2 position, Vector2 delta)
        {
            _look = position;
            if (_hovered != null) _hovered.Velocity += new Vector2(-delta.x, -delta.y) * 0.6f;   // empujón: inercia
        }

        private Stage Build(ComponentDefinition def, int index)
        {
            var root = new GameObject("Preview " + def.Id).transform;
            root.SetParent(transform, false);
            root.position = new Vector3(40f + index * 2f, 40f, 0f); // fuera de la vista de la cámara principal

            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root, false);
            var model = Instantiate(def.Model, pivot, false);
            model.transform.localRotation = ComponentFactory.ModelRotation * def.Model.transform.localRotation;

            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = new Bounds(pivot.position, Vector3.zero);
            if (renderers.Length > 0)
            {
                bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            }
            model.transform.position += pivot.position - bounds.center;

            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(root, false);
            camGo.transform.localPosition = new Vector3(0f, 0.12f, -0.6f);
            camGo.transform.LookAt(pivot.position);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1.2f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.08f, 0.08f);
            var texture = new RenderTexture(256, 256, 24) { antiAliasing = 4 };
            cam.targetTexture = texture;
            float size = Mathf.Max(0.02f, bounds.extents.magnitude * 0.9f);
            cam.orthographicSize = size;
            pivot.localRotation = Quaternion.Euler(0f, 25f, 0f);
            return new Stage { Camera = cam, Pivot = pivot, Texture = texture, Size = size };
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            foreach (var s in _stages.Values)
            {
                bool hot = s == _hovered;
                Vector2 goal = hot ? new Vector2(25f - _look.x * 7f, -_look.y * 4f) : new Vector2(25f, 0f);
                // Resorte poco amortiguado: sigue al mouse con una ligera inercia.
                s.Velocity += ((goal - s.Angle) * 60f - s.Velocity * 9f) * dt;
                s.Angle += s.Velocity * dt;
                bool moving = s.Velocity.sqrMagnitude > 0.5f || (goal - s.Angle).sqrMagnitude > 0.5f;
                s.Pivot.localRotation = Quaternion.Euler(s.Angle.y, s.Angle.x, 0f);
                s.Camera.orthographicSize = Mathf.MoveTowards(s.Camera.orthographicSize, hot ? s.Size * 0.95f : s.Size, s.Size * dt * 2f);
                if (hot || moving) s.Warmup = Mathf.Max(s.Warmup, 2);
                s.Camera.enabled = s.Warmup > 0;
                if (s.Warmup > 0) s.Warmup--;
            }
        }

        private void OnDestroy()
        {
            foreach (var s in _stages.Values)
                if (s.Texture != null) s.Texture.Release();
        }
    }
}
