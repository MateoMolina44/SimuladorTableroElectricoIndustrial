using System.Collections;
using System.Linq;
using Tablero.Board;
using Tablero.Interaction.Tasks;
using Tablero.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace Tablero.Interaction
{
    /// <summary>
    /// Fondo del menú principal: un circuito se arma solo mientras la cámara va cambiando de vista
    /// (cenital, perspectiva, primeros planos) con un fundido suave entre una y otra.
    /// </summary>
    public sealed class MenuShowcase : MonoBehaviour
    {
        private const string DemoTask = "b3-arranque-directo";
        private const float ShotSeconds = 6f, FadeSeconds = 0.7f, StepSeconds = 0.9f;

        // Cada vista: punto que mira (respecto del centro del tablero), giro, elevación y distancia al empezar y terminar.
        private static readonly (Vector3 look, float yaw, float pitch, float dist, float yawEnd, float distEnd)[] Shots =
        {
            (new Vector3(0f, 0f, 0f), -28f, 32f, 1.15f, -12f, 1.0f),
            (new Vector3(0f, 0f, 0f), 0f, 89f, 1.6f, 0f, 1.35f),
            (new Vector3(-0.15f, 0f, -0.2f), 35f, 38f, 0.65f, 18f, 0.55f),
            (new Vector3(0.38f, 0f, 0.17f), -40f, 35f, 0.65f, -15f, 0.55f),
            (new Vector3(0.1f, 0f, 0f), 62f, 24f, 1.0f, 45f, 0.9f),
        };

        private Camera _camera;
        private Vector3 _center;
        private VisualElement _fade;
        private float _time;

        public void Init(TableCamera table, TaskRunner runner, VisualElement fade)
        {
            _camera = table.Camera;
            table.enabled = false;     // la cámara pasa a manejarla el menú (y las herramientas quedan inactivas)
            _fade = fade;
            var center = GameObject.Find("Board Center");
            _center = center != null ? center.transform.position : Vector3.up * 0.93f;
            StartCoroutine(Assemble(runner));
        }

        private IEnumerator Assemble(TaskRunner runner)
        {
            yield return null;
            var rails = FindObjectsByType<DinRail>(FindObjectsSortMode.None).OrderBy(r => r.name).ToArray();
            var task = TaskLibrary.Find(DemoTask);
            if (task == null) yield break;
            runner.Load(task, rails);
            FindFirstObjectByType<LoadBay>()?.SetMode(task.Load);
            foreach (var step in task.Steps)
            {
                yield return new WaitForSeconds(StepSeconds);
                step.AutoSolve?.Invoke(runner.Context);
            }
        }

        private void LateUpdate()
        {
            if (_camera == null) return;
            _time += Time.deltaTime;
            var shot = Shots[(int)(_time / ShotSeconds) % Shots.Length];
            float t = _time % ShotSeconds;
            float k = t / ShotSeconds;
            var rotation = Quaternion.Euler(shot.pitch, Mathf.Lerp(shot.yaw, shot.yawEnd, k), 0f);
            Vector3 look = _center + shot.look;
            _camera.transform.SetPositionAndRotation(look - rotation * Vector3.forward * Mathf.Lerp(shot.dist, shot.distEnd, k), rotation);
            float fade = Mathf.Max(1f - t / FadeSeconds, 1f - (ShotSeconds - t) / FadeSeconds);
            if (_fade != null) _fade.style.opacity = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fade));
        }
    }
}
