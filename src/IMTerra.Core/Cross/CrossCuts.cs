using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Un corte dibujado a mano (<i>Dibujar Cortes</i>): PK, vértices 3D de izquierda a derecha, índice del vértice del eje y números de punto.</summary>
    public sealed class CrossCut
    {
        public double Pk;
        public int AxisIndex;
        public List<XYZ> Vertices = new List<XYZ>();
        /// <summary>Número del punto de cada vértice (vacío si no lo hay); se escribe como código <c>P&lt;n&gt;</c>.</summary>
        public List<string> Names = new List<string>();
    }

    /// <summary>
    /// Transversales ▸ Crear Perfiles ▸ <i>Convertir Cortes</i> (spec 063b, RF-1 y RF-2; §83): de los cortes dibujados a un <c>.TRA</c> como el de el programa de referencia.
    /// El desplazamiento de cada vértice es la distancia en planta, a lo largo del corte, hasta el vértice del eje (negativo antes de él); el código es
    /// <c>P&lt;n&gt;</c> y <c>EJE,P&lt;n&gt;</c> en el del eje. Un corte con menos de dos vértices, sin eje o que vuelve atrás no se convierte.
    /// </summary>
    public static class CrossCuts
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>
        /// Perfiles de los cortes, ordenados por PK. Si se da el azimut del eje en un PK (gon), un corte dibujado de derecha a izquierda se invierte y se
        /// avisa (plan P-1).
        /// </summary>
        public static List<TraProfile> ToSections(IList<CrossCut> cuts, Func<double, double> axisAzimuthAt, List<string> warnings)
        {
            var res = new List<TraProfile>();
            foreach (var c in cuts)
            {
                string at = "Corte del PK " + c.Pk.ToString("0.000", Inv) + ": ";
                var v = c.Vertices ?? new List<XYZ>();
                if (v.Count < 2) { Warn(warnings, at + "tiene menos de dos puntos; no se convierte."); continue; }
                if (c.AxisIndex < 0 || c.AxisIndex >= v.Count) { Warn(warnings, at + "no tiene la posición del eje; no se convierte."); continue; }
                double dx = v[v.Count - 1].X - v[0].X, dy = v[v.Count - 1].Y - v[0].Y;
                bool back = false;
                for (int i = 0; i + 1 < v.Count; i++)
                {
                    double sx = v[i + 1].X - v[i].X, sy = v[i + 1].Y - v[i].Y;
                    if (sx * sx + sy * sy < 1e-12 || sx * dx + sy * dy <= 0) { back = true; break; }
                }
                if (back) { Warn(warnings, at + "vuelve atrás o repite un punto; no se convierte."); continue; }
                var names = c.Names ?? new List<string>();
                var verts = v.ToList(); var nm = Enumerable.Range(0, v.Count).Select(i => i < names.Count ? names[i] ?? "" : "").ToList();
                int axis = c.AxisIndex;
                if (axisAzimuthAt != null)
                {
                    double az = axisAzimuthAt(c.Pk) * Math.PI / 200;
                    double rx = Math.Sin(az + Math.PI / 2), ry = Math.Cos(az + Math.PI / 2);   // a la derecha del eje
                    if (dx * rx + dy * ry < 0)
                    {
                        verts.Reverse(); nm.Reverse(); axis = verts.Count - 1 - axis;
                        Warn(warnings, at + "estaba dibujado de derecha a izquierda; se ha invertido.");
                    }
                }
                var prof = new TraProfile { Pk = c.Pk };
                var off = new double[verts.Count];
                for (int i = axis + 1; i < verts.Count; i++) off[i] = off[i - 1] + Dist(verts[i - 1], verts[i]);
                for (int i = axis - 1; i >= 0; i--) off[i] = off[i + 1] - Dist(verts[i], verts[i + 1]);
                for (int i = 0; i < verts.Count; i++)
                {
                    string code = nm[i].Length > 0 ? "P" + nm[i] : "";
                    if (i == axis) code = code.Length > 0 ? "EJE," + code : "EJE";
                    prof.Points.Add(new TraPoint { Offset = off[i], Elevation = verts[i].Z, Layer = code });
                }
                res.Add(prof);
            }
            return res.OrderBy(p => p.Pk).ToList();
        }

        static double Dist(XYZ a, XYZ b) { double x = b.X - a.X, y = b.Y - a.Y; return Math.Sqrt(x * x + y * y); }
        static void Warn(List<string> w, string m) { if (w != null) w.Add(m); }

        /// <summary>El texto del <c>.TRA</c> de <i>Convertir Cortes</i>: <c>%10.3f %8.3f %8.3f código</c>, CRLF, sin cabecera.</summary>
        public static string ToTraText(IEnumerable<TraProfile> profiles)
        {
            var sb = new StringBuilder();
            foreach (var p in profiles)
                foreach (var q in p.Points)
                    sb.Append(p.Pk.ToString("0.000", Inv).PadLeft(10)).Append(' ').Append(q.Offset.ToString("0.000", Inv).PadLeft(8)).Append(' ')
                      .Append(q.Elevation.ToString("0.000", Inv).PadLeft(8)).Append(' ').Append(q.Layer ?? "").Append("\r\n");
            return sb.ToString();
        }
    }
}
