using UnityEngine;
using UnityEngine.Rendering;

namespace Tablero.Interaction
{
    /// <summary>Armado de modelos simples por código (herramientas y térmica general) con primitivas.</summary>
    public static class Model3D
    {
        public static readonly Color Steel = new Color(0.72f, 0.74f, 0.78f);
        public static readonly Color Dark = new Color(0.09f, 0.09f, 0.11f);
        public static readonly Color Grey = new Color(0.55f, 0.56f, 0.58f);
        public static readonly Color White = new Color(0.9f, 0.9f, 0.88f);
        public static readonly Color Orange = new Color(0.95f, 0.5f, 0.1f);
        public static readonly Color Yellow = new Color(0.97f, 0.76f, 0.08f);
        public static readonly Color Red = new Color(0.85f, 0.08f, 0.06f);

        public static Transform Group(string name, Transform parent, Vector3 pos = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        /// <summary>Primitiva sin colisión. <paramref name="size"/> es la medida real (cilindros y cápsulas incluidos).</summary>
        public static Renderer Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 size, Color color,
            Vector3 euler = default, bool shadows = false)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            // Cilindro y cápsula de Unity miden 2 de alto.
            if (type == PrimitiveType.Cylinder || type == PrimitiveType.Capsule) size.y *= 0.5f;
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Tablero.Board.RuntimeMaterials.Lit;
            r.material.color = color;
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        /// <summary>Texto 3D acostado (se lee desde arriba, con +Z como arriba).</summary>
        public static TextMesh Text(Transform parent, Vector3 pos, float height, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var text = go.AddComponent<TextMesh>();
            text.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            text.fontSize = 96;
            text.characterSize = height * 10f / 96f;
            text.anchor = anchor;
            text.alignment = TextAlignment.Center;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            return text;
        }
    }
}
