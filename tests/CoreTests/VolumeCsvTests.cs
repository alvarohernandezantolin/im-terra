using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Cubicación: CSV de resultados y detalle celda a celda (RF-15, RF-16; plan D-14).</summary>
    static partial class Program
    {
        static string VolTempDir()
        {
            string d = Path.Combine(_out, "volumen_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(d);
            return d;
        }

        static void TestVolumeResultsCsv()
        {
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            var b = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 9);
            var o = new VolumeOptions { CutFactor = 2 };
            var r = VolumeEngine.Compute(a, b, o);
            var when = new DateTime(2026, 11, 20, 15, 30, 5);
            string csv = VolumeReport.ToResultsCsv(r, o, "terreno;1.mde", "proyecto \"B\".mde", when);
            var lines = csv.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            Check(lines[0] == "Concepto;Valor;Unidad", "cabecera: " + lines[0]);
            Check(lines.Contains("Volumen en desmonte;200.000;m³"), "desmonte con factor: " + csv);
            Check(lines.Contains("Volumen en terraplén;0.000;m³") && lines.Contains("Diferencia (desmonte - terraplén);200.000;m³"), "terraplén y diferencia");
            Check(lines.Contains("Área en desmonte;100.000;m²") && lines.Contains("Área sin volumen;0.000;m²"), "áreas");
            Check(lines.Contains("Volumen de tierra vegetal;0.000;m³"), "tierra vegetal");
            Check(lines.Contains("Fecha;2026-11-20 15:30:05;"), "fecha");
            Check(lines.Contains("Superficie 1;\"terreno;1.mde\";") && lines.Contains("Superficie 2;\"proyecto \"\"B\"\".mde\";"), "campos con ; o comillas entrecomillados: " + csv);
            Check(lines.Contains("Factor de desmonte;2.000;") && lines.Contains("Diferencia mínima de cotas;0.010;m"), "parámetros");
            Check(lines.Contains("Dimensión de celda;1.000;m") && lines.Contains("Método;Mallas;"), "método y celda");
            Check(VolWithCulture("es-ES", () => VolumeReport.ToResultsCsv(r, o, "terreno;1.mde", "proyecto \"B\".mde", when)) == csv, "misma salida con es-ES");

            // Escritura: UTF-8 con BOM, atómica y sin sobrescribir por defecto
            string dir = VolTempDir();
            string path = Path.Combine(dir, "resultado.csv");
            VolumeReport.WriteResultsCsv(path, r, o, "a", "b", when, false);
            byte[] bytes = File.ReadAllBytes(path);
            Check(bytes.Length > 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "UTF-8 con BOM");
            Check(Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).StartsWith("Concepto;Valor;Unidad"), "contenido");
            try { VolumeReport.WriteResultsCsv(path, r, o, "a", "b", when, false); throw new Exception("debía negarse a sobrescribir"); }
            catch (IOException) { }
            VolumeReport.WriteResultsCsv(path, r, o, "a", "b", when, true);
            Check(Directory.GetFiles(dir).Length == 1, "no quedan temporales: " + string.Join(", ", Directory.GetFiles(dir)));
        }

        static void TestVolumeDetailCsv()
        {
            var a = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10 + 0.1 * (x - 5));
            var b = VolGrid(11, 11, 0, 11, 1, 1, (x, y) => 10);
            string dir = VolTempDir();
            string path = Path.Combine(dir, "detalle.csv");

            // Solo las celdas con volumen (90 de 100: 10 quedan «sin volumen»)
            VolumeResult r;
            using (var w = new VolumeDetailCsv(path, false, false))
            {
                Check(!File.Exists(path), "el fichero final no existe hasta confirmar");
                r = VolumeEngine.Compute(a, b, new VolumeOptions(), w.Add);
                Check(w.Rows == 90, "filas con volumen: " + w.Rows);
                w.Commit();
            }
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            Check(lines[0] == "X;Y;Cota 1;Cota 2;Diferencia;Desmonte;Terraplén", "cabecera: " + lines[0]);
            Check(lines.Length == 91, "91 líneas (cabecera + 90): " + lines.Length);
            double cut = 0, fill = 0;
            foreach (string l in lines.Skip(1))
            {
                string[] f = l.Split(';');
                Check(f.Length == 7, "7 columnas: " + l);
                double dz = double.Parse(f[4], CultureInfo.InvariantCulture), d = double.Parse(f[5], CultureInfo.InvariantCulture), t = double.Parse(f[6], CultureInfo.InvariantCulture);
                cut += d; fill += t;
                Check((d > 0) != (t > 0) && d >= 0 && t >= 0, "cada fila es desmonte o terraplén: " + l);
                Check(Math.Abs(dz) > 0.0099, "Δ no es «sin volumen»: " + l);
            }
            VolNear(cut, r.Cut, 1e-3, "suma del detalle = desmonte"); VolNear(fill, r.Fill, 1e-3, "suma del detalle = terraplén");
            Check(lines[1].StartsWith("1.000;10.000;"), "centro de la primera celda: " + lines[1]);
            byte[] raw = File.ReadAllBytes(path);
            Check(raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF, "UTF-8 con BOM");

            // Con todas las celdas (incluidas las «sin volumen»)
            string all = Path.Combine(dir, "todas.csv");
            using (var w = new VolumeDetailCsv(all, true, false))
            {
                VolumeEngine.Compute(a, b, new VolumeOptions(), w.Add);
                Check(w.Rows == 100, "con todas las celdas: " + w.Rows);
                w.Commit();
            }
            Check(File.ReadAllLines(all).Length == 101, "101 líneas");

            // Sobrescribir: negarse desde el principio; permitirlo con la opción; liberar sin confirmar no deja nada
            try { new VolumeDetailCsv(path, false, false).Dispose(); throw new Exception("debía negarse"); }
            catch (IOException) { }
            using (var w = new VolumeDetailCsv(path, false, true)) { w.Commit(); }
            Check(File.ReadAllLines(path).Length == 1, "reemplazado por un fichero solo con la cabecera");
            string never = Path.Combine(dir, "nunca.csv");
            using (var w = new VolumeDetailCsv(never, false, false)) { VolumeEngine.Compute(a, b, new VolumeOptions(), w.Add); }
            Check(!File.Exists(never), "sin Commit no se crea el fichero");
            Check(Directory.GetFiles(dir).All(f => !f.EndsWith(".tmp")), "no quedan temporales: " + string.Join(", ", Directory.GetFiles(dir)));
        }

        static void TestVolumeDetailCsvExample()
        {
            // Ejemplo03, celda 0,5 m: el detalle tiene una fila por cada cara del mapa de el programa de referencia (2 971 + 20 073)
            var a = VolExampleMde("topograficoInicial.MDE");
            var b = VolExampleMde("topograficoFinal.MDE");
            string path = Path.Combine(VolTempDir(), "detalle_ejemplo03.csv");
            using (var w = new VolumeDetailCsv(path, false, false))
            {
                VolumeEngine.Compute(a, b, new VolumeOptions(), w.Add);
                Check(w.Rows == 2971 + 20073, "filas del detalle: " + w.Rows);
                w.Commit();
            }
            Check(File.ReadAllLines(path).Length == 1 + 2971 + 20073, "líneas del fichero");
        }
    }
}
