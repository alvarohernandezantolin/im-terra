using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Pruebas de las capas de firme, el catálogo y la medición de capas (spec 032b1). Oráculos de el programa de referencia en <c>_pruebas\firmes_032b</c> (§49).</summary>
    static partial class Program
    {
        static string F032(string file) { return Pruebas25(Path.Combine("firmes_032b", file)); }

        /// <summary>Carpeta Config\es\Secciones de REF (variable Iel programa de referencia_SECCIONES o la instalación por defecto); null si no existe.</summary>
        static string REFSecciones()
        {
            string d = Environment.GetEnvironmentVariable("Iel programa de referencia_SECCIONES");
            if (string.IsNullOrWhiteSpace(d)) d = @"C:\Program Files (x86)\el editor del programa de referencia\REF25\Config\es\Secciones";
            return Directory.Exists(d) ? d : null;
        }

        /// <summary>Una fila del fichero de datos de «Medición de Capas de Firme» de el programa de referencia (<c>$$$.fir</c>).</summary>
        sealed class FirRow
        {
            public double Pk, Area, Volume, FactorVolume;
            public string Layer;
        }

        static List<FirRow> ReadFir(string path, out double total)
        {
            var rows = new List<FirRow>();
            total = double.NaN;
            var inv = CultureInfo.InvariantCulture;
            foreach (string raw in File.ReadAllLines(path, System.Text.Encoding.GetEncoding(28591)))
            {
                string l = raw.TrimEnd();
                if (l.Length == 0) continue;
                if (l.StartsWith("Volumen Total", StringComparison.Ordinal)) { total = double.Parse(l.Substring(l.IndexOf(':') + 1).Replace("m3", "").Trim(), inv); continue; }
                string[] t = l.Split('\t');
                if (t.Length < 5) continue;
                rows.Add(new FirRow { Pk = double.Parse(t[0].Trim(), inv), Layer = t[1].Trim(), Area = double.Parse(t[2].Trim(), inv), Volume = double.Parse(t[3].Trim(), inv), FactorVolume = double.Parse(t[4].Trim(), inv) });
            }
            return rows;
        }

        /// <summary>Líneas de la capa CAPASFIRME de un volcado de dibujo: (x0, y0, x1, y1).</summary>
        static List<double[]> ReadLayerLines(string csv)
        {
            var list = new List<double[]>();
            var inv = CultureInfo.InvariantCulture;
            foreach (string l in File.ReadAllLines(csv, System.Text.Encoding.GetEncoding(1252)))
            {
                string[] f = l.Split(';');
                if (f.Length < 5 || f[0] != "LINE" || f[1] != "CAPASFIRME") continue;
                string[] a = f[3].Split(','), b = f[4].Split(',');
                list.Add(new[] { double.Parse(a[0], inv), double.Parse(a[1], inv), double.Parse(b[0], inv), double.Parse(b[1], inv) });
            }
            return list;
        }

        /// <summary>T0.1 (RF-5, RF-6): los oráculos de la 032b1 se leen y tienen las cifras anotadas en §49.</summary>
        static void TestPavementOracleFiles()
        {
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(F032("med_capas_ej10_porPK_defecto.fir"))) return;
                double total;
                var rows = ReadFir(F032("med_capas_ej10_porPK_defecto.fir"), out total);
                Check(rows.Count == 348, "348 filas (116 PK × 3 capas): " + rows.Count);
                Check(rows.Select(r => r.Pk).Distinct().Count() == 116, "116 PK distintos");
                Check(rows.Select(r => r.Layer).Distinct().OrderBy(s => s).SequenceEqual(new[] { "Gravacemento", "Mezcla B.", "Suelocemento" }), "tres capas");
                foreach (var g in rows.GroupBy(r => r.Layer))
                    Check(g.All(r => r.Area == g.First().Area), g.Key + ": superficie constante");
                Check(Math.Abs(rows.First(r => r.Layer == "Mezcla B.").Area - 4.254) < 1e-9 && Math.Abs(rows.First(r => r.Layer == "Gravacemento").Area - 4.818) < 1e-9 && Math.Abs(rows.First(r => r.Layer == "Suelocemento").Area - 5.652) < 1e-9, "superficies 4,254 / 4,818 / 5,652");
                Check(Math.Abs(total - 6387.679) < 1e-6 && Math.Abs(rows.Sum(r => r.Volume) - total) < 0.1, "volumen total 6387,679 (suma de la columna " + rows.Sum(r => r.Volume).ToString("0.000") + ")");
                Check(rows.Where(r => r.Pk == rows.Max(q => q.Pk)).All(r => r.Volume == 0), "el último PK vale 0");
                Check(rows.Select(r => r.Pk).Distinct().Contains(471.673), "PK singular 471,673");
            });
            RunRoadData(() =>
            {
                if (Pruebas25Dir == null || !File.Exists(F032("dib_capas_ej10.csv"))) return;
                var lines = ReadLayerLines(F032("dib_capas_ej10.csv"));
                Check(lines.Count == 24, "24 líneas de CAPASFIRME (3 perfiles × 2 capas × 4 tramos): " + lines.Count);
                var ys = lines.Select(l => Math.Round(l[1], 4)).Distinct().OrderBy(y => y).ToList();
                Check(ys.Count == 6, "seis cotas (dos capas por perfil): " + string.Join(" ", ys));
            });
        }
    }
}
