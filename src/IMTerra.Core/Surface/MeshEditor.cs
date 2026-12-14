using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Edición básica de una superficie triangulada (spec 005, fase B): invertir diagonal, insertar línea, borrar triángulo, líneas y
    /// vértices, editar vértices, incorporar puntos y roturas y cambiar cotas. Después de cada edición se comprueba que la malla sigue
    /// siendo válida (relación de Euler, triángulos antihorarios, vecinos coherentes); si no, se deshace y se lanza
    /// <see cref="SurfaceException"/>. Se guardan hasta <see cref="MaxUndo"/> instantáneas para deshacer.
    /// </summary>
    public sealed class MeshEditor
    {
        readonly List<TriMesh> _undo = new List<TriMesh>();

        /// <summary>Malla en edición (cambia de instancia al deshacer).</summary>
        public TriMesh Mesh { get; private set; }

        /// <summary>Número máximo de pasos que se pueden deshacer.</summary>
        public int MaxUndo = 10;

        /// <summary>Tolerancia con la que un punto nuevo se considera un vértice existente.</summary>
        public double Tolerance = 0.001;

        public MeshEditor(TriMesh mesh)
        {
            if (mesh == null) throw new SurfaceException("No hay superficie que editar.");
            Mesh = mesh;
        }

        /// <summary>Pasos que se pueden deshacer ahora.</summary>
        public int UndoCount { get { return _undo.Count; } }

        /// <summary>Deshace la última edición. Falso si no hay nada que deshacer.</summary>
        public bool Undo()
        {
            if (_undo.Count == 0) return false;
            Mesh = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            return true;
        }

        void Begin()
        {
            _undo.Add(Mesh.Clone());
            if (_undo.Count > MaxUndo) _undo.RemoveAt(0);
        }

        void Rollback()
        {
            if (_undo.Count == 0) return;
            Mesh = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
        }

        /// <summary>
        /// Comprueba la malla tras la edición; si no es válida deshace y lanza la excepción. Las uniones por un solo vértice que ya había se
        /// admiten (spec 046, RF-7), pero una edición no puede crear otra.
        /// </summary>
        void Check(string what, int pinchesBefore)
        {
            var errs = Mesh.Validate(false, Mesh.PinchCount <= pinchesBefore);
            if (errs.Count > 0)
            {
                Rollback();
                throw new SurfaceException(what + " dejaría la superficie inconsistente y se ha deshecho (" + errs[0] + ")");
            }
        }

        /// <summary>Ejecuta una edición con instantánea previa, deshaciéndola si falla.</summary>
        void Run(string what, Action body)
        {
            int pinches = Mesh.PinchCount;
            Begin();
            try { body(); }
            catch (SurfaceException) { Rollback(); throw; }
            Check(what, pinches);
        }

        // ---------- RF-16 ----------

        /// <summary>Invierte la diagonal a–b compartida por dos triángulos si el cuadrilátero es convexo.</summary>
        public void FlipDiagonal(int a, int b)
        {
            int t, i;
            if (!(Mesh.FindEdge(a, b, out t, out i) || Mesh.FindEdge(b, a, out t, out i))) throw new SurfaceException("Esos vértices no forman una arista.");
            if (Mesh.N[3 * t + i] < 0) throw new SurfaceException("La arista es del borde de la superficie: no tiene triángulo al otro lado.");
            if (Mesh.GetEdgeFlags(a, b) != 0) throw new SurfaceException("La arista es una línea de rotura, de contorno o de isla: no se puede invertir.");
            if (!Mesh.CanFlip(t, i)) throw new SurfaceException("El cuadrilátero no es convexo: no se puede invertir la diagonal.");
            Run("Invertir la diagonal", () => Mesh.Flip(t, i));
        }

        // ---------- RF-17 ----------

        /// <summary>
        /// Inserta la línea a–b como arista de rotura: elimina las aristas que corta y retriangula el entorno. Si cruza una línea de
        /// rotura, contorno o isla lanza <see cref="SurfaceException"/> sin cambiar nada.
        /// </summary>
        public void InsertLine(int a, int b, string layer = "ROT-LINEAS", int color = 7)
        {
            if (a == b) throw new SurfaceException("Los dos extremos de la línea son el mismo vértice.");
            Run("Insertar la línea", () =>
            {
                int li = Mesh.LayerIndex(layer, color);
                ConstrainedTriangulator.InsertSegment(Mesh, a, b, TriMesh.EdgeBreak, li);
            });
        }

        // ---------- RF-18 ----------

        /// <summary>Borra el triángulo t.</summary>
        public void DeleteTriangle(int t)
        {
            if (t < 0 || t >= Mesh.TriangleCount) throw new SurfaceException("El triángulo no existe.");
            if (Mesh.TriangleCount == 1) throw new SurfaceException("No se puede borrar el único triángulo de la superficie.");
            Run("Borrar el triángulo", () => Mesh.DeleteTriangle(t));
        }

        /// <summary>«Borrar líneas»: borra los triángulos que hay a uno y otro lado de la arista a–b.</summary>
        public void DeleteLine(int a, int b)
        {
            int t, i;
            if (!(Mesh.FindEdge(a, b, out t, out i) || Mesh.FindEdge(b, a, out t, out i))) throw new SurfaceException("Esos vértices no forman una arista.");
            if (Mesh.TriangleCount <= 2 && Mesh.N[3 * t + i] >= 0) throw new SurfaceException("No se pueden borrar todos los triángulos de la superficie.");
            Run("Borrar la línea", () => Mesh.DeleteEdgeTriangles(a, b));
        }

        // ---------- RF-19 ----------

        /// <summary>Cambia la cota de un vértice y, si se pide, la bloquea (los cambios masivos de cota no la tocan).</summary>
        public void SetVertexZ(int v, double z, bool lockZ)
        {
            if (v < 0 || v >= Mesh.VertexCount) throw new SurfaceException("El vértice no existe.");
            Run("Cambiar la cota", () =>
            {
                Mesh.Z[v] = z;
                if (lockZ) Mesh.LockedZ.Add(v); else Mesh.LockedZ.Remove(v);
            });
        }

        /// <summary>Mueve un vértice a otra posición (equivale a quitarlo y crear otro). Los vértices de líneas de rotura no se pueden mover.</summary>
        public void MoveVertex(int v, double x, double y, double z)
        {
            if (v < 0 || v >= Mesh.VertexCount) throw new SurfaceException("El vértice no existe.");
            bool wasLocked = Mesh.LockedZ.Contains(v);
            Run("Mover el vértice", () =>
            {
                string why;
                if (!Mesh.DeleteVertex(v, out why)) throw new SurfaceException(why);
                bool existing;
                int nv = Mesh.InsertPoint(x, y, z, Tolerance, out existing);
                if (existing) throw new SurfaceException("Ya hay un vértice en esa posición.");
                if (wasLocked) Mesh.LockedZ.Add(nv);
            });
        }

        /// <summary>Borra un vértice y retriangula su entorno.</summary>
        public void DeleteVertex(int v)
        {
            if (v < 0 || v >= Mesh.VertexCount) throw new SurfaceException("El vértice no existe.");
            if (Mesh.TriangleCount <= 1) throw new SurfaceException("No se puede borrar un vértice de la única cara de la superficie.");
            Run("Borrar el vértice", () =>
            {
                string why;
                if (!Mesh.DeleteVertex(v, out why)) throw new SurfaceException(why);
            });
        }

        // ---------- RF-20 ----------

        /// <summary>
        /// Incorpora puntos a la superficie sin reconstruirla. Con <paramref name="useSurfaceZ"/> los puntos toman la cota de la
        /// superficie en su posición (si está dentro); si no, la suya. Devuelve cuántos puntos se incorporaron (los que coinciden con un
        /// vértice existente no se cuentan).
        /// </summary>
        public int IncorporatePoints(IList<XYZ> points, bool useSurfaceZ)
        {
            int added = 0;
            Run("Incorporar los puntos", () =>
            {
                foreach (var p in points)
                {
                    double z = p.Z;
                    if (useSurfaceZ) { double zs; if (Mesh.TryGetZ(p.X, p.Y, out zs)) z = zs; }
                    bool existing;
                    Mesh.InsertPoint(p.X, p.Y, z, Tolerance, out existing);
                    if (!existing) added++;
                }
            });
            return added;
        }

        /// <summary>Incorpora una polilínea como línea de rotura: inserta sus vértices y fuerza cada tramo como arista.</summary>
        public int IncorporateBreakline(IList<XYZ> points, bool useSurfaceZ, bool closed, string layer = "ROT-LINEAS", int color = 7)
        {
            if (points == null || points.Count < 2) throw new SurfaceException("La polilínea necesita al menos dos vértices.");
            int added = 0;
            Run("Incorporar la rotura", () =>
            {
                int li = Mesh.LayerIndex(layer, color);
                var ids = new List<int>();
                foreach (var p in points)
                {
                    double z = p.Z;
                    if (useSurfaceZ || double.IsNaN(z)) { double zs; z = Mesh.TryGetZ(p.X, p.Y, out zs) ? zs : (double.IsNaN(z) ? 0 : z); }
                    bool existing;
                    int v = Mesh.InsertPoint(p.X, p.Y, z, Tolerance, out existing);
                    if (!existing) added++;
                    if (ids.Count == 0 || ids[ids.Count - 1] != v) ids.Add(v);
                }
                if (closed && ids.Count > 2 && ids[0] != ids[ids.Count - 1]) ids.Add(ids[0]);
                for (int k = 0; k + 1 < ids.Count; k++)
                    if (ids[k] != ids[k + 1]) ConstrainedTriangulator.InsertSegment(Mesh, ids[k], ids[k + 1], TriMesh.EdgeBreak, li);
            });
            return added;
        }

        // ---------- RF-21 ----------

        /// <summary>Suma un incremento a la cota de los vértices indicados (todos si es null); los bloqueados no cambian. Devuelve cuántos cambió.</summary>
        public int AddToZ(double delta, IEnumerable<int> vertices)
        {
            int changed = 0;
            Run("Cambiar las cotas", () =>
            {
                if (vertices == null)
                {
                    for (int v = 0; v < Mesh.VertexCount; v++)
                        if (!Mesh.LockedZ.Contains(v)) { Mesh.Z[v] += delta; changed++; }
                }
                else
                {
                    foreach (int v in vertices)
                        if (v >= 0 && v < Mesh.VertexCount && !Mesh.LockedZ.Contains(v)) { Mesh.Z[v] += delta; changed++; }
                }
            });
            return changed;
        }
    }
}
