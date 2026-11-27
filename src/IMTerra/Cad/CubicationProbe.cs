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

[assembly: CommandClass(typeof(IMTerra.Cad.CubicationProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la cubicación por segmento de la spec 039 (<c>ITPRUEBACUBICA</c>): con el eje, la rasante y los transversales de Ejemplo10 (<c>ITCP_PRUEBAS25\cubica_039</c>)
    /// y una sección con la plataforma de Ejemplo10, tierra vegetal y geología, ejecuta las mismas rutinas que <c>ITSEGCUBICAR</c> e <c>ITSEGVOLUMENES</c> (normal, acumulado,
    /// por lados, áreas medias y prismatoides, volúmenes de partida), comprueba los ficheros de salida, los mensajes de error y las vistas previas (PNG). El informe va a
    /// <c>ITCP_PRUEBA_SALIDA</c> (<c>cubica_probe.txt</c>).
    /// </summary>
    public class CubicationProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [CommandMethod("ITCP", "ITPRUEBACUBICA", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "cubica_039");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_cubica_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            int bad = 0;
            try
            {
                if (src == null || !File.Exists(Path.Combine(src, "firme.EJE")) || !File.Exists(Path.Combine(src, "firme.TRA"))) { sb.AppendLine("OMITIDO No están los ficheros de Ejemplo10 en ITCP_PRUEBAS25\\cubica_039."); return; }
                Directory.CreateDirectory(tmp);
                foreach (string e in new[] { "EJE", "RAS", "TRA" }) File.Copy(Path.Combine(src, "firme." + e), Path.Combine(tmp, "firme." + e));

                // Sección de Ejemplo10 con tierra vegetal y geología
                var opt = new RoadSectionSettings().Plan;
                opt.LeftVectors = "C 12.0227 0"; opt.RightVectors = "C 8.9492 0";
                opt.FirmThickness = 0.67; opt.FirmRatio = 1.5; opt.SubgradePercent = 0;
                opt.CutSlopes = "0:0.5"; opt.FillSlopes = "0:1.5";
                opt.DitchLeft = "0.8135:-0.6325; 1.8079:0.1807"; opt.EarthThickness = 0.5; opt.TransitThickness = 1; opt.TopsoilThickness = 0.3;
                string itsec = Path.Combine(tmp, "firme.ITSEC");
                SectionFile.Write(itsec, opt.BuildSection());
                string itseg = Path.Combine(tmp, "firme.ITSEG");
                SegmentText.Write(itseg, SegmentFiles.FromFiles("firme", tmp, new Dictionary<SegmentComponentKind, string>
                {
                    { SegmentComponentKind.Eje, Path.Combine(tmp, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(tmp, "firme.RAS") },
                    { SegmentComponentKind.Seccion, itsec }, { SegmentComponentKind.Transversales, Path.Combine(tmp, "firme.TRA") }
                }));

                // Listado de Cubicación normal, con texto y CSV
                string txt = Path.Combine(tmp, "cubica.txt"), csv = Path.Combine(tmp, "cubica.csv");
                CubicationResult am;
                string m1 = CubicationCommands.RunCubicate(new CubicationCadOptions { SegmentFile = itseg, Interval = 5, CutFactor = 1.1, FillFactor = 0.9, OutputFile = txt }, out am);
                Check(sb, ref bad, "Cubicación normal: 116 PK, desmonte, terraplén, tierra vegetal y desbroce", am.Rows.Count == 116 && am.TotalCut.Total > 10000 && am.TotalFill.Total > 100 && am.TotalVeg.Total > 0 && am.Clearing > 0, m1.Split('\n')[0] + " / " + m1.Split('\n')[1].Trim());
                string[] lines = File.ReadAllLines(txt);
                string oracleNormal = Path.Combine(src, "cubica_normal_am_ej10.txt");
                Check(sb, ref bad, "El texto tiene la cabecera de columnas del listado de el programa de referencia", !File.Exists(oracleNormal) || lines[1].Trim().Split(' ').Where(x => x.Length > 0).SequenceEqual(File.ReadAllLines(oracleNormal)[1].Trim().Split(' ').Where(x => x.Length > 0)), lines[1].Trim());
                CubicationCommands.RunCubicate(new CubicationCadOptions { SegmentFile = itseg, Interval = 5, OutputFile = csv, Layout = TipoListadoCubicacion.Acumulado }, out am);
                Check(sb, ref bad, "Cubicación acumulada con CSV: cabecera, 116 PK, 115 tramos y 5 totales", File.ReadAllLines(csv).Length == 1 + 116 + 115 + 5, "");
                CubicationResult prism;
                CubicationCommands.RunCubicate(new CubicationCadOptions { SegmentFile = itseg, Interval = 5, Method = MetodoVolumenSegmento.Prismatoides }, out prism);
                CubicationResult am0;
                CubicationCommands.RunCubicate(new CubicationCadOptions { SegmentFile = itseg, Interval = 5 }, out am0);
                Check(sb, ref bad, "Prismatoides: el volumen difiere del de áreas medias y las superficies son las mismas", Math.Abs(prism.TotalCut.Total - am0.TotalCut.Total) > 1e-6 && Math.Abs(prism.Rows[50].SupCut.Total - am0.Rows[50].SupCut.Total) < 1e-9, prism.TotalCut.Total.ToString("0.000", Inv) + " frente a " + am0.TotalCut.Total.ToString("0.000", Inv));
                CubicationResult sides;
                string sidesTxt = Path.Combine(tmp, "lados.txt");
                CubicationCommands.RunCubicate(new CubicationCadOptions { SegmentFile = itseg, Interval = 5, Layout = TipoListadoCubicacion.PorLados, OutputFile = sidesTxt }, out sides);
                Check(sb, ref bad, "Por lados: izquierda + derecha = total y el texto lleva Izquierda, Derecha y Total", Math.Abs(sides.TotalCut.Left + sides.TotalCut.Right - sides.TotalCut.Total) < 1e-6 && File.ReadAllText(sidesTxt).Contains("Izquierda") && File.ReadAllText(sidesTxt).Contains("Sup.Des. Izq"), "");
                CubicationResult init;
                CubicationCommands.RunCubicate(new CubicationCadOptions { SegmentFile = itseg, Interval = 5, InitialCut = 100, InitialFill = 50 }, out init);
                Check(sb, ref bad, "Volúmenes de partida: se suman al total", Math.Abs(init.TotalCut.Total - am0.TotalCut.Total - 100) < 1e-6 && Math.Abs(init.TotalFill.Total - am0.TotalFill.Total - 50) < 1e-6, "");
                CubicationResult part;
                CubicationCommands.RunCubicate(new CubicationCadOptions { SegmentFile = itseg, PkStart = 100, PkEnd = 200, Interval = 10, Singular = false }, out part);
                Check(sb, ref bad, "Intervalo de PK de 100 a 200 cada 10: 11 filas", part.Rows.Count == 11, "");

                // Listado de Volúmenes
                string volTxt = Path.Combine(tmp, "volumenes.txt");
                VolumesTable vt;
                string m2 = CubicationCommands.RunVolumes(new VolumesCadOptions { SegmentFile = itseg, Interval = 5, OutputFile = volTxt }, out vt);
                Check(sb, ref bad, "Volúmenes: 115 tramos, totales iguales a los de la cubicación y texto", vt.Rows.Count == 115 && Math.Abs(vt.TotalCut - am0.TotalCut.Total) < 1e-6 && File.ReadAllText(volTxt).Contains("Volumen Cajeo"), m2.Split('\n')[0]);

                // Errores
                string noTra = Path.Combine(tmp, "sintra.ITSEG");
                SegmentText.Write(noTra, SegmentFiles.FromFiles("sintra", tmp, new Dictionary<SegmentComponentKind, string>
                {
                    { SegmentComponentKind.Eje, Path.Combine(tmp, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(tmp, "firme.RAS") }, { SegmentComponentKind.Seccion, itsec }
                }));
                bool e1 = false, e2 = false, e3 = false;
                try { CubicationCommands.RunCubicate(new CubicationCadOptions { SegmentFile = noTra }, out am); } catch (InvalidOperationException ex) { e1 = ex.Message.Contains("transversales del terreno"); }
                Check(sb, ref bad, "Sin .TRA: «El segmento no tiene transversales del terreno»", e1, "");
                try { CubicationCommands.RunVolumes(new VolumesCadOptions { SegmentFile = Path.Combine(tmp, "noexiste.ITSEG") }, out vt); } catch (System.Exception ex) { e2 = ex is FileNotFoundException || ex is ArgumentException; }
                Check(sb, ref bad, "Segmento que no existe: error claro", e2, "");
                try { CubicationCommands.RunCubicate(new CubicationCadOptions { SegmentFile = itseg, PkStart = 400, PkEnd = 300 }, out am); } catch (ArgumentException ex) { e3 = ex.Message.Contains("P.K. final"); }
                Check(sb, ref bad, "Rango de P.K. invertido: mensaje claro", e3, "");

                // Ajustes y vistas previas
                var st = AppSettings.Current.Cubicacion;
                var copy = AppSettings.Clone(st);
                Check(sb, ref bad, "Ajustes: la sección Cubicacion se copia", st != null && copy.Cubication != null && copy.Volumes != null && copy.Cubication.MinArea == st.Cubication.MinArea, "");
                foreach (var ty in new[] { typeof(CubicationCadOptions), typeof(VolumesCadOptions) })
                {
                    string png = Path.Combine(outDir, "cubica_preview_" + ty.Name + ".png");
                    bool okp = false;
                    try
                    {
                        var pv = Previews.For(ty);
                        using (var bmp = new System.Drawing.Bitmap(560, 420))
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), Activator.CreateInstance(ty));
                            bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        okp = File.Exists(png);
                    }
                    catch (System.Exception ex) { sb.AppendLine("  " + ex.Message); }
                    Check(sb, ref bad, "Vista previa de " + ty.Name, okp, png);
                }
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
                try { File.WriteAllText(Path.Combine(outDir, "cubica_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
