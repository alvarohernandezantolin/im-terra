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

[assembly: CommandClass(typeof(IMTerra.Cad.AreasProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para las mediciones de áreas de la spec 038 (<c>ITPRUEBAAREAS</c>): con el eje, la rasante y los transversales de Ejemplo10
    /// (<c>ITCP_PRUEBAS25\areas_038</c>) y una sección con la plataforma de Ejemplo10 y una cuneta, ejecuta las mismas rutinas que <c>ITAREAS</c>, <c>ITMEDPLATAFORMA</c>,
    /// <c>ITMEDTRANSVERSALES</c> e <c>ITMEDTALUDES</c>, compara la plataforma con el listado de el programa de referencia, comprueba los ficheros de salida, los mensajes de error y
    /// el cuadro de la sección, y dibuja las vistas previas a PNG. El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>areas_probe.txt</c>).
    /// </summary>
    public class AreasProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [CommandMethod("ITCP", "ITPRUEBAAREAS", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "areas_038");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_areas_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            int bad = 0;
            try
            {
                if (src == null || !File.Exists(Path.Combine(src, "firme.EJE")) || !File.Exists(Path.Combine(src, "firme.TRA"))) { sb.AppendLine("OMITIDO No están los ficheros de Ejemplo10 en ITCP_PRUEBAS25\\areas_038."); return; }
                Directory.CreateDirectory(tmp);
                foreach (string e in new[] { "EJE", "RAS", "TRA" }) File.Copy(Path.Combine(src, "firme." + e), Path.Combine(tmp, "firme." + e));

                // Sección de Ejemplo10 (carriles de 12,0227 y 8,9492, firme de 0,67 con talud 1,5) con cuneta a la izquierda, tierra vegetal y geología
                var opt = new RoadSectionSettings().Plan;
                opt.LeftVectors = "C 12.0227 0"; opt.RightVectors = "C 8.9492 0";
                opt.FirmThickness = 0.67; opt.FirmRatio = 1.5; opt.SubgradePercent = 0;
                opt.CutSlopes = "0:0.5"; opt.FillSlopes = "0:1.5";
                opt.DitchLeft = "0.8135:-0.6325; 1.8079:0.1807"; opt.EarthThickness = 0.5; opt.TransitThickness = 1; opt.TopsoilThickness = 0.3;
                var sec = opt.BuildSection();
                Check(sb, ref bad, "Cuadro de la sección: cuneta, geología y tierra vegetal llegan a la sección", sec.DitchLeft.Count == 2 && sec.EarthThickness == 0.5 && sec.TransitThickness == 1 && sec.TopsoilThickness == 0.3, SectionText.FormatDitch(sec.DitchLeft));
                string itsec = Path.Combine(tmp, "firme.ITSEC");
                SectionFile.Write(itsec, sec);
                Check(sb, ref bad, "El .ITSEC escrito se lee igual", SectionFile.ToText(SectionFile.Read(itsec)) == SectionFile.ToText(sec), "");
                string itseg = Path.Combine(tmp, "firme.ITSEG");
                var seg = SegmentFiles.FromFiles("firme", tmp, new Dictionary<SegmentComponentKind, string>
                {
                    { SegmentComponentKind.Eje, Path.Combine(tmp, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(tmp, "firme.RAS") },
                    { SegmentComponentKind.Seccion, itsec }, { SegmentComponentKind.Transversales, Path.Combine(tmp, "firme.TRA") }
                });
                SegmentText.Write(itseg, seg);

                // Mediciones de Plataforma: 115 tramos y la calzada total del listado de el programa de referencia; texto con la cabecera del exportado
                string platTxt = Path.Combine(tmp, "plataforma.txt"), platCsv = Path.Combine(tmp, "plataforma.csv");
                TramoTable plat;
                string m1 = AreasCommands.RunPlatform(new PlatformCadOptions { SegmentFile = itseg, Interval = 5, OutputFile = platTxt }, out plat);
                Check(sb, ref bad, "Mediciones de plataforma: 115 tramos y 10 634,136 en total (±0,08)", plat.Rows.Count == 115 && Math.Abs(plat.Totals.Sum() - 10634.136) < 0.08, m1.Split('\n')[0]);
                string oPlat = Path.Combine(src, "plataforma_planta_ej10.txt");
                Check(sb, ref bad, "Mediciones de plataforma: la primera línea del texto es la del listado de el programa de referencia", !File.Exists(oPlat) || File.ReadAllLines(platTxt)[0].Trim() == File.ReadAllLines(oPlat, Encoding.Default)[0].Trim(), File.ReadAllLines(platTxt)[0].Trim());
                AreasCommands.RunPlatform(new PlatformCadOptions { SegmentFile = itseg, Interval = 5, OutputFile = platCsv, Calc = PlantaAlzado.Alzado }, out plat);
                Check(sb, ref bad, "Mediciones de plataforma en alzado con CSV: cabecera, 115 tramos, totales", File.ReadAllLines(platCsv).Length == 117 && Math.Abs(plat.Totals.Sum() - 10634.136) < 0.08, "");
                TramoTable one;
                AreasCommands.RunPlatform(new PlatformCadOptions { SegmentFile = itseg, Interval = 5, Vectors = "Carril der. 1" }, out one);
                Check(sb, ref bad, "Mediciones de plataforma con un solo vector (Carril der. 1)", one.Columns.Length == 1 && Math.Abs(one.Totals[0] - 8.9492 * 507.067) < 0.08, one.Totals[0].ToString("0.000", Inv));
                bool badVec = false;
                try { AreasCommands.RunPlatform(new PlatformCadOptions { SegmentFile = itseg, Vectors = "Carril 9" }, out one); } catch (ArgumentException ex) { badVec = ex.Message.StartsWith("No existe el vector"); }
                Check(sb, ref bad, "Vector que no existe: mensaje claro con los de la sección", badVec, "");

                // Listado de Áreas, Transversales y Taludes sobre el mismo segmento
                string areasTxt = Path.Combine(tmp, "areas.txt");
                AreasResult ar;
                string m2 = AreasCommands.RunAreas(new AreasCadOptions { SegmentFile = itseg, Interval = 5, CutFactor = 1.1, FillFactor = 0.9, OutputFile = areasTxt }, out ar);
                Check(sb, ref bad, "Listado de áreas: 116 PK, ocupación y asiento, tierra vegetal y texto", ar.Rows.Count == 116 && ar.OccupationTotal > 1000 && ar.Rows.Sum(r => r.TopSoil) > 0 && File.ReadAllText(areasTxt).Contains("Superficie Ocupación"), m2.Split('\n')[0] + " / " + m2.Split('\n')[1].Trim());
                Check(sb, ref bad, "Listado de áreas: con geología el desmonte se reparte en tierra, tránsito y roca", ar.Rows.Sum(r => r.Earth) > 0 && ar.Rows.Sum(r => r.Transit) > 0 && ar.Rows.Sum(r => r.Rock) > 0, "");
                string trTxt = Path.Combine(tmp, "transversales.txt");
                TramoTable tr, tl;
                string m3 = AreasCommands.RunTransversals(new TransversalsCadOptions { SegmentFile = itseg, Interval = 5, OutputFile = trTxt }, out tr);
                Check(sb, ref bad, "Mediciones de transversales: 115 tramos, coronación, cuneta y texto", tr.Rows.Count == 115 && tr.Totals[0] + tr.Totals[1] > 10000 && tr.Totals[6] > 0 && tr.Extras[0].Value > 400 && File.ReadAllText(trTxt).Contains("Longitud de cuneta izquierda en planta"), m3.Split('\n')[0]);
                AreasCommands.RunTransversals(new TransversalsCadOptions { SegmentFile = itseg, Calc = TipoMedicion.Longitudes, Layer = CapaMedicion.Subrasante }, out tl);
                Check(sb, ref bad, "Mediciones de transversales en longitudes con la subrasante", tl.Title.EndsWith("Longitud") && tl.Totals[0] + tl.Totals[1] > 1000, tl.Title);
                string m4 = AreasCommands.RunSlopes(new SlopesCadOptions { SegmentFile = itseg, Calc = TipoMedicion.SuperficiesDesarrolladas }, out tl);
                Check(sb, ref bad, "Mediciones de taludes desarrolladas: desmonte y terraplén por lado y roca", tl.Rows.Count == 115 && tl.Totals[6] > 0 && tl.Totals.Sum() > 0, m4.Split('\n')[0]);

                // Errores
                string noTra = Path.Combine(tmp, "sintra.ITSEG");
                SegmentText.Write(noTra, SegmentFiles.FromFiles("sintra", tmp, new Dictionary<SegmentComponentKind, string>
                {
                    { SegmentComponentKind.Eje, Path.Combine(tmp, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(tmp, "firme.RAS") }, { SegmentComponentKind.Seccion, itsec }
                }));
                bool e1 = false, e2 = false, e3 = false;
                try { AreasCommands.RunAreas(new AreasCadOptions { SegmentFile = noTra }, out ar); } catch (InvalidOperationException ex) { e1 = ex.Message.Contains("transversales del terreno"); }
                Check(sb, ref bad, "Sin .TRA: «El segmento no tiene transversales del terreno» (Áreas)", e1, "");
                AreasCommands.RunPlatform(new PlatformCadOptions { SegmentFile = noTra }, out plat);
                Check(sb, ref bad, "Sin .TRA la plataforma sí se mide", plat.Rows.Count > 100, "");
                try { AreasCommands.RunSlopes(new SlopesCadOptions { SegmentFile = Path.Combine(tmp, "noexiste.ITSEG") }, out tl); } catch (System.Exception ex) { e2 = ex is FileNotFoundException || ex is ArgumentException; }
                Check(sb, ref bad, "Segmento que no existe: error claro", e2, "");
                try { AreasCommands.RunTransversals(new TransversalsCadOptions { SegmentFile = itseg, PkStart = 400, PkEnd = 300 }, out tr); } catch (ArgumentException ex) { e3 = ex.Message.Contains("P.K. final"); }
                Check(sb, ref bad, "Rango de P.K. invertido: mensaje claro", e3, "");

                // Ajustes y vistas previas
                var st = AppSettings.Current.Areas;
                var copy = AppSettings.Clone(st);
                Check(sb, ref bad, "Ajustes: la sección Areas se copia", st != null && copy.Areas != null && copy.Slopes != null && copy.Areas.MinArea == st.Areas.MinArea, "");
                foreach (var ty in new[] { typeof(AreasCadOptions), typeof(PlatformCadOptions), typeof(TransversalsCadOptions), typeof(SlopesCadOptions) })
                {
                    string png = Path.Combine(outDir, "areas_preview_" + ty.Name + ".png");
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
                try { File.WriteAllText(Path.Combine(outDir, "areas_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
