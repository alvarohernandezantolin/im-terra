using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.ExecutedProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la obra ejecutada de la spec 040 (<c>ITPRUEBAOBRA</c>): con el eje, la rasante y los transversales de Ejemplo10 y los estados del terreno del 0, 50 y 100 %
    /// (<c>ITCP_PRUEBAS25\obra_040</c>) y una sección con la plataforma de Ejemplo10, ejecuta la misma rutina que <c>ITOBRAEJECUTADA</c> (superficies y volúmenes, capa rasante y subrasante,
    /// texto y CSV), comprueba los ficheros de salida, los mensajes de error y la vista previa (PNG). El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>obra_probe.txt</c>).
    /// </summary>
    public class ExecutedProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [CommandMethod("ITCP", "ITPRUEBAOBRA", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "obra_040");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_obra_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            int bad = 0;
            try
            {
                if (src == null || !File.Exists(Path.Combine(src, "firme.EJE")) || !File.Exists(Path.Combine(src, "firme.TRA")) || !File.Exists(Path.Combine(src, "estado50.TRA"))) { sb.AppendLine("OMITIDO No están los ficheros de Ejemplo10 en ITCP_PRUEBAS25\\obra_040."); return; }
                Directory.CreateDirectory(tmp);
                foreach (string e in new[] { "EJE", "RAS", "TRA" }) File.Copy(Path.Combine(src, "firme." + e), Path.Combine(tmp, "firme." + e));
                foreach (string f in new[] { "estado50.TRA", "mod_tierra.TRA" }) File.Copy(Path.Combine(src, f), Path.Combine(tmp, f));

                // Sección de Ejemplo10
                var opt = new RoadSectionSettings().Plan;
                opt.LeftVectors = "C 12.0227 0"; opt.RightVectors = "C 8.9492 0";
                opt.FirmThickness = 0.67; opt.FirmRatio = 1.5; opt.SubgradePercent = 0;
                opt.CutSlopes = "0:0.5"; opt.FillSlopes = "0:1.5";
                opt.DitchLeft = "0.8135:-0.6325; 1.8079:0.1807";
                string itsec = Path.Combine(tmp, "firme.ITSEC");
                SectionFile.Write(itsec, opt.BuildSection());
                string itseg = Path.Combine(tmp, "firme.ITSEG");
                SegmentText.Write(itseg, SegmentFiles.FromFiles("firme", tmp, new Dictionary<SegmentComponentKind, string>
                {
                    { SegmentComponentKind.Eje, Path.Combine(tmp, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(tmp, "firme.RAS") },
                    { SegmentComponentKind.Seccion, itsec }, { SegmentComponentKind.Transversales, Path.Combine(tmp, "firme.TRA") }
                }));
                string original = Path.Combine(tmp, "firme.TRA"), half = Path.Combine(tmp, "estado50.TRA"), full = Path.Combine(tmp, "mod_tierra.TRA");

                // Listado de superficies con el estado del 50 %, texto y CSV
                string txt = Path.Combine(tmp, "obra.txt"), csv = Path.Combine(tmp, "obra.csv");
                ExecutedTable t50;
                string m1 = ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg, ActualFile = half, Interval = 5, CutFactor = 1.1, FillFactor = 0.9, OutputFile = txt }, out t50);
                Check(sb, ref bad, "Superficies del 50 %: 116 PK y porcentaje intermedio", t50.Rows.Count == 116 && t50.Percent > 30 && t50.Percent < 70 && t50.CutDone > 0 && t50.FillDone > 0, m1.Split('\n')[0] + " / " + m1.Split('\n')[3].Trim());
                string[] lines = File.ReadAllLines(txt);
                string oracleSup = Path.Combine(src, "obra_sup_e50.txt");
                Check(sb, ref bad, "El texto tiene el título y la cabecera de columnas del listado de el programa de referencia", lines[0].Contains("Obra Ejecutada - Listado de Superficies") && (!File.Exists(oracleSup) || lines[1].Trim().Split(' ').Where(x => x.Length > 0).SequenceEqual(File.ReadAllLines(oracleSup)[1].Trim().Split(' ').Where(x => x.Length > 0))), lines[1].Trim());
                Check(sb, ref bad, "El texto termina con los totales de desmonte, terraplén y total", File.ReadAllText(txt).Contains("Porcentaje total Ejecutado") && File.ReadAllText(txt).Contains("Terraplén. Por Ejecutar"), "");
                ExecutedTable tcsv;
                ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg, ActualFile = half, Interval = 5, OutputFile = csv }, out tcsv);
                Check(sb, ref bad, "CSV: cabecera, 116 PK y 9 totales", File.ReadAllLines(csv).Length == 1 + 116 + 9, File.ReadAllLines(csv)[0]);

                // Los extremos: terreno original = nada ejecutado; terreno modificado = casi todo
                ExecutedTable t0, t100;
                ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg, ActualFile = original, Interval = 5, CutFactor = 1.1, FillFactor = 0.9 }, out t0);
                ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg, ActualFile = full, Interval = 5, CutFactor = 1.1, FillFactor = 0.9 }, out t100);
                Check(sb, ref bad, "Estado igual al terreno original: 0 % ejecutado", t0.Done == 0 && t0.Percent == 0 && t0.Missing > 0, t0.Missing.ToString("0.0", Inv) + " m² por ejecutar");
                Check(sb, ref bad, "Estado modificado (100 %): más del 90 % ejecutado y más que el 50 %", t100.Percent > 90 && t100.Percent > t50.Percent, t100.Percent.ToString("0.00", Inv) + " %");

                // Volúmenes
                string volTxt = Path.Combine(tmp, "volumenes.txt");
                ExecutedTable v50;
                string m2 = ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg, ActualFile = half, Interval = 5, CutFactor = 1.1, FillFactor = 0.9, Kind = TipoListadoObra.Volumenes, OutputFile = volTxt }, out v50);
                Check(sb, ref bad, "Volúmenes del 50 %: 115 tramos, título y columna Total a 0", v50.Rows.Count == 115 && v50.Volumes && v50.Rows.All(r => r.CutTotal == 0 && r.FillTotal == 0) && File.ReadAllLines(volTxt)[0].Contains("Listado de Volúmenes"), m2.Split('\n')[0]);
                Check(sb, ref bad, "Volumen ejecutado y por ejecutar de desmonte y terraplén mayores que cero", v50.CutDone > 0 && v50.CutMissing > 0 && v50.FillDone > 0 && v50.FillMissing > 0, v50.CutDone.ToString("0.0", Inv) + " y " + v50.CutMissing.ToString("0.0", Inv) + " m³ de desmonte");

                // Capa de subrasante e intervalo de PK
                ExecutedTable ts;
                ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg, ActualFile = half, Interval = 5, Layer = CapaMedicion.Subrasante }, out ts);
                ExecutedTable tr;
                ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg, ActualFile = half, Interval = 5, Layer = CapaMedicion.Rasante }, out tr);
                Check(sb, ref bad, "Capa de subrasante: el desmonte total difiere del de la rasante", Math.Abs((ts.CutDone + ts.CutMissing) - (tr.CutDone + tr.CutMissing)) > 1e-3, ((ts.CutDone + ts.CutMissing)).ToString("0.0", Inv) + " frente a " + (tr.CutDone + tr.CutMissing).ToString("0.0", Inv));
                ExecutedTable part;
                ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg, ActualFile = half, PkStart = 100, PkEnd = 200, Interval = 10, Singular = false }, out part);
                Check(sb, ref bad, "Intervalo de PK de 100 a 200 cada 10: 11 filas", part.Rows.Count == 11, "");

                // Estado actual con menos PK: se interpola con aviso
                var doc = TraFile.Read(half);
                var sparse = new TraDocument();
                for (int i = 0; i < doc.Profiles.Count; i++) if (i % 4 == 0 || i == doc.Profiles.Count - 1) sparse.Profiles.Add(doc.Profiles[i]);
                string sparseFile = Path.Combine(tmp, "disperso.TRA");
                TraFile.Write(sparse, sparseFile, true);
                ExecutedTable tsp;
                string m3 = ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg, ActualFile = sparseFile, Interval = 5, CutFactor = 1.1, FillFactor = 0.9 }, out tsp);
                Check(sb, ref bad, "Estado con la cuarta parte de los PK: interpola con aviso y el porcentaje es parecido", m3.Contains("se interpola") && Math.Abs(tsp.Percent - t50.Percent) < 10, tsp.Percent.ToString("0.00", Inv) + " frente a " + t50.Percent.ToString("0.00", Inv));

                // Errores
                bool e1 = false, e2 = false, e3 = false, e4 = false;
                try { ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg }, out tcsv); } catch (FormatException ex) { e1 = ex.Message.Contains("estado actual"); }
                Check(sb, ref bad, "Sin .TRA del estado actual: mensaje claro", e1, "");
                var shortDoc = new TraDocument(); foreach (var p in doc.Profiles.Where(p => p.Pk <= 100)) shortDoc.Profiles.Add(p);
                string shortFile = Path.Combine(tmp, "corto.TRA");
                TraFile.Write(shortDoc, shortFile, true);
                try { ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg, ActualFile = shortFile }, out tcsv); } catch (InvalidOperationException ex) { e2 = ex.Message.Contains("no cubren"); }
                Check(sb, ref bad, "Estado que no cubre el segmento: «no cubren el P.K.»", e2, "");
                try { ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = Path.Combine(tmp, "noexiste.ITSEG"), ActualFile = half }, out tcsv); } catch (System.Exception ex) { e3 = ex is FileNotFoundException || ex is ArgumentException || ex is IOException; }
                Check(sb, ref bad, "Segmento que no existe: error claro", e3, "");
                try { ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg, ActualFile = half, PkStart = 400, PkEnd = 300 }, out tcsv); } catch (ArgumentException ex) { e4 = ex.Message.Contains("P.K. final"); }
                Check(sb, ref bad, "Rango de P.K. invertido: mensaje claro", e4, "");

                // Ajustes y vista previa
                var st = AppSettings.Current.ObraEjecutada;
                var copy = AppSettings.Clone(st);
                Check(sb, ref bad, "Ajustes: la sección ObraEjecutada se copia", st != null && copy.Executed != null && copy.Executed.MinArea == st.Executed.MinArea, "");
                string png = Path.Combine(outDir, "obra_preview_ExecutedCadOptions.png");
                bool okp = false;
                try
                {
                    var pv = Previews.For(typeof(ExecutedCadOptions));
                    using (var bmp = new System.Drawing.Bitmap(560, 420))
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), new ExecutedCadOptions { CutFactor = 1.1, FillFactor = 0.9 });
                        bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    okp = File.Exists(png);
                }
                catch (System.Exception ex) { sb.AppendLine("  " + ex.Message); }
                Check(sb, ref bad, "Vista previa de ExecutedCadOptions", okp, png);
                Check(sb, ref bad, "El comando está en la tabla de comandos del menú", CommandTable.Panels.SelectMany(p => p.Buttons).Any(b => string.Equals(b.Cmd, "ITOBRAEJECUTADA", StringComparison.OrdinalIgnoreCase)), "");
            }
            catch (System.Exception ex)
            {
                sb.AppendLine("FALLO excepción: " + ex);
                bad++;
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "obra_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
