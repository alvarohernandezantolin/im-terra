using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.WorkUnitProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para las unidades de obra de la spec 032c (<c>ITPRUEBAUO</c>): con la base BC3 y la de ACV de la instalación de referencia asigna unidades de obra a una línea y a una polilínea
    /// del dibujo (datos extendidos <c>IMTERRA_UO</c>), genera los tres informes con las mismas rutinas que los comandos (también con las capas de un segmento de Ejemplo10
    /// si está <c>ITCP_PRUEBAS25</c>), exporta el presupuesto a BC3 y lo vuelve a leer, comprueba los ajustes y dibuja los cuadros y las vistas previas a PNG.
    /// El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>uo_probe.txt</c>).
    /// </summary>
    public class WorkUnitProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static void EraseAll(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = new List<ObjectId>();
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead)) ids.Add(id);
                foreach (var id in ids) { var e = tr.GetObject(id, OpenMode.ForWrite) as Entity; if (e != null && !e.IsErased) e.Erase(); }
                tr.Commit();
            }
        }

        [CommandMethod("ITCP", "ITPRUEBAUO", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string ej = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "firmes_032b", "ej10");
            string tmp = Path.Combine(Path.GetTempPath(), "itcp_uo_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            var inv = CultureInfo.InvariantCulture;
            try
            {
                Directory.CreateDirectory(tmp);
                var prices = WorkUnitFiles.LoadPriceBase("");
                var acv = WorkUnitFiles.LoadAcv("");
                if (prices == null || acv == null) { sb.AppendLine("OMITIDO No están la base BC3 y la de ACV de la instalación de referencia."); return; }
                var cem = prices.Find("202.0020");
                Check(sb, ref bad, "Bases de referencia: 202.0020 en la BC3 y sus factores de ACV", cem != null && Math.Abs(cem.Price - 67.15) < 1e-9 && acv.Find("202.0020") != null, prices.Concepts.Count + " conceptos");

                // Entidades con datos extendidos
                EraseAll(db);
                ObjectId lineId, plId;
                using (CadUtil.Doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = CadUtil.ModelSpace(tr, db);
                    lineId = CadUtil.Add(tr, ms, new Line(new Point3d(0, 0, 0), new Point3d(30, 40, 0)));
                    var pl = new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(new[] { new Point3d(0, 0, 0), new Point3d(3, 4, 0), new Point3d(3, 4, 12) }), false);
                    plId = CadUtil.Add(tr, ms, pl);
                    tr.Commit();
                }
                var a = new WorkUnitAssignment { Principal = new WorkUnitUse("202.0020", WorkUnitMeasure.Length, 1, 2) };
                a.Complementary.Add(new WorkUnitUse("211.0000", WorkUnitMeasure.Length));
                int n = WorkUnitService.Apply(db, new[] { lineId, plId }, a);
                Check(sb, ref bad, "ITUOASIGNAR (servicio): asigna a una línea y a una polilínea 3D", n == 2, "");
                WorkUnitAssignment back;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { back = WorkUnitService.Get(tr.GetObject(lineId, OpenMode.ForRead)); tr.Commit(); }
                Check(sb, ref bad, "Datos extendidos IMTERRA_UO: la asignación se lee igual", back != null && back.ToText() == a.ToText(), back == null ? "" : back.ToText());
                var els = WorkUnitService.Elements(db);
                Check(sb, ref bad, "Elementos del dibujo: la línea mide 50 y la polilínea 3D 17", els.Count == 2 && els.Any(e => Math.Abs(e.Length - 50) < 1e-6) && els.Any(e => Math.Abs(e.Length - 17) < 1e-6), string.Join(" ", els.Select(e => e.Length.ToString("0.###", inv))));

                // Informes con las mismas rutinas que los comandos
                string txt = Path.Combine(tmp, "informe.txt"), csv = Path.Combine(tmp, "consumos.csv"), bc3 = Path.Combine(tmp, "presupuesto.bc3");
                ListingTable t;
                string m1 = WorkUnitCommands.RunReport(new WorkUnitReportOptions { IncludeEntities = true, OutputFile = txt }, () => WorkUnitService.Elements(db), out t);
                Check(sb, ref bad, "ITUOINFORME: 4 filas (principal y complementaria de cada entidad) y fichero de texto", t.Rows.Count == 4 && File.Exists(txt) && File.ReadAllText(txt, Encoding.GetEncoding(1252)).Contains("Mediciones - Unidades de Obra"), m1.Split('\n')[0]);
                // Total de la principal: longitud × 1 × 2 = 100 (línea) y 34 (polilínea)
                double tot = t.Rows.Where(r => (string)r[2] == "202.0020").Sum(r => (double)r[8]);
                Check(sb, ref bad, "Informe: Total de 202.0020 = (50 + 17) × 1 × 2 = 134", Math.Abs(tot - 134) < 1e-6, tot.ToString("0.###", inv));
                string m2 = WorkUnitCommands.RunConsumption(new WorkUnitConsumptionOptions { IncludeEntities = true, OutputFile = csv }, () => WorkUnitService.Elements(db), out t);
                var f = acv.Find("202.0020");
                Check(sb, ref bad, "ITUOCONSUMOS: solo las filas con ACV (202.0020 y 211.0000) con Total × factor y CSV", t.Rows.Count == 5 && File.Exists(csv) && Math.Abs((double)t.Rows[t.Rows.Count - 1][5] - (134 * f.Co2 + 67 * acv.Find("211.0000").Co2)) < 1e-6, m2.Split('\n')[0]);
                Budget b;
                string m3 = WorkUnitCommands.RunBudget(new WorkUnitBudgetOptions { IncludeEntities = true, Bc3File = bc3, ProjectName = "Prueba" }, () => WorkUnitService.Elements(db), out t, out b);
                double expect = 134 * 67.15 + 67 * prices.Find("211.0000").Price;
                Check(sb, ref bad, "ITUOPRESUPUESTO: total = Σ precio × medición y BC3 exportado", Math.Abs(b.Total - expect) < 1e-6 && File.Exists(bc3), m3.Split('\n')[0]);
                var re = Bc3File.Read(bc3);
                Check(sb, ref bad, "El BC3 exportado se vuelve a leer: raíz con el total, capítulos y unidades con su precio", Math.Abs(re.Find("PRESUPUESTO##").Price - expect) < 1e-6 && re.Find("202.0020") != null && Math.Abs(re.Find("202.0020").Price - 67.15) < 1e-9 && re.ChapterCount >= 1, re.Concepts.Count + " conceptos");
                bool noSource = false;
                EraseAll(db);
                try { WorkUnitCommands.RunReport(new WorkUnitReportOptions { IncludeEntities = true }, () => WorkUnitService.Elements(db), out t); } catch (InvalidOperationException) { noSource = true; }
                Check(sb, ref bad, "Sin nada con unidades de obra: mensaje claro", noSource, "");

                // Capas de un segmento (Ejemplo10) con unidades de obra en el .ITSEC
                if (ej != null && File.Exists(Path.Combine(ej, "firme.EJE")))
                {
                    foreach (string e in new[] { "EJE", "RAS" }) File.Copy(Path.Combine(ej, "firme." + e), Path.Combine(tmp, "firme." + e));
                    var sec = new TypicalSection { FirmThickness = 0.67, FirmRatio = 1.5 };
                    sec.Left.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 12.0227 }); sec.Right.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 8.9492 });
                    foreach (var v in new[] { sec.Left[0], sec.Right[0] })
                    {
                        v.Layers.Add(new PavementLayer("Mezcla B.", "MB", 0.20)); v.Layers.Add(new PavementLayer("Gravacemento", "GC", 0.22)); v.Layers.Add(new PavementLayer("Suelocemento", "SC", 0.25));
                        v.Layers[2].Assignment = new WorkUnitAssignment { Principal = new WorkUnitUse("202.0020", WorkUnitMeasure.Volume, 2.4, 0.05) };
                    }
                    string itsec = Path.Combine(tmp, "firme.ITSEC");
                    SectionFile.Write(itsec, sec);
                    var files = new Dictionary<SegmentComponentKind, string> { { SegmentComponentKind.Eje, Path.Combine(tmp, "firme.EJE") }, { SegmentComponentKind.Rasante, Path.Combine(tmp, "firme.RAS") }, { SegmentComponentKind.Seccion, itsec } };
                    string itseg = Path.Combine(tmp, "firme.ITSEG");
                    SegmentText.Write(itseg, SegmentFiles.FromFiles("firme", tmp, files));
                    string m4 = WorkUnitCommands.RunReport(new WorkUnitReportOptions { SegmentFile = itseg, IncludeEntities = false, Interval = 5 }, null, out t);
                    double vol = 5.652 * 507.067;
                    Check(sb, ref bad, "ITUOINFORME con un segmento: dos capas (Suelocemento a cada lado) con 5,652 m² × 507,067 m", t.Rows.Count == 2 && Math.Abs(t.Rows.Sum(r => (double)r[4]) - vol) < 1.0, m4.Split('\n')[0]);
                }
                else sb.AppendLine("OMITIDO Informe con un segmento: falta firme.EJE en ITCP_PRUEBAS25\\firmes_032b\\ej10");

                // Ajustes, cuadros y vistas previas
                var st = AppSettings.Current.UnidadesObra;
                var copy = AppSettings.Clone(st);
                Check(sb, ref bad, "Ajustes: la sección UnidadesObra se copia", st != null && st.Assign != null && st.Report != null && st.Consumption != null && st.Budget != null && copy.Report.Interval == st.Report.Interval, "");
                try
                {
                    using (var form = new WorkUnitForm("Unidades de obra", a, prices))
                    {
                        form.CreateControl();
                        using (var bmp = new System.Drawing.Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, form.Width, form.Height)); bmp.Save(Path.Combine(outDir, "uo_form_asignar.png"), System.Drawing.Imaging.ImageFormat.Png); }
                    }
                    Check(sb, ref bad, "Cuadro de unidades de obra: se construye y se dibuja a PNG", File.Exists(Path.Combine(outDir, "uo_form_asignar.png")), "");
                }
                catch (System.Exception ex) { Check(sb, ref bad, "Cuadro de unidades de obra: se construye y se dibuja a PNG", false, ex.Message); }
                foreach (var ty in new[] { typeof(WorkUnitAssignOptions), typeof(WorkUnitReportOptions), typeof(WorkUnitConsumptionOptions), typeof(WorkUnitBudgetOptions) })
                {
                    string png = Path.Combine(outDir, "uo_preview_" + ty.Name + ".png");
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
                EraseAll(db);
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
                try { File.WriteAllText(Path.Combine(outDir, "uo_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
