using UnityEngine;

namespace Tablero.Board
{
    /// <summary>
    /// Material URP para lo que se arma por código. El material por defecto de las primitivas no existe en el
    /// ejecutable (se ve magenta), así que se carga uno propio desde Resources.
    /// </summary>
    public static class RuntimeMaterials
    {
        private static Material _lit;

        public static Material Lit => _lit != null ? _lit : _lit = Resources.Load<Material>("PrimitiveLit");
    }
}
