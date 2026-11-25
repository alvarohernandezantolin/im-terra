using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Ediciones de un <c>.TRA</c> como funciones puras (spec 034a, RF-5 y RF-6): devuelven un documento nuevo y conservan la cabecera del original
    /// (hueco 3). Reglas observadas en el programa de referencia: <c>Funciones_probadas.md</c> §42.
    /// </summary>
    public static class CrossEdit
    {
        const double Eps = 1e-9;

        /// <summary>Copia profunda (cabecera, perfiles, puntos y líneas no reconocidas).</summary>
        public static TraDocument Clone(TraDocument doc)
        {
            var c = new TraDocument { FileName = doc.FileName };
            c.HeaderLines.AddRange(doc.HeaderLines);
            foreach (var p in doc.Profiles)
            {
                var np = new TraProfile { Pk = p.Pk, Skew = p.Skew };
                foreach (var t in p.Points) np.Points.Add(new TraPoint { Offset = t.Offset, Elevation = t.Elevation, Layer = t.Layer, Line = t.Line });
                c.Profiles.Add(np);
            }
            foreach (var r in doc.RawLines) c.RawLines.Add(new RoadRawLine { Position = r.Position, Text = r.Text });
            return c;
        }

        static void Require(TraDocument doc)
        {
            if (doc == null || doc.Profiles.Count == 0) throw new ArgumentException("El fichero de transversales no tiene perfiles.");
        }

        /// <summary>Nuevo PK inicial: suma la diferencia a todos los PK (RF-5; §42.1).</summary>
        public static TraDocument ShiftPk(TraDocument doc, double newStartPk)
        {
            Require(doc);
            if (double.IsNaN(newStartPk) || double.IsInfinity(newStartPk)) throw new ArgumentException("PK no finito.");
            var c = Clone(doc);
            double delta = newStartPk - c.Profiles[0].Pk;
            foreach (var p in c.Profiles) p.Pk += delta;
            return c;
        }

        /// <summary>Suma <paramref name="delta"/> a todas las distancias (negativo = hacia la izquierda; RF-5; [REF §3.15]).</summary>
        public static TraDocument ShiftAxis(TraDocument doc, double delta)
        {
            Require(doc);
            if (double.IsNaN(delta) || double.IsInfinity(delta)) throw new ArgumentException("Desplazamiento no finito.");
            var c = Clone(doc);
            foreach (var p in c.Profiles) foreach (var t in p.Points) t.Offset += delta;
            return c;
        }

        /// <summary>Suma <paramref name="delta"/> a todas las cotas (RF-5; [REF §3.16]).</summary>
        public static TraDocument ShiftElevation(TraDocument doc, double delta)
        {
            Require(doc);
            if (double.IsNaN(delta) || double.IsInfinity(delta)) throw new ArgumentException("Desplazamiento no finito.");
            var c = Clone(doc);
            foreach (var p in c.Profiles) foreach (var t in p.Points) t.Elevation += delta;
            return c;
        }

        /// <summary>
        /// Invierte el sentido de avance (el orden de los perfiles se invierte y PK nuevo = PK inicial + PK final − PK antiguo) y/o el de las
        /// distancias (cambia el signo y se reordenan de menor a mayor) (RF-5; §42.2). Dos veces con las mismas opciones devuelve el original.
        /// </summary>
        public static TraDocument Invert(TraDocument doc, bool reverseAdvance, bool reverseDistances)
        {
            Require(doc);
            var c = Clone(doc);
            if (reverseDistances)
                foreach (var p in c.Profiles)
                {
                    p.Points.Reverse();
                    foreach (var t in p.Points) t.Offset = -t.Offset == 0 ? 0 : -t.Offset;
                }
            if (reverseAdvance)
            {
                double sum = c.Profiles[0].Pk + c.Profiles[c.Profiles.Count - 1].Pk;
                c.Profiles.Reverse();
                foreach (var p in c.Profiles) p.Pk = sum - p.Pk;
            }
            return c;
        }

        /// <summary>
        /// Prolonga los cortes hasta <paramref name="distance"/> a cada lado (los que ya llegan no cambian). En modo pendiente la cota se extrapola
        /// con los dos vértices del extremo y el vértice nuevo lleva el código <c>Pendiente</c>; en modo horizontal repite la cota del extremo con el
        /// código <c>Horizontal</c> (RF-5; §42.4).
        /// </summary>
        public static TraDocument Extend(TraDocument doc, double distance, bool left, bool right, bool slope, double pkStart, double pkEnd)
        {
            Require(doc);
            if (!(distance > 0)) throw new ArgumentException("La distancia al eje debe ser positiva.");
            if (!left && !right) throw new ArgumentException("Elija al menos un lado.");
            var c = Clone(doc);
            string code = slope ? "Pendiente" : "Horizontal";
            foreach (var p in c.Profiles)
            {
                if (p.Pk < pkStart - 1e-6 || p.Pk > pkEnd + 1e-6 || p.Points.Count == 0) continue;
                var first = p.Points[0]; var last = p.Points[p.Points.Count - 1];
                if (left && first.Offset > -distance + 1e-6)
                {
                    double z = slope && p.Points.Count > 1 ? Extrapolate(first, p.Points[1], -distance) : first.Elevation;
                    p.Points.Insert(0, new TraPoint { Offset = -distance, Elevation = z, Layer = code });
                }
                if (right && last.Offset < distance - 1e-6)
                {
                    double z = slope && p.Points.Count > 1 ? Extrapolate(last, p.Points[p.Points.Count - 2], distance) : last.Elevation;
                    p.Points.Add(new TraPoint { Offset = distance, Elevation = z, Layer = code });
                }
            }
            return c;
        }

        static double Extrapolate(TraPoint edge, TraPoint inner, double at)
        {
            double dx = edge.Offset - inner.Offset;
            if (Math.Abs(dx) < Eps) return edge.Elevation;
            return edge.Elevation + (edge.Elevation - inner.Elevation) / dx * (at - edge.Offset);
        }

        /// <summary>
        /// Filtro por distancia mínima entre vértices (RF-5; §42.3): se conserva el primer vértice de cada perfil y después cada vértice cuya distancia
        /// al eje supera la del último conservado en al menos <paramref name="minSpacing"/>; el último vértice no se fuerza. Con una franja 0 no cambia nada.
        /// </summary>
        public static TraDocument ThinByDistance(TraDocument doc, double minSpacing)
        {
            Require(doc);
            if (minSpacing < 0 || double.IsNaN(minSpacing)) throw new ArgumentException("La franja no puede ser negativa.");
            var c = Clone(doc);
            if (minSpacing == 0) return c;
            foreach (var p in c.Profiles)
            {
                var keep = new List<TraPoint> { p.Points[0] };
                for (int i = 1; i < p.Points.Count; i++)
                    if (p.Points[i].Offset - keep[keep.Count - 1].Offset >= minSpacing - Eps) keep.Add(p.Points[i]);
                p.Points.Clear(); p.Points.AddRange(keep);
            }
            return c;
        }

        /// <summary>
        /// Simplificación por regresión (RF-5, D-3): Douglas-Peucker con distancia vertical a la cuerda y tolerancia <paramref name="tolerance"/> (m).
        /// Conserva siempre el primer y el último vértice y el vértice del eje (el más cercano a 0 dentro de 1 mm).
        /// </summary>
        public static TraDocument ThinByRegression(TraDocument doc, double tolerance)
        {
            Require(doc);
            if (!(tolerance >= 0)) throw new ArgumentException("La franja no puede ser negativa.");
            var c = Clone(doc);
            foreach (var p in c.Profiles)
            {
                int n = p.Points.Count;
                if (n < 3) continue;
                var keep = new bool[n];
                keep[0] = keep[n - 1] = true;
                for (int i = 0; i < n; i++) if (Math.Abs(p.Points[i].Offset) < 1e-3) keep[i] = true;
                var anchors = Enumerable.Range(0, n).Where(i => keep[i]).ToList();
                for (int k = 0; k + 1 < anchors.Count; k++) Simplify(p.Points, anchors[k], anchors[k + 1], tolerance, keep);
                var kept = new List<TraPoint>();
                for (int i = 0; i < n; i++) if (keep[i]) kept.Add(p.Points[i]);
                p.Points.Clear(); p.Points.AddRange(kept);
            }
            return c;
        }

        static void Simplify(List<TraPoint> pts, int a, int b, double tol, bool[] keep)
        {
            var stack = new Stack<int[]>();
            stack.Push(new[] { a, b });
            while (stack.Count > 0)
            {
                var r = stack.Pop();
                double best = -1; int idx = -1;
                for (int i = r[0] + 1; i < r[1]; i++)
                {
                    double dx = pts[r[1]].Offset - pts[r[0]].Offset;
                    double zl = Math.Abs(dx) < Eps ? pts[r[0]].Elevation : pts[r[0]].Elevation + (pts[r[1]].Elevation - pts[r[0]].Elevation) * (pts[i].Offset - pts[r[0]].Offset) / dx;
                    double d = Math.Abs(pts[i].Elevation - zl);
                    if (d > best) { best = d; idx = i; }
                }
                if (idx >= 0 && best > tol) { keep[idx] = true; stack.Push(new[] { r[0], idx }); stack.Push(new[] { idx, r[1] }); }
            }
        }

        /// <summary>Solo los perfiles cuyo PK coincide (dentro de <paramref name="tolerance"/>) con alguno de los indicados (RF-5; [REF §3.20]).</summary>
        public static TraDocument FilterByPk(TraDocument doc, IList<double> pks, double tolerance)
        {
            Require(doc);
            if (pks == null || pks.Count == 0) throw new ArgumentException("Indique al menos un PK.");
            if (!(tolerance >= 0)) tolerance = 1e-3;
            var c = Clone(doc);
            c.Profiles.RemoveAll(p => !pks.Any(k => Math.Abs(k - p.Pk) <= tolerance));
            if (c.Profiles.Count == 0) throw new InvalidOperationException("Ningún perfil del fichero coincide con los PK indicados.");
            return c;
        }

        /// <summary>PK de los perfiles que caen en <c>pkStart + n × interval</c> dentro de [pkStart, pkEnd] (para «Filtrar por PK» por intervalo).</summary>
        public static List<double> PksByInterval(TraDocument doc, double pkStart, double pkEnd, double interval, double tolerance)
        {
            Require(doc);
            if (!(interval > 0)) throw new ArgumentException("El intervalo debe ser positivo.");
            var res = new List<double>();
            foreach (var p in doc.Profiles)
            {
                if (p.Pk < pkStart - tolerance || p.Pk > pkEnd + tolerance) continue;
                double k = (p.Pk - pkStart) / interval;
                if (Math.Abs(k - Math.Round(k)) * interval <= tolerance) res.Add(p.Pk);
            }
            return res;
        }

        /// <summary>
        /// Escribe el documento; si el fichero ya existe y <paramref name="backup"/> es verdadero deja antes una copia <c>.BAK</c> con el mismo nombre
        /// (como el programa de referencia, §42.2) (RF-6). Devuelve la ruta de la copia o null.
        /// </summary>
        public static string Save(TraDocument doc, string path, bool backup)
        {
            string bak = null;
            if (backup && File.Exists(path))
            {
                bak = Path.ChangeExtension(path, ".BAK");
                File.Copy(path, bak, true);
            }
            TraFile.Write(doc, path, true);
            return bak;
        }
    }
}
