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

[assembly: CommandClass(typeof(IMTerra.Cad.PavementProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para las capas de firme de la spec 032b1 (<c>ITPRUEBAFIRME</c>): con el eje y la rasante de Ejemplo10 (<c>ITCP_PRUEBAS25\firmes_032b\ej10</c>) define las
    /// capas de la sección «firme» con el catálogo (si está REF) o a mano, mide el segmento con las mismas rutinas que <c>ITFIRMEMEDIR</c> y compara con la medición de
    /// el programa de referencia (<c>med_capas_ej10_porPK_defecto.fir</c>); comprueba los listados, los ajustes, construye los dos cuadros y dibuja las vistas previas a PNG.
    /// El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>firme_probe.txt</c>).
    /// </summary>
    public class PavementProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>(P.K., capa, volumen) de un .fir de el programa de referencia.</summary>
        static List<Tuple<double, string, double>> ReadFir(string path)
        {
            var list = new List<Tuple<double, string, double>>();
            foreach (string l in File.ReadAllLines(path, Encoding.GetEncoding(28591)))
            {
                string[] t = l.Split('\t');
                if (t.Length < 5) continue;
                list.Add(Tuple.Create(double.Parse(t[0].Trim(), Inv), t[1].Trim(), double.Parse(t[3].Trim(), Inv)));
            }
            return list;
        }

        static int CountLines(Autodesk.AutoCAD.DatabaseServices.Database db, string layer)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (Autodesk.AutoCAD.DatabaseServices.ObjectId id in CadUtil.ModelSpace(tr, db, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead))
                {
                    var l = tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead) as Autodesk.AutoCAD.DatabaseServices.Line;
                    if (l != null && !l.IsErased && string.Equals(l.Layer, layer, StringComparison.OrdinalIgnoreCase)) n++;
                }
                tr.Commit();
            }
            return n;
        }

        static void EraseAllEntities(Autodesk.AutoCAD.DatabaseServices.Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = new List<Autodesk.AutoCAD.DatabaseServices.ObjectId>();
                foreach (Autodesk.AutoCAD.DatabaseServices.ObjectId id in CadUtil.ModelSpace(tr, db, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead)) ids.Add(id);
                foreach (var id in ids) { var e = tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForWrite) as Autodesk.AutoCAD.DatabaseServices.Entity; if (e != null && !e.IsErased) e.Erase(); }
                tr.Commit();
            }
        }

        [CommandMethod("ITCP", "ITPRUEBAFIRME", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string oracleDir = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "firmes_032b");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_firme_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            int bad = 0;
            try
            {
                string ej = oracleDir == null ? null : Path.Combine(oracleDir, "ej10");
                string fir = oracleDir == null ? null : Path.Combine(oracleDir, "med_capas_ej10_porPK_defecto.fir");
                if (ej == null || !File.Exists(Path.Combine(ej, "firme.EJE")) || !File.Exists(fir)) { sb.AppendLine("OMITIDO No están los ficheros de Ejemplo10 en ITCP_PRUEBAS25\\firmes_032b."); return; }
                Directory.CreateDirectory(tmp);
                foreach (string e in new[] { "EJE", "RAS" }) File.Copy(Path.Combine(ej, "firme." + e), Path.Combine(tmp, "firme." + e));

                // Sección con la plataforma de Ejemplo10 y las capas por el modelo del cuadro (catálogo de REF si está)
                var sec = new TypicalSection { FirmThickness = 0.67, FirmRatio = 1.5 };
                sec.Left.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 12.0227, SlopePercent = 0, Superelevated = false });
                sec.Right.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 8.9492, SlopePercent = 0, Superelevated = false });
                string itsec = Path.Combine(tmp, "firme.ITSEC");
                SectionFile.Write(itsec, sec);
                FirmCatalog cat; MaterialLibrary lib;
                PavementCommands.LoadCatalog("", out cat, out lib);
                var model = PavementLayersModel.Open(itsec);
                bool byCatalog = cat != null && cat.Find("T00-E3-0033") != null;
                if (byCatalog)
                {
                    var w = model.ApplyCatalogToKind(cat, lib, "T00-E3-0033", PlatformKind.Lane);
                    Check(sb, ref bad, "Catálogo: T00-E3-0033 aplicado a los dos carriles sin avisos", w.Count == 0 && model.Layers(-1, 0).Count == 3 && model.Layers(1, 0).Count == 3, string.Join(" | ", w));
                }
                else
                {
                    sb.AppendLine("OMITIDO Catálogo de REF no instalado: capas a mano");
                    foreach (int s in new[] { -1, 1 })
                    {
                        model.Add(s, 0, new PavementLayer("Mezcla B.", "MB", 0.20));
                        model.Add(s, 0, new PavementLayer("Gravacemento", "GC", 0.22));
                        model.Add(s, 0, new PavementLayer("Suelocemento", "SC", 0.25));
                    }
                }
                Check(sb, ref bad, "Capas: la sección es válida y se guarda con .BAK", model.Check() == null && model.Save() == itsec && File.Exists(Path.ChangeExtension(itsec, ".BAK")), model.Check());

                // Segmento y medición con el mismo código que ITFIRMEMEDIR
                var files = new Dictionary<SegmentComponentKind, string>
                {
                    { SegmentComponentKind.Eje, Path.Combine(tmp, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(tmp, "firme.RAS") }, { SegmentComponentKind.Seccion, itsec }
                };
                string itseg = Path.Combine(tmp, "firme.ITSEG");
                SegmentText.Write(itseg, SegmentFiles.FromFiles("firme", tmp, files));
                string csv = Path.Combine(tmp, "capas.csv"), txt = Path.Combine(tmp, "capas.txt");
                PavementMeasurement m;
                string msg = PavementCommands.RunMeasure(new PavementMeasureCadOptions { SegmentFile = itseg, Interval = 5, OutputFile = csv }, out m);
                var want = ReadFir(fir);
                int wrong = 0;
                foreach (var w in want.Where(x => x.Item2 != "Mezcla B."))
                {
                    var r = m.Rows.FirstOrDefault(q => Math.Abs(q.Pk - w.Item1) < 0.0015 && q.Layer == w.Item2);
                    if (r == null || Math.Abs(r.Volume - w.Item3) > 0.01) wrong++;
                }
                Check(sb, ref bad, "Medir: 116 P.K. y los volúmenes de Gravacemento y Suelocemento coinciden con el programa de referencia (±0,01 m³)", m.Rows.Select(r => r.Pk).Distinct().Count() == 116 && wrong == 0, wrong + " diferencias; " + msg.Split('\n')[0]);
                var mb = m.Rows.Where(r => r.Layer == "Mezcla B.").Sum(r => r.Volume);
                var mbWant = want.Where(x => x.Item2 == "Mezcla B.").Sum(x => x.Item3);
                Check(sb, ref bad, "Medir: Mezcla B. es el doble que la de el programa de referencia (reserva documentada)", Math.Abs(mb - 2 * mbWant) < 0.5, mb.ToString("0.000", Inv) + " frente a " + mbWant.ToString("0.000", Inv));
                Check(sb, ref bad, "Salida CSV por P.K.: cabecera y 348 filas", File.ReadAllLines(csv).Length == 349 && File.ReadAllLines(csv)[0].StartsWith("PK;Capa"), csv);
                PavementCommands.RunMeasure(new PavementMeasureCadOptions { SegmentFile = itseg, Interval = 5, Listing = ListadoFirme.PorMaterial, OutputFile = txt }, out m);
                Check(sb, ref bad, "Salida de texto por material: tres capas y «Volumen Total»", File.ReadAllText(txt).Contains("Volumen Total:") && File.ReadAllLines(txt).Length == 4, "");
                PavementCommands.RunMeasure(new PavementMeasureCadOptions { SegmentFile = itseg, Interval = 5, Rule = ReglaVolumenFirme.AreasMedias }, out m);
                Check(sb, ref bad, "Regla de áreas medias: el volumen total no cambia con secciones iguales", Math.Abs(m.Rows.Where(r => r.Layer != "Mezcla B.").Sum(r => r.Volume) - want.Where(x => x.Item2 != "Mezcla B.").Sum(x => x.Item3)) < 0.5, "");
                bool noLayers = false;
                try { SectionFile.Write(itsec, sec); PavementCommands.RunMeasure(new PavementMeasureCadOptions { SegmentFile = itseg }, out m); } catch (InvalidOperationException ex) { noLayers = ex.Message == PavementSegment.NoLayers; }
                Check(sb, ref bad, "Una sección sin capas da el mensaje de ITFIRMECAPAS", noLayers, "");

                // Mediciones de Firmes (spec 032b2): mismo código que ITFIRMEMEDICIONES, frente al listado exportado de el programa de referencia
                SectionFile.Write(itsec, model.Section); // la sección con capas (la prueba anterior la dejó sin ellas)
                string medOracle = Path.Combine(oracleDir, "med_firmes_ej10.txt");
                string medTxt = Path.Combine(tmp, "mediciones.txt"), medCsv = Path.Combine(tmp, "mediciones.csv");
                MedicionesResult med;
                string mm = PavementCommands.RunMediciones(new PavementMedicionesOptions { SegmentFile = itseg, Interval = 5, OutputFile = medTxt }, out med);
                Check(sb, ref bad, "Mediciones de Firmes: 115 tramos entre 0 y 507,067 y la calzada total del listado de el programa de referencia (±0,08)", med.Rows.Count == 115 && Math.Abs(med.Totals[4] - 10634.136) < 0.08, mm.Split('\n')[0]);
                bool oracleHeader = !File.Exists(medOracle) || File.ReadAllLines(medOracle, new UTF8Encoding(false)).Take(3).SequenceEqual(File.ReadAllLines(medTxt, new UTF8Encoding(false)).Take(3));
                Check(sb, ref bad, "Mediciones de Firmes: la cabecera del texto es la del listado exportado por el programa de referencia", oracleHeader, "");
                MedicionesResult med9;
                PavementCommands.RunMediciones(new PavementMedicionesOptions { SegmentFile = itseg, Interval = 5, VolumeFactor = 0.9 }, out med9);
                Check(sb, ref bad, "Mediciones de Firmes con factor de volumen 0,9: el volumen total cuadra con el de el programa de referencia (6718,818 ±1)", Math.Abs(med9.Totals[7] - 6718.818) < 1.0 && Math.Abs(med9.Totals[7] - med.Totals[7] * 0.9) < 1e-6, med9.Totals[7].ToString("0.000", Inv));
                PavementCommands.RunMediciones(new PavementMedicionesOptions { SegmentFile = itseg, Interval = 5, OutputFile = medCsv }, out med);
                Check(sb, ref bad, "Mediciones de Firmes: CSV con cabecera, 115 tramos y totales", File.ReadAllLines(medCsv).Length == 117, "");

                // Dibujo de las capas con ITTRADIBUJAR (RunDraw) sobre la TRA de la copia: 3 perfiles × 8 líneas en CAPASFIRME
                string traSrc = Path.Combine(ej, "firme.TRA");
                if (File.Exists(traSrc))
                {
                    var db = CadUtil.Doc.Database;
                    File.Copy(traSrc, Path.Combine(tmp, "firme.TRA"));
                    int before = CountLines(db, "CAPASFIRME");
                    string md = CrossDrawCommands.RunDraw(new CrossDrawCadOptions { TraFile = Path.Combine(tmp, "firme.TRA"), PkStart = 0, PkEnd = 10, Title = "PRB-FIRME", SegmentFile = itseg, DrawLayers = true }, new XYZ(0, 0, 0));
                    Check(sb, ref bad, "Dibujo con capas: 24 líneas nuevas en la capa CAPASFIRME", CountLines(db, "CAPASFIRME") - before == 24, md.Split('\n')[0]);
                    bool noSeg = false;
                    try { CrossDrawCommands.RunDraw(new CrossDrawCadOptions { TraFile = Path.Combine(tmp, "firme.TRA"), PkStart = 0, PkEnd = 10, Title = "PRB-FIRME2", DrawLayers = true }, new XYZ(0, 0, 0)); } catch (FormatException) { noSeg = true; }
                    Check(sb, ref bad, "Dibujo con capas sin segmento: mensaje claro", noSeg, "");
                    EraseAllEntities(db);
                }
                else sb.AppendLine("OMITIDO Dibujo con capas: falta firme.TRA en ej10");

                // Ajustes
                var st = AppSettings.Current.Firmes;
                var copy = AppSettings.Clone(st);
                Check(sb, ref bad, "Ajustes: la sección Firmes se copia", st != null && st.Layers != null && st.Measure != null && copy.Measure.Interval == st.Measure.Interval, "");

                // Cuadros y vistas previas
                try
                {
                    var m2 = new PavementLayersModel(model.Section);
                    using (var f = new PavementLayersForm(m2, cat, lib))
                    {
                        f.CreateControl();
                        using (var bmp = new System.Drawing.Bitmap(f.Width, f.Height)) { f.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, f.Width, f.Height)); bmp.Save(Path.Combine(outDir, "firme_form_capas.png"), System.Drawing.Imaging.ImageFormat.Png); }
                    }
                    Check(sb, ref bad, "Cuadro de capas: se construye y se dibuja a PNG", File.Exists(Path.Combine(outDir, "firme_form_capas.png")), "");
                }
                catch (System.Exception ex) { Check(sb, ref bad, "Cuadro de capas: se construye y se dibuja a PNG", false, ex.Message); }
                foreach (var ty in new[] { typeof(PavementLayersOptions), typeof(PavementMeasureCadOptions) })
                {
                    string png = Path.Combine(outDir, "firme_preview_" + ty.Name + ".png");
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
                try { File.WriteAllText(Path.Combine(outDir, "firme_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
