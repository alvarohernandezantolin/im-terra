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

[assembly: CommandClass(typeof(IMTerra.Cad.CertificationProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la certificación rápida de la spec 041 (<c>ITPRUEBACERT</c>): con el eje, la rasante y los transversales de Ejemplo10 y los puntos sobre el eje sacados del estado del 50 %
    /// (<c>ITCP_PRUEBAS25\cert_041</c>) y una sección con la plataforma de Ejemplo10, ejecuta la misma rutina que <c>ITCERTRAPIDA</c> (superficies y volúmenes, capa rasante y subrasante, texto, CSV y
    /// estado estimado como <c>.TRA</c>, encadenado con <c>ITOBRAEJECUTADA</c>), comprueba los ficheros de salida, los mensajes de error y la vista previa (PNG). El informe va a <c>ITCP_PRUEBA_SALIDA</c>
    /// (<c>cert_probe.txt</c>).
    /// </summary>
    public class CertificationProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [CommandMethod("ITCP", "ITPRUEBACERT", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "cert_041");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_cert_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            int bad = 0;
            try
            {
                if (src == null || !File.Exists(Path.Combine(src, "firme.EJE")) || !File.Exists(Path.Combine(src, "firme.TRA")) || !File.Exists(Path.Combine(src, "ptsC_eje_e50.PUN"))) { sb.AppendLine("OMITIDO No están los ficheros de Ejemplo10 en ITCP_PRUEBAS25\\cert_041."); return; }
                Directory.CreateDirectory(tmp);
                foreach (string e in new[] { "EJE", "RAS", "TRA" }) File.Copy(Path.Combine(src, "firme." + e), Path.Combine(tmp, "firme." + e));
                string pun = Path.Combine(tmp, "ptsC_eje_e50.PUN");
                File.Copy(Path.Combine(src, "ptsC_eje_e50.PUN"), pun);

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

                // Listado de superficies de 100 a 200, texto, CSV y estado estimado
                string txt = Path.Combine(tmp, "cert.txt"), csv = Path.Combine(tmp, "cert.csv"), state = Path.Combine(tmp, "estado_estimado.TRA");
                ExecutedTable t;
                string m1 = CertificationCommands.Run(new CertificationCadOptions { SegmentFile = itseg, PointsFile = pun, PkStart = 100, PkEnd = 200, Interval = 5, CutFactor = 1.1, FillFactor = 0.9, OutputFile = txt, StateFile = state }, out t);
                Check(sb, ref bad, "Superficies de 100 a 200: filas con cotas, desmonte y terraplén ejecutados y porcentaje intermedio", t.Levels && t.Rows.Count >= 21 && t.CutDone > 0 && t.FillDone > 0 && t.Percent > 20 && t.Percent < 100, m1.Split('\n')[0] + " / " + m1.Split('\n')[3].Trim());
                string[] lines = File.ReadAllLines(txt);
                string oracleSup = Path.Combine(src, "cert_sup_C.txt");
                Check(sb, ref bad, "El texto tiene el título y la cabecera de columnas del listado de el programa de referencia", lines[0].Contains("Cubicación Rápida - Listado de Superficies") && (!File.Exists(oracleSup) || lines[1].Trim().Split(' ').Where(x => x.Length > 0).SequenceEqual(File.ReadAllLines(oracleSup)[1].Trim().Split(' ').Where(x => x.Length > 0))), lines[1].Trim());
                Check(sb, ref bad, "El texto termina con los totales de desmonte, terraplén y total", File.ReadAllText(txt).Contains("Porcentaje total Ejecutado") && File.ReadAllText(txt).Contains("Terraplén. Por Ejecutar"), "");
                var dd = TraFile.Read(state);
                Check(sb, ref bad, "Estado estimado: .TRA con un perfil por fila", dd.Profiles.Count == t.Rows.Count, dd.Profiles.Count + " perfiles");
                ExecutedTable tcsv;
                CertificationCommands.Run(new CertificationCadOptions { SegmentFile = itseg, PointsFile = pun, PkStart = 100, PkEnd = 200, Interval = 5, OutputFile = csv }, out tcsv);
                Check(sb, ref bad, "CSV: cabecera, una fila por PK y 9 totales", File.ReadAllLines(csv).Length == 1 + tcsv.Rows.Count + 9, File.ReadAllLines(csv)[0]);

                // Encadenado: el estado estimado como estado actual de ITOBRAEJECUTADA
                ExecutedTable chained;
                string m2 = ExecutedCommands.Run(new ExecutedCadOptions { SegmentFile = itseg, ActualFile = state, PkStart = 100, PkEnd = 200, Interval = 5, CutFactor = 1.1, FillFactor = 0.9 }, out chained);
                Check(sb, ref bad, "El estado estimado se usa como estado actual de ITOBRAEJECUTADA con un porcentaje del mismo orden", chained.Percent > 20 && chained.Percent < 100 && Math.Abs(chained.Percent - t.Percent) < 25, chained.Percent.ToString("0.00", Inv) + " % frente a " + t.Percent.ToString("0.00", Inv) + " %");

                // Volúmenes
                string volTxt = Path.Combine(tmp, "volumenes.txt");
                ExecutedTable v;
                string m3 = CertificationCommands.Run(new CertificationCadOptions { SegmentFile = itseg, PointsFile = pun, PkStart = 100, PkEnd = 200, Interval = 5, CutFactor = 1.1, FillFactor = 0.9, Kind = TipoListadoObra.Volumenes, OutputFile = volTxt }, out v);
                Check(sb, ref bad, "Volúmenes: un tramo menos que PK, título y volúmenes ejecutado y por ejecutar", v.Volumes && v.Levels && v.Rows.Count == t.Rows.Count - 1 && File.ReadAllLines(volTxt)[0].Contains("Listado de Volúmenes") && v.CutDone + v.FillDone > 0 && v.FillMissing > 0, m3.Split('\n')[0]);

                // Capa de subrasante
                ExecutedTable ts;
                CertificationCommands.Run(new CertificationCadOptions { SegmentFile = itseg, PointsFile = pun, PkStart = 100, PkEnd = 200, Interval = 5, Layer = CapaMedicion.Subrasante }, out ts);
                ExecutedTable tr;
                CertificationCommands.Run(new CertificationCadOptions { SegmentFile = itseg, PointsFile = pun, PkStart = 100, PkEnd = 200, Interval = 5, Layer = CapaMedicion.Rasante }, out tr);
                Check(sb, ref bad, "Capa de subrasante: el total de terraplén difiere del de la rasante", Math.Abs((ts.FillDone + ts.FillMissing) - (tr.FillDone + tr.FillMissing)) > 1e-3, (ts.FillDone + ts.FillMissing).ToString("0.0", Inv) + " frente a " + (tr.FillDone + tr.FillMissing).ToString("0.0", Inv));

                // Puntos que cubren solo parte: aviso
                string few = Path.Combine(tmp, "pocos.PUN");
                File.WriteAllLines(few, File.ReadAllLines(pun).Take(15));
                ExecutedTable tf;
                string m4 = CertificationCommands.Run(new CertificationCadOptions { SegmentFile = itseg, PointsFile = few, PkStart = 98, PkEnd = 200, Interval = 5 }, out tf);
                Check(sb, ref bad, "Puntos de un tramo: se omiten los PK sin cota medida con aviso", tf.Rows.Count < t.Rows.Count && m4.Contains("quedan fuera de los puntos"), tf.Rows.Count + " filas");

                // Errores
                bool e1 = false, e2 = false, e3 = false, e4 = false, e5 = false;
                try { CertificationCommands.Run(new CertificationCadOptions { SegmentFile = itseg }, out tcsv); } catch (FormatException ex) { e1 = ex.Message.Contains("puntos"); }
                Check(sb, ref bad, "Sin fichero de puntos: mensaje claro", e1, "");
                string far = Path.Combine(tmp, "lejos.PUN");
                File.WriteAllText(far, "1 100 100 50\r\n2 150 150 50\r\n");
                try { CertificationCommands.Run(new CertificationCadOptions { SegmentFile = itseg, PointsFile = far }, out tcsv); } catch (InvalidOperationException ex) { e2 = ex.Message.Contains("Ningún punto"); }
                Check(sb, ref bad, "Puntos lejos del eje: «Ningún punto del fichero sirve»", e2, "");
                try { CertificationCommands.Run(new CertificationCadOptions { SegmentFile = Path.Combine(tmp, "noexiste.ITSEG"), PointsFile = pun }, out tcsv); } catch (System.Exception ex) { e3 = ex is FileNotFoundException || ex is ArgumentException || ex is IOException; }
                Check(sb, ref bad, "Segmento que no existe: error claro", e3, "");
                try { CertificationCommands.Run(new CertificationCadOptions { SegmentFile = itseg, PointsFile = pun, PkStart = 400, PkEnd = 300 }, out tcsv); } catch (ArgumentException ex) { e4 = ex.Message.Contains("P.K. final"); }
                Check(sb, ref bad, "Rango de P.K. invertido: mensaje claro", e4, "");
                try { CertificationCommands.Run(new CertificationCadOptions { SegmentFile = itseg, PointsFile = pun, PkStart = 300, PkEnd = 400 }, out tcsv); } catch (InvalidOperationException ex) { e5 = ex.Message.Contains("no cubren"); }
                Check(sb, ref bad, "Intervalo fuera de los puntos: «no cubren ningún P.K.»", e5, "");

                // Ajustes y vista previa
                var st = AppSettings.Current.CertRapida;
                var copy = AppSettings.Clone(st);
                Check(sb, ref bad, "Ajustes: la sección CertRapida se copia", st != null && copy.Certification != null && copy.Certification.MaxDistance == st.Certification.MaxDistance, "");
                string png = Path.Combine(outDir, "cert_preview_CertificationCadOptions.png");
                bool okp = false;
                try
                {
                    var pv = Previews.For(typeof(CertificationCadOptions));
                    using (var bmp = new System.Drawing.Bitmap(560, 420))
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), new CertificationCadOptions { CutFactor = 1.1, FillFactor = 0.9 });
                        bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    okp = File.Exists(png);
                }
                catch (System.Exception ex) { sb.AppendLine("  " + ex.Message); }
                Check(sb, ref bad, "Vista previa de CertificationCadOptions", okp, png);
                Check(sb, ref bad, "El comando está en la tabla de comandos del menú", CommandTable.Panels.SelectMany(p => p.Buttons).Any(b => string.Equals(b.Cmd, "ITCERTRAPIDA", StringComparison.OrdinalIgnoreCase)), "");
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
                try { File.WriteAllText(Path.Combine(outDir, "cert_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
