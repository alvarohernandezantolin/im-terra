using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>
    /// Modelo de la tabla de Longitudinales ▸ Crear Perfil ▸ <i>Entrada de Perfil</i> (spec 064a, RF-9; §84): vértices ordenados por distancia, sin distancias
    /// repetidas («Vértice repetido», como el programa de referencia).
    /// </summary>
    public static class LonManual
    {
        /// <summary>Tolerancia de distancias iguales: las que se ven iguales con 3 decimales.</summary>
        public const double Tolerance = 0.0005;

        static void CheckValues(double pk, double z)
        {
            if (double.IsNaN(pk) || double.IsInfinity(pk)) throw new ArgumentException("Distancia no válida.");
            if (double.IsNaN(z) || double.IsInfinity(z)) throw new ArgumentException("Cota no válida.");
        }

        static int Position(List<LonPoint> pts, double pk)
        {
            int at = 0;
            while (at < pts.Count && pts[at].Pk < pk) at++;
            return at;
        }

        static string Clean(string code) { return string.IsNullOrWhiteSpace(code) ? null : code.Trim(); }

        /// <summary>Inserta el vértice en su sitio por distancia; devuelve su índice.</summary>
        /// <exception cref="ArgumentException">«ERROR: Vértice repetido» si ya hay uno a esa distancia.</exception>
        public static int Insert(List<LonPoint> pts, double pk, double z, string code)
        {
            CheckValues(pk, z);
            if (pts.Exists(p => Math.Abs(p.Pk - pk) <= Tolerance)) throw new ArgumentException("ERROR: Vértice repetido");
            int at = Position(pts, pk);
            pts.Insert(at, new LonPoint { Pk = pk, Elevation = z, Comment = Clean(code) });
            return at;
        }

        /// <summary>Cambia el vértice <paramref name="index"/>; si cambia la distancia, lo lleva a su sitio. Devuelve su índice nuevo.</summary>
        public static int Replace(List<LonPoint> pts, int index, double pk, double z, string code)
        {
            if (index < 0 || index >= pts.Count) throw new ArgumentException("No hay ningún vértice elegido.");
            CheckValues(pk, z);
            for (int i = 0; i < pts.Count; i++)
                if (i != index && Math.Abs(pts[i].Pk - pk) <= Tolerance) throw new ArgumentException("ERROR: Vértice repetido");
            pts.RemoveAt(index);
            int at = Position(pts, pk);
            pts.Insert(at, new LonPoint { Pk = pk, Elevation = z, Comment = Clean(code) });
            return at;
        }

        public static void Remove(List<LonPoint> pts, int index)
        {
            if (index < 0 || index >= pts.Count) throw new ArgumentException("No hay ningún vértice elegido.");
            pts.RemoveAt(index);
        }
    }
}
