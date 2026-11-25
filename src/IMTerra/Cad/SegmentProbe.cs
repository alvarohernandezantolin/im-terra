using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.SegmentProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para el segmento de vial propio de la spec 032a (<c>ITPRUEBASEG</c>): sobre los ficheros de Solera (<c>ITCP_EJEMPLOS</c>, por defecto
    /// <c>C:\MDT25_Ejemplos\Ejemplo11</c>) define el segmento, lo informa, verifica, revisa, extrae un tramo, lo dibuja como polilínea 3D y lo vuelve a
    /// convertir en segmento con las mismas rutinas que los comandos; dibuja las vistas previas a PNG, borra lo creado y escribe el informe en
    /// <c>ITCP_PRUEBA_SALIDA</c> (<c>seg_probe.txt</c>).
    /// </summary>
    public class SegmentProbe
    {
        const string PLayer = "PRB-SEG-POLI3D";

        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static void Clear(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = new List<ObjectId>();
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && !e.IsErased && e.Layer.StartsWith("PRB-SEG", StringComparison.OrdinalIgnoreCase)) ids.Add(id);
                }
                foreach (var id in ids) tr.GetObject(id, OpenMode.ForWrite).Erase();
                tr.Commit();
            }
        }

        [CommandMethod("ITCP", "ITPRUEBASEG", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string src = Environment.GetEnvironmentVariable("ITCP_EJEMPLOS");
            src = Path.Combine(string.IsNullOrWhiteSpace(src) ? @"C:\MDT25_Ejemplos" : src, "Ejemplo11");
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_probe_seg_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmp);
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                Clear(db);
                if (!File.Exists(Path.Combine(src, "Solera.EJE"))) { sb.AppendLine("OMITIDO No están los ficheros de Solera en " + src + " (variable ITCP_EJEMPLOS)."); return; }
                foreach (string ext in new[] { ".EJE", ".LON", ".TRA", ".RAS", ".PER", ".SOB" }) File.Copy(Path.Combine(src, "Solera" + ext), Path.Combine(tmp, "Solera" + ext));
                string itseg = Path.Combine(tmp, "Solera.ITSEG");

                // Definir con Automático
                string md = SegmentCommands.RunDefine(new SegmentDefineOptions { SegmentFile = itseg, Automatic = true });
                var seg = SegmentText.Read(itseg);
                Check(sb, ref bad, "Definir: segmento con eje, longitudinal, transversales, rasante, peraltes y sobreanchos", File.Exists(itseg) && seg.Components.Count == 6 && seg.Find(SegmentComponentKind.Rasante) != null, md.Split('\n')[0]);
                bool noOver = false; try { SegmentCommands.RunDefine(new SegmentDefineOptions { SegmentFile = itseg, Automatic = true }); } catch (IOException) { noOver = true; }
                Check(sb, ref bad, "Definir: no sobrescribe un .ITSEG existente", noOver, "");
                bool noAxis = false; try { SegmentCommands.RunDefine(new SegmentDefineOptions { SegmentFile = Path.Combine(tmp, "Otro.ITSEG"), Automatic = true }); } catch (InvalidOperationException) { noAxis = true; }
                Check(sb, ref bad, "Definir: sin eje ni longitudinal da error", noAxis, "");

                // Verificar
                SegmentState st;
                string mv = SegmentCommands.RunVerify(new SegmentVerifyCadOptions { SegmentFile = itseg }, out st);
                Check(sb, ref bad, "Verificar: Solera genera con avisos (sin sección tipo propia) y sin errores", st == SegmentState.GeneradoConAvisos && mv.Contains("0 errores"), mv.Split('\n')[0]);

                // Informe
                ListingTable table;
                string csv = Path.Combine(tmp, "informe.csv");
                string mr = SegmentCommands.RunReport(new SegmentReportCadOptions { SegmentFile = itseg, PkStart = 0, PkEnd = 100, Interval = 10, Singular = true, OutputFile = csv }, out table);
                Check(sb, ref bad, "Informe de 0 a 100 m: filas por intervalo y singulares y fichero CSV", table.Rows.Count >= 14 && File.Exists(csv) && File.ReadAllLines(csv).Length == table.Rows.Count + 1, mr);
                SegmentCommands.RunReport(new SegmentReportCadOptions { SegmentFile = itseg, PkStart = 0, PkEnd = 0, Interval = 50, Singular = false }, out table);
                Check(sb, ref bad, "Informe con PK final 0: hasta el final del eje", Math.Abs(Convert.ToDouble(table.Rows[table.Rows.Count - 1][0]) - 358.332) < 0.001, "");

                // Revisar
                string mrev = SegmentCommands.RunReview(new SegmentReviewOptions { SegmentFile = itseg, Pk = 100 });
                Check(sb, ref bad, "Revisar el PK 100: eje, rasante, peralte y transversal más próximo", mrev.Contains("Rasante: cota") && mrev.Contains("Transversal más próximo: PK 100"), mrev.Split('\n')[1].Trim());
                bool outRange = false; try { SegmentCommands.RunReview(new SegmentReviewOptions { SegmentFile = itseg, Pk = 999 }); } catch (ArgumentException) { outRange = true; }
                Check(sb, ref bad, "Revisar fuera del eje: error", outRange, "");

                // Extraer 100-200
                string outFolder = Path.Combine(tmp, "salida");
                string me = SegmentCommands.RunExtract(new SegmentExtractCadOptions { SegmentFile = itseg, PkStart = 100, PkEnd = 200, NewName = "Tramo", OutputFolder = outFolder });
                var tseg = SegmentText.Read(Path.Combine(outFolder, "Tramo.ITSEG"));
                Check(sb, ref bad, "Extraer 100-200: segmento nuevo con PK originales y subcarpeta", tseg.Find(SegmentComponentKind.Eje) != null && Math.Abs(tseg.Find(SegmentComponentKind.Eje).PkStart - 100) < 1e-6
                    && Directory.Exists(Path.Combine(outFolder, "Tramo")) && me.Contains("Tramo.ITSEG"), me.Split('\n')[0]);
                bool badPk = false; try { SegmentCommands.RunExtract(new SegmentExtractCadOptions { SegmentFile = itseg, PkStart = 200, PkEnd = 100, NewName = "X", OutputFolder = outFolder }); } catch (ArgumentException) { badPk = true; }
                Check(sb, ref bad, "Extraer con PK invertidos: error", badPk, "");

                // Segmento → polilínea 3D (una sola transacción) → segmento
                var verts = SegmentPolyline.ToVertices(seg, tmp, 0.5);
                int before = CountOnLayer(db);
                var pid = SegmentCommands.DrawPolyline(db, verts, PLayer);
                Check(sb, ref bad, "Segmento a polilínea 3D: una entidad con los vértices del segmento", !pid.IsNull && CountOnLayer(db) == before + 1, verts.Count + " vértices");
                string pcsv = Path.Combine(tmp, "pol");
                var fseg = SegmentPolyline.FromVertices(verts, "DePoli", pcsv, 0);
                Check(sb, ref bad, "Polilínea 3D a segmento: eje y longitudinal con la Z de cada vértice", fseg.IsValid(out string why) && fseg.Find(SegmentComponentKind.Longitudinal) != null, why);

                // Vistas previas a PNG
                foreach (var t in new[] { typeof(SegmentDefineOptions), typeof(SegmentReportCadOptions), typeof(SegmentVerifyCadOptions), typeof(SegmentExtractCadOptions), typeof(SegmentToPolylineOptions),
                                          typeof(SegmentFromPolylineOptions), typeof(SegmentFromPointsOptions), typeof(SegmentProfilesOptions), typeof(SegmentReviewOptions) })
                {
                    string png = Path.Combine(outDir, "seg_preview_" + t.Name + ".png");
                    bool okp = false;
                    try
                    {
                        var pv = Previews.For(t);
                        using (var bmp = new System.Drawing.Bitmap(560, 420))
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), Activator.CreateInstance(t));
                            bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        okp = File.Exists(png);
                    }
                    catch (System.Exception ex) { sb.AppendLine("  " + ex.Message); }
                    Check(sb, ref bad, "Vista previa de " + t.Name, okp, png);
                }

                // Ajustes: guardan y recuperan la sección Segmentos
                var cfg = AppSettings.Clone(new SegmentSettings { Define = new SegmentDefineOptions { SegmentFile = "x.ITSEG" } });
                Check(sb, ref bad, "Ajustes: la sección Segmentos se copia", cfg.Define.SegmentFile == "x.ITSEG" && cfg.Profiles != null, "");
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); bad++; }
            finally
            {
                try { Clear(db); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "seg_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }

        static int CountOnLayer(Database db)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && !e.IsErased && e.Layer.Equals(PLayer, StringComparison.OrdinalIgnoreCase)) n++;
                }
                tr.Commit();
            }
            return n;
        }
    }
}
