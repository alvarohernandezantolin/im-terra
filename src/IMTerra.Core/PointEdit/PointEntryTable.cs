using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Una fila de la «Entrada de puntos»; Z es NaN si se deja vacía.</summary>
    public sealed class PointEntryRow
    {
        public string Name = "", Code = "";
        public int Level;
        public double X, Y, Z = double.NaN;
        /// <summary>El nombre ya está en otra fila o en el dibujo; las coordenadas X Y coinciden (≤ 1 mm) con otra fila o con un punto del dibujo.</summary>
        public bool RepeatedName, RepeatedXY;
    }

    /// <summary>
    /// La tabla de la «Entrada de puntos» (spec 053, RF-5; §69) sin interfaz, como <see cref="CrossManual"/>: filas, nombre siguiente (mayor nombre
    /// numérico del dibujo y de la tabla + 1), validación y marcas de repetidos, que se avisan pero no impiden aceptar (D-5).
    /// </summary>
    public sealed class PointEntryTable
    {
        readonly List<string> _drawingNames;
        readonly List<double[]> _drawingXY;
        public readonly List<PointEntryRow> Rows = new List<PointEntryRow>();
        public double Tolerance = 0.001;

        public PointEntryTable(IEnumerable<string> drawingNames, IEnumerable<double[]> drawingXY = null)
        {
            _drawingNames = drawingNames == null ? new List<string>() : drawingNames.Where(n => !string.IsNullOrEmpty(n)).ToList();
            _drawingXY = drawingXY == null ? new List<double[]>() : drawingXY.ToList();
        }

        /// <summary>Nombre que se propone para la fila siguiente.</summary>
        public string NextName()
        {
            long max = 0;
            foreach (string n in _drawingNames.Concat(Rows.Select(r => r.Name)))
            {
                long v;
                if (PointNames.IsNumeric(n) && n.Length <= 18 && long.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out v) && v > max) max = v;
            }
            return (max + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Lee un número con punto o coma decimal.</summary>
        public static bool TryNumber(string s, out double v)
        {
            v = double.NaN;
            if (string.IsNullOrWhiteSpace(s)) return false;
            return double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v);
        }

        /// <summary>Comprueba y convierte una fila tecleada; en <paramref name="error"/> el motivo si no vale.</summary>
        public static PointEntryRow Parse(string name, string level, string x, string y, string z, string code, out string error)
        {
            error = null;
            var r = new PointEntryRow { Name = (name ?? "").Trim(), Code = (code ?? "").Trim() };
            if (r.Name.Length == 0) { error = "Falta el nombre del punto."; return null; }
            if (string.IsNullOrWhiteSpace(level)) r.Level = 0;
            else
            {
                int lv;
                if (!Levels.TryParse(level, out lv)) { error = "El nivel debe ser de 0 a 4 (o su nombre)."; return null; }
                r.Level = lv;
            }
            if (!TryNumber(x, out r.X)) { error = "La coordenada X no es un número."; return null; }
            if (!TryNumber(y, out r.Y)) { error = "La coordenada Y no es un número."; return null; }
            if (!string.IsNullOrWhiteSpace(z))
            {
                double zz;
                if (!TryNumber(z, out zz)) { error = "La coordenada Z no es un número."; return null; }
                r.Z = zz;
            }
            return r;
        }

        public bool Add(string name, string level, string x, string y, string z, string code, out string error)
        {
            var r = Parse(name, level, x, y, z, code, out error);
            if (r == null) return false;
            Rows.Add(r);
            Mark();
            return true;
        }

        public bool Replace(int index, string name, string level, string x, string y, string z, string code, out string error)
        {
            if (index < 0 || index >= Rows.Count) { error = "No hay esa fila."; return false; }
            var r = Parse(name, level, x, y, z, code, out error);
            if (r == null) return false;
            Rows[index] = r;
            Mark();
            return true;
        }

        public void RemoveAt(int index)
        {
            if (index < 0 || index >= Rows.Count) return;
            Rows.RemoveAt(index);
            Mark();
        }

        /// <summary>Recalcula las marcas de nombres y coordenadas repetidos.</summary>
        public void Mark()
        {
            var drawing = new HashSet<string>(_drawingNames, StringComparer.OrdinalIgnoreCase);
            var count = Rows.GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
            var idx = new NearPointIndex(Tolerance);
            foreach (var p in _drawingXY) if (p != null && p.Length >= 2) idx.Add(p[0], p[1]);
            foreach (var r in Rows) { r.RepeatedName = count[r.Name] > 1 || drawing.Contains(r.Name); r.RepeatedXY = idx.Contains(r.X, r.Y); }
            // Coordenadas repetidas entre filas: se marcan todas las del grupo
            for (int i = 0; i < Rows.Count; i++)
                for (int j = i + 1; j < Rows.Count; j++)
                {
                    double dx = Rows[i].X - Rows[j].X, dy = Rows[i].Y - Rows[j].Y;
                    if (dx * dx + dy * dy <= Tolerance * Tolerance) { Rows[i].RepeatedXY = true; Rows[j].RepeatedXY = true; }
                }
        }

        /// <summary>Los avisos que se dan al aceptar (no impiden crear los puntos).</summary>
        public List<string> Warnings()
        {
            var w = new List<string>();
            var names = Rows.Where(r => r.RepeatedName).Select(r => r.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (names.Count > 0) w.Add("Nombres repetidos (en la tabla o en el dibujo): " + string.Join(", ", names.Take(10)) + (names.Count > 10 ? "…" : "") + ".");
            var xy = Rows.Where(r => r.RepeatedXY).Select(r => r.Name).ToList();
            if (xy.Count > 0) w.Add("Puntos con las mismas coordenadas X Y que otros: " + string.Join(", ", xy.Take(10)) + (xy.Count > 10 ? "…" : "") + ".");
            return w;
        }

        /// <summary>Los puntos que se crean al aceptar.</summary>
        public List<EditPoint> ToPoints(string layer)
        {
            return Rows.Select(r => new EditPoint { Name = r.Name, X = r.X, Y = r.Y, Z = r.Z, Code = r.Code, Level = Levels.Normalize(r.Level), Layer = layer ?? "" }).ToList();
        }
    }
}
