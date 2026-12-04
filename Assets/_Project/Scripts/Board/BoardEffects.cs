using System.Collections.Generic;
using System.Linq;
using Tablero.Board.Circuit;
using Tablero.Simulation;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>
    /// Retroalimentación visual y sonora de la simulación: color de cable por temperatura, humo en bornes
    /// sobrecalentados, chispas y golpe al disparar una protección, zumbido del motor y clac de contactores.
    /// Todo se genera en código (partículas y sonidos procedurales), sin assets externos.
    /// </summary>
    public sealed class BoardEffects : MonoBehaviour
    {
        public const float SmokeThresholdC = 100f;

        [SerializeField] private BoardSimulation _board;

        private ParticleSystem _sparks;
        private ParticleSystem _smoke;
        private AudioSource _oneShots;
        private AudioSource _hum;
        private AudioClip _click, _bang, _clack;
        private readonly HashSet<string> _lastCoils = new HashSet<string>();

        private void Awake()
        {
            if (_board == null) _board = FindFirstObjectByType<BoardSimulation>();
            var mat = ParticleMaterial();
            _sparks = CreateSparks(mat);
            _smoke = CreateSmoke(mat);

            _oneShots = gameObject.AddComponent<AudioSource>();
            _oneShots.playOnAwake = false;
            _hum = gameObject.AddComponent<AudioSource>();
            _hum.clip = MakeHum();
            _hum.loop = true;
            _hum.volume = 0f;
            _hum.playOnAwake = false;

            _click = MakeNoiseBurst("Click", 0.04f, 300f);
            _clack = MakeNoiseBurst("Clack", 0.07f, 120f);
            _bang = MakeNoiseBurst("Bang", 0.35f, 14f);
        }

        private void OnEnable()
        {
            if (_board == null) return;
            _board.Tripped += OnTripped;
            _board.EnergizedChanged += OnEnergizedChanged;
        }

        private void OnDisable()
        {
            if (_board == null) return;
            _board.Tripped -= OnTripped;
            _board.EnergizedChanged -= OnEnergizedChanged;
        }

        private void Update()
        {
            if (_board == null) return;

            // Cables: temperatura del borne más caliente de sus extremos.
            Terminal hottest = null;
            float hottestT = float.MinValue;
            foreach (var w in Wire.All)
            {
                if (w == null || w.A == null || w.B == null) continue;
                float ta = _board.TerminalTemperature(w.A), tb = _board.TerminalTemperature(w.B);
                w.SetHeat(Mathf.Max(ta, tb));
                if (ta > hottestT) { hottestT = ta; hottest = w.A; }
                if (tb > hottestT) { hottestT = tb; hottest = w.B; }
            }

            // Humo sobre el borne más caliente si supera el umbral.
            var emission = _smoke.emission;
            if (hottest != null && hottestT > SmokeThresholdC)
            {
                _smoke.transform.position = hottest.transform.position;
                emission.rateOverTime = Mathf.Lerp(4f, 30f, Mathf.InverseLerp(SmokeThresholdC, 160f, hottestT));
                if (!_smoke.isPlaying) _smoke.Play();
            }
            else if (_smoke.isPlaying)
            {
                _smoke.Stop();
            }

            // Zumbido del motor.
            bool running = _board.Energized && (_board.Analysis.Motor == MotorState.Forward || _board.Analysis.Motor == MotorState.Reversed)
                           && _board.Result.CurrentA > 0.1;
            float target = running ? 0.25f : 0f;
            _hum.volume = Mathf.MoveTowards(_hum.volume, target, Time.deltaTime * 0.5f);
            if (_hum.volume > 0f && !_hum.isPlaying) _hum.Play();
            else if (_hum.volume <= 0f && _hum.isPlaying) _hum.Stop();

            // Clac de contactores al cambiar las bobinas.
            var coils = _board.Energized ? _board.Analysis.CoilsOn : null;
            bool changed = coils == null ? _lastCoils.Count > 0 : !_lastCoils.SetEquals(coils);
            if (changed)
            {
                _oneShots.PlayOneShot(_clack, 0.6f);
                _lastCoils.Clear();
                if (coils != null) _lastCoils.UnionWith(coils);
            }
        }

        private void OnEnergizedChanged(bool on) => _oneShots.PlayOneShot(_click, 0.7f);

        private void OnTripped(ProtectionState state, string device)
        {
            var piece = device != null ? _board.FindPiece(device) : null;
            Vector3 pos = piece != null ? piece.transform.position : _board.transform.position;
            bool violent = state == ProtectionState.MagneticTrip;
            _sparks.transform.position = pos + (piece != null ? -piece.transform.forward * 0.03f : Vector3.zero);
            _sparks.Emit(violent ? 80 : 15);
            _oneShots.PlayOneShot(violent ? _bang : _click, violent ? 1f : 0.8f);
        }

        // ---------- Partículas ----------

        private static Material ParticleMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var m = new Material(shader);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            return m;
        }

        private ParticleSystem CreateSparks(Material mat)
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.002f, 0.005f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.5f), new Color(1f, 0.55f, 0.1f));
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.005f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.03f;
            return ps;
        }

        private ParticleSystem CreateSmoke(Material mat)
        {
            var go = new GameObject("Smoke");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.03f);
            main.startColor = new Color(0.35f, 0.35f, 0.35f, 0.35f);
            main.gravityModifier = -0.02f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.004f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 3f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var smokeMat = new Material(mat);
            smokeMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            r.sharedMaterial = smokeMat;
            return ps;
        }

        // ---------- Sonidos procedurales ----------

        private const int Rate = 44100;

        private static AudioClip MakeNoiseBurst(string name, float seconds, float decay)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                lp = Mathf.Lerp(lp, noise, decay > 100f ? 0.8f : 0.25f);
                data[i] = lp * Mathf.Exp(-t * decay) * 0.9f;
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip MakeHum()
        {
            // 1 s exacto para que el loop no tenga saltos: 100 Hz (2×50 Hz) + armónicos + ventilador.
            int n = Rate;
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                data[i] = 0.5f * Mathf.Sin(2 * Mathf.PI * 100 * t)
                        + 0.25f * Mathf.Sin(2 * Mathf.PI * 200 * t)
                        + 0.1f * Mathf.Sin(2 * Mathf.PI * 300 * t)
                        + 0.08f * Mathf.Sin(2 * Mathf.PI * 25 * t) * Mathf.Sin(2 * Mathf.PI * 1500 * t);
            }
            var clip = AudioClip.Create("MotorHum", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
