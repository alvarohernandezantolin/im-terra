using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Longitudinales ▸ Crear Perfil ▸ <i>Convertir Perfil de Dibujo</i> (spec 064a, RF-8; §84): vértices de un perfil dibujado (con su marco) o de una polilínea suelta
    /// (PK y cota del primer vértice y escalas H y V, como el programa de referencia: PK = PK₀ + Δx·H/1000, cota = cota₀ + Δy·V/1000). Solo los vértices dentro del intervalo,
    /// sin interpolar en los cortes, ordenados por PK.
    /// </summary>
    public static class LonFromDrawing
    {
        public static List<LonPoint> FromFrame(IList<XYZ> vertices, ProfileFrame frame, double pk1, double pk2)
        {
            if (frame == null || !frame.IsValid) throw new ArgumentException("El marco del perfil no es válido.");
            return Clip(vertices.Select(v => { double pk, z; frame.FromDrawing(v.X, v.Y, out pk, out z); return new LonPoint { Pk = pk, Elevation = z }; }), pk1, pk2);
        }

        public static List<LonPoint> FromPolyline(IList<XYZ> vertices, double pk0, double z0, double scaleH, double scaleV, double pk1, double pk2)
        {
            if (vertices == null || vertices.Count == 0) throw new ArgumentException("La polilínea no tiene vértices.");
            if (!(scaleH > 0) || !(scaleV > 0)) throw new ArgumentException("Las escalas deben ser positivas.");
            double x0 = vertices[0].X, y0 = vertices[0].Y;
            return Clip(vertices.Select(v => new LonPoint { Pk = pk0 + (v.X - x0) * scaleH / 1000.0, Elevation = z0 + (v.Y - y0) * scaleV / 1000.0 }), pk1, pk2);
        }

        /// <summary>Ordena por PK, se queda con los del intervalo [pk1, pk2] (NaN = sin límite) y quita los vértices duplicados.</summary>
        static List<LonPoint> Clip(IEnumerable<LonPoint> pts, double pk1, double pk2)
        {
            double a = double.IsNaN(pk1) ? double.NegativeInfinity : pk1, b = double.IsNaN(pk2) ? double.PositiveInfinity : pk2;
            if (b < a) throw new ArgumentException("El PK final es menor que el inicial.");
            var res = new List<LonPoint>();
            foreach (var p in pts.OrderBy(p => p.Pk))
            {
                if (p.Pk < a - 1e-6 || p.Pk > b + 1e-6) continue;
                if (res.Count > 0 && Math.Abs(res[res.Count - 1].Pk - p.Pk) < 1e-9 && Math.Abs(res[res.Count - 1].Elevation - p.Elevation) < 1e-9) continue; // vértice duplicado
                res.Add(p);
            }
            return res;
        }
    }
}
