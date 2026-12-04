using System;
using System.Linq;
using Tablero.Board;
using Tablero.Simulation;
using UnityEngine;

namespace Tablero.Interaction.Tasks
{
    /// <summary>
    /// Lleva la tarea en curso: evalúa los pasos en orden (el actual es el primero sin cumplir), expone qué
    /// señalar en la escena y lleva estadísticas para el resumen final.
    /// </summary>
    public sealed class TaskRunner : MonoBehaviour
    {
        [SerializeField] private ComponentFactory _factory;
        [SerializeField] private WireController _wires;
        [SerializeField] private BoardSimulation _board;
        [SerializeField] private ToolSelector _tools;

        public TaskDefinition Task { get; private set; }
        public TaskContext Context { get; private set; }
        public int CurrentIndex { get; private set; } = -1;
        public TaskStep Current => Task != null && CurrentIndex >= 0 && CurrentIndex < Task.Steps.Count ? Task.Steps[CurrentIndex] : null;
        public StepTarget CurrentTarget { get; private set; }
        public string CurrentError { get; private set; }
        public bool Completed { get; private set; }
        public bool Started { get; private set; }
        public float ElapsedS { get; private set; }
        public int HintsUsed { get; set; }
        public int Trips { get; private set; }
        public int Mistakes { get; private set; }

        /// <summary>Cambio de paso (índice nuevo).</summary>
        public event Action<int> StepChanged;
        public event Action Finished;

        private bool[] _latched;
        private string _lastError;

        public ToolSelector Tools => _tools;

        private void OnEnable()
        {
            if (_board != null) _board.Tripped += OnTripped;
        }

        private void OnDisable()
        {
            if (_board != null) _board.Tripped -= OnTripped;
        }

        /// <summary>Carga la tarea: datos del problema y lo que viene armado. Los pasos corren después de <see cref="StartSteps"/>.</summary>
        public void Load(TaskDefinition task, DinRail[] rails)
        {
            Task = task;
            Context = new TaskContext { Factory = _factory, Wires = _wires, Board = _board, Rails = rails };
            _latched = new bool[task.Steps.Count];
            task.Setup?.Invoke(Context);
            CurrentIndex = -1;
        }

        /// <summary>El jugador leyó el problema y empieza.</summary>
        public void StartSteps()
        {
            Started = true;
            Evaluate();
        }

        private void OnTripped(ProtectionState state, string device)
        {
            if (Task != null && Started) Trips++;
        }

        private void Update()
        {
            if (Task == null || !Started || Completed) return;
            ElapsedS += Time.deltaTime;
            Evaluate();
        }

        private void Evaluate()
        {
            int current = Task.Steps.Count;
            for (int i = 0; i < Task.Steps.Count; i++)
            {
                var step = Task.Steps[i];
                bool done = _latched[i] || Safe(() => step.IsDone(Context));
                if (done && step.Latch) _latched[i] = true;
                if (!done) { current = i; break; }
            }

            bool changed = current != CurrentIndex;
            CurrentIndex = current;
            if (changed) _lastError = null;

            if (current >= Task.Steps.Count)
            {
                Completed = true;
                CurrentTarget = null;
                CurrentError = null;
                if (changed) StepChanged?.Invoke(current);
                Finished?.Invoke();
                return;
            }

            CurrentTarget = Current.Target != null ? Safe(() => Current.Target(Context)) : null;
            CurrentError = Current.Error != null ? Safe(() => Current.Error(Context)) : null;
            if (CurrentError != null && CurrentError != _lastError) Mistakes++;
            _lastError = CurrentError;

            if (changed)
            {
                if (Current.Tool is ToolKind tool && _tools != null) _tools.Select(tool);
                StepChanged?.Invoke(current);
            }
        }

        /// <summary>Sección y función que la guía recomienda para un cable entre a y b (para preseleccionar en el popup).</summary>
        public bool Recommend(Terminal a, Terminal b, out float section, out ConductorRole role)
        {
            section = 0f;
            role = ConductorRole.Control;
            var t = CurrentTarget;
            if (t == null || t.WireFrom == null || t.WireTo == null) return false;
            bool match = (t.WireFrom == a && t.WireTo == b) || (t.WireFrom == b && t.WireTo == a);
            if (!match) return false;
            section = t.WireSection;
            role = t.WireRole;
            return true;
        }

        /// <summary>¿La pieza es una de las que pide la tarea?</summary>
        public int RequiredCount(string defId) => Task?.Parts.Where(p => p.id == defId).Sum(p => p.count) ?? 0;

        private static T Safe<T>(Func<T> f)
        {
            try { return f(); }
            catch (Exception e)
            {
                Debug.LogWarning($"[Tarea] {e.Message}");
                return default;
            }
        }
    }
}
