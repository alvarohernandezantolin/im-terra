using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Estado de una fila del editor: calculada, la que falla o pendiente (detrás de la que falla).</summary>
    public enum AlignmentRowState { Ok, Error, Pending }

    /// <summary>
    /// Modelo del editor «Cálculo de Alineaciones» (spec 058, RF-3): la lista de alineaciones, su cálculo con <see cref="AlignmentSolver.TrySolve"/>
    /// y las operaciones de los botones de el programa de referencia (§74.1): subir, bajar, insertar, borrar, invertir (D-3), fijar (P-1), abrir un eje sin alineaciones
    /// (D-2, P-4) y dibujar (D-5).
    /// </summary>
    public sealed class AlignmentEditor
    {
        public readonly List<AxisAlignment> Rows = new List<AxisAlignment>();
        public double StartPk;
        /// <summary>Último cálculo (null si aún no se ha calculado).</summary>
        public AlignmentSolution Last;

        public AlignmentEditor(IEnumerable<AxisAlignment> rows, double startPk)
        {
            if (rows != null) foreach (var r in rows) Rows.Add(r.Clone());
            StartPk = startPk;
        }

        /// <summary>
        /// Calcula. La fija 3P se queda como tal en la tabla, como en el programa de referencia, con el radio que sale de sus tres puntos (spec 059, D-4); el cálculo la
        /// trata como 2P1R. Tras calcular, la giratoria toma el A2 calculado y la retrogiratoria el A1.
        /// </summary>
        public AlignmentSolution Evaluate()
        {
            Last = AlignmentSolver.TrySolve(Rows, StartPk);
            for (int i = 0; i < Rows.Count; i++)
            {
                var r = Rows[i];
                if (r.Kind == AlignmentKind.Fixed3P && !double.IsNaN(r.X1) && !double.IsNaN(r.Y1) && !double.IsNaN(r.X2) && !double.IsNaN(r.Y2) && !double.IsNaN(r.X3) && !double.IsNaN(r.Y3))
                {
                    try { r.Radius = AlignmentSolver.ThreePointsToFixed(r).Radius; } catch (ArgumentException) { }
                }
            }
            if (Last.Ok)
                for (int i = 0; i < Rows.Count && i < Last.Alignments.Count; i++)
                {
                    if (Rows[i].Kind == AlignmentKind.Rotating) Rows[i].A2 = Last.Alignments[i].A2;
                    if (Rows[i].Kind == AlignmentKind.RetroRotating) Rows[i].A1 = Last.Alignments[i].A1;
                }
            return Last;
        }

        public AlignmentRowState State(int i)
        {
            if (Last == null) return AlignmentRowState.Pending;
            if (Last.Ok) return AlignmentRowState.Ok;
            if (i == Last.FailedIndex) return AlignmentRowState.Error;
            return i < Last.FailedIndex ? AlignmentRowState.Ok : AlignmentRowState.Pending;
        }

        public void MoveUp(int i) { if (i > 0 && i < Rows.Count) { var t = Rows[i]; Rows[i] = Rows[i - 1]; Rows[i - 1] = t; } }
        public void MoveDown(int i) { if (i >= 0 && i + 1 < Rows.Count) MoveUp(i + 1); }

        /// <summary>Inserta en la posición i una alineación vacía del tipo dado.</summary>
        public void Insert(int i, AlignmentKind kind)
        {
            i = Math.Max(0, Math.Min(i, Rows.Count));
            Rows.Insert(i, AxisAlignment.New(kind));
        }

        /// <summary>Inserta en la posición i una fija 2P1R con los extremos y el radio de una recta o una curva dibujada.</summary>
        public void InsertFrom(int i, TraceElement e)
        {
            if (e.Kind == TraceKind.Clothoid) throw new TraceException("Seleccione una recta o una curva");
            double x2, y2; e.EndPoint(out x2, out y2);
            i = Math.Max(0, Math.Min(i, Rows.Count));
            Rows.Insert(i, new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = e.X, Y1 = e.Y, X2 = x2, Y2 = y2, Radius = e.Kind == TraceKind.Line ? 0 : e.Radius, X3 = double.NaN, Y3 = double.NaN });
        }

        public void Remove(int i) { if (i >= 0 && i < Rows.Count) Rows.RemoveAt(i); }

        /// <summary>*Invertir* (D-3): radio con el signo cambiado, P1 ↔ P2 en las fijas y A1 ↔ A2 (el programa de referencia no intercambia A1 y A2).</summary>
        public void Invert(int i)
        {
            if (i < 0 || i >= Rows.Count) return;
            var r = Rows[i];
            if (!double.IsNaN(r.Radius)) r.Radius = -r.Radius;
            if (r.Kind == AlignmentKind.Fixed || r.Kind == AlignmentKind.Fixed3P)
            {
                double x = r.X1, y = r.Y1; r.X1 = r.X2; r.Y1 = r.Y2; r.X2 = x; r.Y2 = y;
            }
            double a = r.A1; r.A1 = r.A2; r.A2 = a;
        }

        /// <summary>
        /// *Fijar* (§74.1, P-1): una alineación calculada que no es fija pasa a fija 2P1R con P1 y P2 en el inicio y el final de su curva
        /// calculada, el mismo radio y los mismos A1 y A2.
        /// </summary>
        public bool Fix(int i, out string message)
        {
            message = null;
            if (i < 0 || i >= Rows.Count) { message = "Elija una alineación"; return false; }
            var r = Rows[i];
            if (r.Kind == AlignmentKind.Fixed || r.Kind == AlignmentKind.Fixed3P) { message = "La alineación ya es fija"; return false; }
            if (Last == null || !Last.Ok) Evaluate();
            if (!Last.Ok) { message = "La alineación no está calculada"; return false; }
            AxisElement arc = null;
            for (int k = 0; k < Last.Owner.Count; k++)
                if (Last.Owner[k] == i && Last.Axis.Elements[k].Kind == AxisKind.Arc) { arc = Last.Axis.Elements[k]; break; }
            if (arc == null) { message = "La alineación no tiene una curva calculada"; return false; }
            double x2, y2; arc.EndPoint(out x2, out y2);
            var s = Last.Alignments[i];
            Rows[i] = new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = arc.X, Y1 = arc.Y, X2 = x2, Y2 = y2, Radius = arc.Radius, A1 = s.A1, A2 = s.A2, Offset = 0, X3 = double.NaN, Y3 = double.NaN };
            Last = null;
            return true;
        }

        /// <summary>Los elementos del eje calculado como elementos de trazado sueltos (PK 0; D-5). Vacío si no se calcula.</summary>
        public List<TraceElement> DrawElements()
        {
            if (Last == null) Evaluate();
            var res = new List<TraceElement>();
            if (!Last.Ok) return res;
            foreach (var e in Last.Axis.Elements) { var t = TraceElement.FromAxisElement(e); t.Pk = 0; res.Add(t); }
            return res;
        }

        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        /// <summary>
        /// Un eje sin alineaciones (o una cadena de elementos) como fijas (D-2, P-4): cada recta, una fija de radio 0 con sus extremos; cada curva, una
        /// fija con su radio, con las clotoides 0 ↔ R pegadas a ella como A1 y A2. Devuelve null, con el motivo, si hay una clotoide que no se puede
        /// expresar así (entre dos radios, o sin curva a su lado).
        /// </summary>
        public static AlignmentEditor FromAxis(PlanAxis axis, out string message)
        {
            message = null;
            var els = axis.Elements;
            var rows = new List<AxisAlignment>();
            for (int i = 0; i < els.Count; i++)
            {
                var e = els[i];
                double x2, y2; e.EndPoint(out x2, out y2);
                if (e.Kind == AxisKind.Line) { rows.Add(new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = e.X, Y1 = e.Y, X2 = x2, Y2 = y2, X3 = double.NaN, Y3 = double.NaN }); continue; }
                if (e.Kind == AxisKind.Arc)
                {
                    var a = new AxisAlignment { Kind = AlignmentKind.Fixed, X1 = e.X, Y1 = e.Y, X2 = x2, Y2 = y2, Radius = e.Radius, X3 = double.NaN, Y3 = double.NaN };
                    if (i > 0 && els[i - 1].Kind == AxisKind.Clothoid) a.A1 = els[i - 1].ClothoidA;
                    if (i + 1 < els.Count && els[i + 1].Kind == AxisKind.Clothoid) a.A2 = els[i + 1].ClothoidA;
                    rows.Add(a);
                    continue;
                }
                // clotoide: debe ser de entrada a la curva siguiente o de salida de la anterior
                if (e.IsBetweenRadii) { message = "La clotoide del PK " + F(e.Pk) + " va entre dos radios: el eje no se puede pasar a alineaciones fijas"; return null; }
                bool entering = e.Entering && i + 1 < els.Count && els[i + 1].Kind == AxisKind.Arc;
                bool exiting = !e.Entering && i > 0 && els[i - 1].Kind == AxisKind.Arc;
                if (!entering && !exiting) { message = "La clotoide del PK " + F(e.Pk) + " no está junto a una curva: el eje no se puede pasar a alineaciones fijas"; return null; }
            }
            if (rows.Count == 0) { message = "El eje no tiene elementos"; return null; }
            return new AlignmentEditor(rows, axis.StartPk);
        }
    }
}
