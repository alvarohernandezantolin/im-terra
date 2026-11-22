using System;

namespace IMTerra.Core
{
    /// <summary>Qué dato se da al cambiar un acuerdo.</summary>
    public enum GradeCurveBy { Parameter, Tangent, Sag }

    /// <summary>Edición de una rasante (spec 006c, RF-5). Cada operación devuelve una rasante nueva y no toca la original;
    /// los datos no válidos lanzan <see cref="ArgumentException"/> con un mensaje en castellano.</summary>
    public static class GradeEdit
    {
        static GradeLine Done(GradeLine g)
        {
            for (int i = 0; i < g.Vertices.Count; i++) GradeCurves.Refresh(g, i);
            return g;
        }

        /// <summary>Inserta un vértice (sin acuerdo) en el PK y la cota dados.</summary>
        public static GradeLine Insert(GradeLine line, double pk, double elevation)
        {
            if (double.IsNaN(pk) || double.IsNaN(elevation)) throw new ArgumentException("PK o cota no válidos");
            var g = line.Clone();
            int at = 0;
            while (at < g.Vertices.Count && g.Vertices[at].Pk < pk) at++;
            if (at < g.Vertices.Count && g.Vertices[at].Pk == pk) throw new ArgumentException("Ya hay un vértice en el PK " + pk.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture));
            g.Vertices.Insert(at, new GradeVertex(pk, elevation));
            return Done(g);
        }

        /// <summary>Borra un vértice interior (los extremos no se pueden borrar).</summary>
        public static GradeLine Delete(GradeLine line, int index)
        {
            if (index <= 0 || index >= line.Vertices.Count - 1) throw new ArgumentException("Solo se pueden borrar vértices interiores");
            var g = line.Clone();
            g.Vertices.RemoveAt(index);
            return Done(g);
        }

        /// <summary>Mueve un vértice a otro PK y/o cota (null = sin cambio). El PK debe quedar entre los de sus vecinos.</summary>
        public static GradeLine Move(GradeLine line, int index, double? pk, double? elevation)
        {
            if (index < 0 || index >= line.Vertices.Count) throw new ArgumentException("Vértice inexistente");
            var g = line.Clone();
            var v = g.Vertices[index];
            if (pk.HasValue)
            {
                if ((index > 0 && pk.Value <= g.Vertices[index - 1].Pk) || (index < g.Vertices.Count - 1 && pk.Value >= g.Vertices[index + 1].Pk))
                    throw new ArgumentException("El PK debe quedar entre los de los vértices vecinos");
                v.Pk = pk.Value;
            }
            if (elevation.HasValue) v.Elevation = elevation.Value;
            return Done(g);
        }

        /// <summary>Cambia el acuerdo de un vértice interior. <paramref name="value"/> es Kv/radio, tangente o flecha según <paramref name="by"/>;
        /// con type = None se quita el acuerdo.</summary>
        public static GradeLine SetCurve(GradeLine line, int index, GradeCurve type, GradeCurveBy by, double value)
        {
            if (index <= 0 || index >= line.Vertices.Count - 1) throw new ArgumentException("Solo los vértices interiores pueden tener acuerdo");
            var g = line.Clone();
            var v = g.Vertices[index];
            v.HasExit = false; v.ExitParameter = 0; v.ExitTangent = 0;
            if (type == GradeCurve.None) { v.Curve = GradeCurve.None; v.Parameter = 0; return Done(g); }
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0) throw new ArgumentException("El valor del acuerdo debe ser positivo");
            double g1 = g.SlopeIn(index), g2 = g.SlopeOut(index);
            double d = Math.Abs(g2 - g1);
            if (d == 0) throw new ArgumentException("Las pendientes de entrada y salida son iguales: no hay acuerdo");
            double p;
            if (by == GradeCurveBy.Parameter) p = value;
            else if (by == GradeCurveBy.Tangent) p = type == GradeCurve.Circular ? GradeCurves.RadiusFromTangent(value, g1, g2) : GradeCurves.KvFromTangent(value, g1, g2);
            else
            {
                if (type == GradeCurve.Circular)
                {
                    double t = Math.Tan(Math.Abs(Math.Atan(g1) - Math.Atan(g2)) / 2);
                    p = 2 * value / (t * t);
                }
                else p = 8 * value / (d * d);
            }
            v.Curve = type; v.Parameter = p;
            return Done(g);
        }

        /// <summary>Acuerdo parabólico por punto de paso: el Kv con que la parábola del vértice pasa por la cota dada en el PK dado
        /// (no observado en el programa de referencia; derivado de la parábola simétrica).</summary>
        public static GradeLine SetCurveThroughPoint(GradeLine line, int index, double pk, double elevation)
        {
            if (index <= 0 || index >= line.Vertices.Count - 1) throw new ArgumentException("Solo los vértices interiores pueden tener acuerdo");
            var v = line.Vertices[index];
            double g1 = line.SlopeIn(index), g2 = line.SlopeOut(index);
            double a = Math.Abs(g2 - g1) / 2;
            if (a == 0) throw new ArgumentException("Las pendientes de entrada y salida son iguales: no hay acuerdo");
            double u = pk - v.Pk, w = Math.Abs(u);
            double zl = v.Elevation + (u < 0 ? g1 : g2) * u;
            double dev = elevation - zl;
            double sgn = g2 > g1 ? 1 : -1;
            if (dev * sgn <= 0) throw new ArgumentException("La cota queda del lado contrario al del acuerdo (debe quedar " + (sgn > 0 ? "por encima" : "por debajo") + " de las alineaciones)");
            double dv = Math.Abs(dev);
            double kv = ((a * w + dv) + Math.Sqrt(dv * (2 * a * w + dv))) / (a * a);
            double t = kv * a;
            if (v.Pk - t < line.Vertices[index - 1].Pk || v.Pk + t > line.Vertices[index + 1].Pk)
                throw new ArgumentException("El acuerdo resultante (T = " + t.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + ") no cabe entre los vértices vecinos");
            return SetCurve(line, index, GradeCurve.Parabolic, GradeCurveBy.Parameter, kv);
        }

        /// <summary>Suma <paramref name="delta"/> a todos los PK.</summary>
        public static GradeLine ShiftPk(GradeLine line, double delta)
        {
            var g = line.Clone();
            foreach (var v in g.Vertices) v.Pk += delta;
            return g;
        }

        /// <summary>Suma <paramref name="delta"/> a todas las cotas.</summary>
        public static GradeLine ShiftElevation(GradeLine line, double delta)
        {
            var g = line.Clone();
            foreach (var v in g.Vertices) v.Elevation += delta;
            return g;
        }

        /// <summary>Invierte el sentido: el punto del PK p pasa al PK (inicio + fin − p) y se intercambian la rama de entrada y la de salida.</summary>
        public static GradeLine Reverse(GradeLine line)
        {
            var g = new GradeLine { Name = line.Name };
            double sum = line.StartPk + line.EndPk;
            for (int i = line.Vertices.Count - 1; i >= 0; i--)
            {
                var v = line.Vertices[i].Clone();
                v.Pk = sum - v.Pk;
                if (v.HasExit)
                {
                    double p = v.Parameter, t = v.Tangent;
                    v.Parameter = v.ExitParameter; v.Tangent = v.ExitTangent;
                    v.ExitParameter = p; v.ExitTangent = t;
                }
                g.Vertices.Add(v);
            }
            return g;
        }
    }
}
