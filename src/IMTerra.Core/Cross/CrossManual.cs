using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Una fila de la tabla de la entrada manual: un vértice con su PK.</summary>
    public sealed class ManualRow
    {
        public double Pk, Offset, Elevation;
        public string Code;
    }

    /// <summary>
    /// Operaciones de la entrada manual de transversales sobre un <see cref="TraDocument"/> (spec 034c, RF-7; Funciones_probadas §45.5): insertar un
    /// vértice en un PK (crea el corte si no existe, ordenado por PK), sustituir el vértice o el corte seleccionado, borrar un vértice o un corte y
    /// heredar el código del vértice anterior cuando no se piden códigos. Funciones puras: devuelven un documento nuevo.
    /// </summary>
    public static class CrossManual
    {
        const double PkTol = 1e-6;

        /// <summary>Filas de la tabla (PK, distancia, cota, código) en el orden del fichero.</summary>
        public static List<ManualRow> Rows(TraDocument doc)
        {
            var l = new List<ManualRow>();
            foreach (var p in doc.Profiles)
                foreach (var t in p.Points) l.Add(new ManualRow { Pk = p.Pk, Offset = t.Offset, Elevation = t.Elevation, Code = t.Layer });
            return l;
        }

        /// <summary>Documento a partir de las filas de la tabla (los cortes por PK, en el orden de aparición de cada PK).</summary>
        public static TraDocument FromRows(IEnumerable<ManualRow> rows)
        {
            var doc = new TraDocument();
            foreach (var r in rows.OrderBy(r => r.Pk))
            {
                var p = doc.Profiles.LastOrDefault();
                if (p == null || Math.Abs(p.Pk - r.Pk) > PkTol) { p = new TraProfile { Pk = r.Pk }; doc.Profiles.Add(p); }
                p.Points.Add(new TraPoint { Offset = r.Offset, Elevation = r.Elevation, Layer = string.IsNullOrEmpty(r.Code) ? null : r.Code });
            }
            return doc;
        }

        static void CheckNumbers(double pk, double offset, double z)
        {
            foreach (double v in new[] { pk, offset, z })
                if (double.IsNaN(v) || double.IsInfinity(v)) throw new ArgumentException("El P.K., la distancia y la cota deben ser números.");
        }

        static TraProfile Find(TraDocument d, double pk) { return d.Profiles.FirstOrDefault(p => Math.Abs(p.Pk - pk) < PkTol); }

        /// <summary>
        /// Inserta un vértice. Sin código y sin «pedir códigos» hereda el del vértice anterior del corte (por distancia). Devuelve el documento y la
        /// posición del vértice dentro de su corte.
        /// </summary>
        public static TraDocument Insert(TraDocument doc, double pk, double offset, double elevation, string code, out int index)
        {
            CheckNumbers(pk, offset, elevation);
            var c = CrossEdit.Clone(doc ?? new TraDocument());
            var prof = Find(c, pk);
            if (prof == null)
            {
                prof = new TraProfile { Pk = pk };
                int at = c.Profiles.FindIndex(p => p.Pk > pk);
                if (at < 0) c.Profiles.Add(prof); else c.Profiles.Insert(at, prof);
            }
            int pos = prof.Points.FindLastIndex(t => t.Offset <= offset) + 1;
            if (string.IsNullOrEmpty(code) && pos > 0) code = prof.Points[pos - 1].Layer;
            prof.Points.Insert(pos, new TraPoint { Offset = offset, Elevation = elevation, Layer = string.IsNullOrEmpty(code) ? null : code });
            index = pos;
            return c;
        }

        /// <summary>Sustituye el vértice <paramref name="index"/> del corte (modo sustituir): la nueva fila ocupa su sitio por distancia.</summary>
        public static TraDocument ReplaceVertex(TraDocument doc, double pk, int index, double offset, double elevation, string code)
        {
            CheckNumbers(pk, offset, elevation);
            var c = CrossEdit.Clone(doc);
            var prof = Find(c, pk);
            if (prof == null || index < 0 || index >= prof.Points.Count) throw new ArgumentException("No existe ese vértice.");
            prof.Points.RemoveAt(index);
            int pos = prof.Points.FindLastIndex(t => t.Offset <= offset) + 1;
            prof.Points.Insert(pos, new TraPoint { Offset = offset, Elevation = elevation, Layer = string.IsNullOrEmpty(code) ? null : code });
            return c;
        }

        /// <summary>Sustituye todo el corte de un PK por los vértices dados (ordenados por distancia).</summary>
        public static TraDocument ReplaceProfile(TraDocument doc, double pk, IEnumerable<TraPoint> points)
        {
            var c = CrossEdit.Clone(doc);
            var prof = Find(c, pk);
            if (prof == null) throw new ArgumentException("No existe un corte en ese P.K.");
            var list = points.Select((t, i) => new { t, i }).OrderBy(x => x.t.Offset).ThenBy(x => x.i).Select(x => new TraPoint { Offset = x.t.Offset, Elevation = x.t.Elevation, Layer = x.t.Layer }).ToList();
            if (list.Count == 0) throw new ArgumentException("El corte debe tener al menos un vértice (use Borrar corte).");
            prof.Points.Clear();
            prof.Points.AddRange(list);
            return c;
        }

        /// <summary>Borra un vértice; si el corte se queda sin vértices, se borra también.</summary>
        public static TraDocument DeleteVertex(TraDocument doc, double pk, int index)
        {
            var c = CrossEdit.Clone(doc);
            var prof = Find(c, pk);
            if (prof == null || index < 0 || index >= prof.Points.Count) throw new ArgumentException("No existe ese vértice.");
            prof.Points.RemoveAt(index);
            if (prof.Points.Count == 0) c.Profiles.Remove(prof);
            return c;
        }

        /// <summary>Borra el corte de un PK.</summary>
        public static TraDocument DeleteProfile(TraDocument doc, double pk)
        {
            var c = CrossEdit.Clone(doc);
            var prof = Find(c, pk);
            if (prof == null) throw new ArgumentException("No existe un corte en ese P.K.");
            c.Profiles.Remove(prof);
            return c;
        }

        /// <summary>Texto de una fila como la lista de el programa de referencia: P.K., distancia y cota con 3 decimales y código.</summary>
        public static string Describe(ManualRow r)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return r.Pk.ToString("0.000", inv) + "  " + r.Offset.ToString("0.000", inv) + "  " + r.Elevation.ToString("0.000", inv) + (string.IsNullOrEmpty(r.Code) ? "" : "  " + r.Code);
        }
    }
}
