using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>Función del conductor, que define su color normalizado (IEC 60445).</summary>
    public enum ConductorRole { L1, L2, L3, Neutral, ProtectiveEarth, Control }

    /// <summary>Largo de pelado de la punta del cable.</summary>
    public enum StripLength
    {
        Short,   // 3 mm: el tornillo agarra aislación → contacto malo
        Correct, // 10 mm
        Long,    // 18 mm: cobre expuesto → riesgo de cortocircuito con el borne vecino
    }

    /// <summary>Cable entre dos bornes. Su geometría se genera como un tubo con curva de caída.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class Wire : MonoBehaviour
    {
        public const int MaxWiresPerTerminal = 2;
        public static readonly float[] Sections = { 1.5f, 2.5f, 4f, 6f, 10f, 16f };

        private static readonly List<Wire> AllWires = new List<Wire>();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public Terminal A { get; private set; }
        public Terminal B { get; private set; }
        public float SectionMm2 { get; private set; }
        public ConductorRole Role { get; private set; }
        public StripLength Strip { get; private set; }
        public float LengthM { get; private set; }

        public static IReadOnlyList<Wire> All => AllWires;
        public static event Action<Wire> Created;
        public static event Action<Wire> Removed;

        public static Color RoleColor(ConductorRole role)
        {
            switch (role)
            {
                case ConductorRole.L1: return new Color(0.4f, 0.22f, 0.1f);    // marrón
                case ConductorRole.L2: return new Color(0.06f, 0.06f, 0.06f);  // negro
                case ConductorRole.L3: return new Color(0.5f, 0.5f, 0.52f);    // gris
                case ConductorRole.Neutral: return new Color(0.1f, 0.35f, 0.85f);
                case ConductorRole.ProtectiveEarth: return new Color(0.3f, 0.7f, 0.2f);
                default: return new Color(0.8f, 0.1f, 0.1f);                     // comando: rojo
            }
        }

        public static string RoleName(ConductorRole role) => role switch
        {
            ConductorRole.L1 => "L1 (marrón)",
            ConductorRole.L2 => "L2 (negro)",
            ConductorRole.L3 => "L3 (gris)",
            ConductorRole.Neutral => "N (azul)",
            ConductorRole.ProtectiveEarth => "PE (verde-amarillo)",
            _ => "Comando (rojo)",
        };

        public static int CountAt(Terminal t)
        {
            int n = 0;
            foreach (var w in AllWires) if (w.A == t || w.B == t) n++;
            return n;
        }

        public static bool Exists(Terminal a, Terminal b)
        {
            foreach (var w in AllWires)
            {
                if ((w.A == a && w.B == b) || (w.A == b && w.B == a)) return true;
            }
            return false;
        }

        public void Setup(Terminal a, Terminal b, float sectionMm2, ConductorRole role, StripLength strip, Material material)
        {
            A = a;
            B = b;
            SectionMm2 = sectionMm2;
            Role = role;
            Strip = strip;
            name = $"W {a.Address}-{b.Address}";

            var r = GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, RoleColor(role));
            r.SetPropertyBlock(block);

            Rebuild();
            AllWires.Add(this);
            Created?.Invoke(this);
        }

        /// <summary>Tiñe la aislación según temperatura: color del rol hasta 60 °C, naranja a 90 °C, rojo/negro quemado a 140 °C.</summary>
        public void SetHeat(float tempC)
        {
            var c = RoleColor(Role);
            if (tempC > 60f) c = Color.Lerp(c, new Color(1f, 0.45f, 0.05f), Mathf.InverseLerp(60f, 90f, tempC));
            if (tempC > 90f) c = Color.Lerp(c, new Color(0.25f, 0.05f, 0.02f), Mathf.InverseLerp(90f, 140f, tempC));
            var r = GetComponent<MeshRenderer>();
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            r.SetPropertyBlock(block);
        }

        public bool Touches(Terminal t) => A == t || B == t;

        public Terminal Other(Terminal t) => t == A ? B : A;

        /// <summary>Regenera el tubo (por ejemplo, si se movió una pieza).</summary>
        public void Rebuild()
        {
            float radius = Mathf.Sqrt(SectionMm2 / Mathf.PI) * 0.001f + 0.0008f; // cobre + aislación
            var path = BuildPath(A, B);
            var mesh = WireMeshBuilder.Tube(path, radius, 8, transform);
            var filter = GetComponent<MeshFilter>();
            if (filter.sharedMesh != null) Destroy(filter.sharedMesh);
            filter.sharedMesh = mesh;

            var col = GetComponent<MeshCollider>();
            if (col == null) col = gameObject.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;

            LengthM = 0f;
            for (int i = 1; i < path.Count; i++) LengthM += Vector3.Distance(path[i - 1], path[i]);
        }

        /// <summary>
        /// Ruta: sale perpendicular al frente desde cada borne, sube/baja hacia la canaleta más cercana
        /// en vertical y se une con una curva de Bézier.
        /// </summary>
        private List<Vector3> BuildPath(Terminal a, Terminal b)
        {
            if (CableDucts.Active != null) return CableDucts.Active.Route(a, b, Mathf.Abs(GetInstanceID()) % 35);

            Vector3 pa = a.transform.position, pb = b.transform.position;
            Vector3 outA = -a.Owner.transform.forward, outB = -b.Owner.transform.forward;
            Vector3 dirA = a.Side == TerminalSide.Top ? a.Owner.transform.up : -a.Owner.transform.up;
            Vector3 dirB = b.Side == TerminalSide.Top ? b.Owner.transform.up : -b.Owner.transform.up;

            float span = Vector3.Distance(pa, pb);
            float lead = Mathf.Clamp(span * 0.35f, 0.03f, 0.12f);
            Vector3 c1 = pa + outA * 0.015f + dirA * lead;
            Vector3 c2 = pb + outB * 0.015f + dirB * lead;

            var pts = new List<Vector3> { pa + outA * 0.004f };
            const int steps = 24;
            Vector3 p0 = pa + outA * 0.012f, p3 = pb + outB * 0.012f;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps, u = 1f - t;
                pts.Add(u * u * u * p0 + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * p3);
            }
            pts.Add(pb + outB * 0.004f);
            return pts;
        }

        private void OnDestroy()
        {
            var filter = GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
            if (AllWires.Remove(this)) Removed?.Invoke(this);
        }
    }
}
