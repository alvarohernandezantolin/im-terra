using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Parámetros del algoritmo de peraltes (cabecera <c>@…</c> de las tablas de el programa de referencia y configuración).</summary>
    public sealed class PeralParameters
    {
        /// <summary>Bombeo (%, positivo).</summary>
        public double Bombeo = 2;
        /// <summary>Incremento L0 (m): longitud de la transición del bombeo a 0 % (y de 0 % al bombeo contrario).</summary>
        public double IncL0 = 8;
        /// <summary>Longitud mínima de bombeo y de la meseta de peralte pleno (m).</summary>
        public double LongMinBombeo = 8;
        /// <summary>Longitud mínima de peralte máximo (m).</summary>
        public double LongMinMaxPer = 16;
    }

    /// <summary>Tabla de peraltes de el programa de referencia (<c>Config\es\peraltes\*.dat</c>): filas velocidad · radio · peralte (%) y parámetros <c>@…</c>.</summary>
    public sealed class PeralTable
    {
        public string Name = "";
        public readonly PeralParameters Parameters = new PeralParameters();
        public bool HasParameters;
        /// <summary>Filas por velocidad, con radios crecientes.</summary>
        public readonly SortedDictionary<double, List<double[]>> BySpeed = new SortedDictionary<double, List<double[]>>();

        public static PeralTable Read(string path) { return Parse(RoadText.ReadAllText(path), path); }

        public static PeralTable Parse(string text, string fileName)
        {
            var t = new PeralTable();
            foreach (string raw in RoadText.SplitLines(text))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (line[0] == '*') { if (t.Name.Length == 0) t.Name = line.Substring(1).Trim(); continue; }
                if (line[0] == '@')
                {
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    string key = line.Substring(1, eq - 1).Trim(), val = line.Substring(eq + 1).Trim();
                    double v;
                    if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) continue; // las longitudes de transición son expresiones
                    switch (key)
                    {
                        case "PeralteBombeo": t.Parameters.Bombeo = v; t.HasParameters = true; break;
                        case "IncL0": t.Parameters.IncL0 = v; t.HasParameters = true; break;
                        case "LongMinBombeo": t.Parameters.LongMinBombeo = v; t.HasParameters = true; break;
                        case "LongMinMaxPer": t.Parameters.LongMinMaxPer = v; t.HasParameters = true; break;
                    }
                    continue;
                }
                string[] f = RoadText.Tokenize(line);
                double a, b, c;
                if (f.Length < 3 || !RoadText.TryParseNumber(f[0], out a) || !RoadText.TryParseNumber(f[1], out b) || !RoadText.TryParseNumber(f[2], out c))
                    throw new RoadFormatException(fileName, 0, "fila no válida en la tabla de peraltes: «" + line + "»");
                List<double[]> rows;
                if (!t.BySpeed.TryGetValue(a, out rows)) t.BySpeed[a] = rows = new List<double[]>();
                rows.Add(new[] { b, c });
            }
            if (t.BySpeed.Count == 0) throw new RoadFormatException(fileName, 0, "la tabla de peraltes no tiene filas");
            foreach (var rows in t.BySpeed.Values) rows.Sort((x, y) => x[0].CompareTo(y[0]));
            return t;
        }

        public IList<double> Speeds { get { return new List<double>(BySpeed.Keys); } }

        /// <summary>Peralte pleno (%) para una velocidad y un radio (interpolación lineal; por encima del último radio, el último valor).</summary>
        /// <exception cref="ArgumentException">Velocidad que no está en la tabla o radio menor que el primero.</exception>
        public double Peralte(double speed, double radius)
        {
            List<double[]> rows;
            if (!BySpeed.TryGetValue(speed, out rows)) throw new ArgumentException("El peralte no se puede generar a partir de la tabla seleccionada: no tiene la velocidad " + speed.ToString("0.###", CultureInfo.InvariantCulture) + " km/h.");
            double a = Math.Abs(radius);
            if (a < rows[0][0] - 1e-9) throw new ArgumentException("ERROR: Radio del peralte incorrecto (" + a.ToString("0.###", CultureInfo.InvariantCulture) + " m: la tabla empieza en " + rows[0][0].ToString("0.###", CultureInfo.InvariantCulture) + " m).");
            return Interpolate(rows, a);
        }

        internal static double Interpolate(List<double[]> rows, double a)
        {
            if (a >= rows[rows.Count - 1][0]) return rows[rows.Count - 1][1];
            for (int i = 0; i + 1 < rows.Count; i++)
                if (a <= rows[i + 1][0])
                {
                    double r0 = rows[i][0], r1 = rows[i + 1][0];
                    return r1 - r0 < 1e-12 ? rows[i + 1][1] : rows[i][1] + (rows[i + 1][1] - rows[i][1]) * (a - r0) / (r1 - r0);
                }
            return rows[rows.Count - 1][1];
        }
    }

    /// <summary>Tabla de sobreancho de un vehículo (<c>Config\es\sobreanchos\ES-*.tsb</c>): filas velocidad · radio · sobreancho (m).</summary>
    public sealed class SobTable
    {
        public string Name = "";
        public readonly SortedDictionary<double, List<double[]>> BySpeed = new SortedDictionary<double, List<double[]>>();

        public static SobTable Read(string path) { return Parse(RoadText.ReadAllText(path), path); }

        public static SobTable Parse(string text, string fileName)
        {
            var t = new SobTable();
            foreach (string raw in RoadText.SplitLines(text))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                if (line[0] == '*') { if (t.Name.Length == 0) t.Name = line.Substring(1).Trim(); continue; }
                string[] f = RoadText.Tokenize(line);
                double a, b, c;
                if (f.Length < 3 || !RoadText.TryParseNumber(f[0], out a) || !RoadText.TryParseNumber(f[1], out b) || !RoadText.TryParseNumber(f[2], out c))
                    throw new RoadFormatException(fileName, 0, "fila no válida en la tabla de sobreanchos: «" + line + "»");
                List<double[]> rows;
                if (!t.BySpeed.TryGetValue(a, out rows)) t.BySpeed[a] = rows = new List<double[]>();
                rows.Add(new[] { b, c });
            }
            if (t.BySpeed.Count == 0) throw new RoadFormatException(fileName, 0, "la tabla de sobreanchos no tiene filas");
            foreach (var rows in t.BySpeed.Values) rows.Sort((x, y) => x[0].CompareTo(y[0]));
            return t;
        }

        /// <summary>Radio máximo de aplicación del sobreancho (m), de la configuración de el programa de referencia.</summary>
        public const double MaxRadius = 250;

        /// <summary>Sobreancho pleno (m) para una velocidad y un radio; 0 si el radio pasa de 250 m.</summary>
        /// <exception cref="ArgumentException">Velocidad que no está en la tabla.</exception>
        public double Value(double speed, double radius)
        {
            List<double[]> rows;
            if (!BySpeed.TryGetValue(speed, out rows)) throw new ArgumentException("La tabla de sobreanchos no tiene la velocidad " + speed.ToString("0.###", CultureInfo.InvariantCulture) + " km/h.");
            double a = Math.Abs(radius);
            if (a > MaxRadius) return 0;
            if (a <= rows[0][0]) return rows[0][1];
            return PeralTable.Interpolate(rows, a);
        }
    }
}
