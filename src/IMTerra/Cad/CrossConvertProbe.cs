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

[assembly: CommandClass(typeof(IMTerra.Cad.CrossConvertProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para crear transversales (spec 034c, <c>ITPRUEBACONV</c>): sobre Solera (<c>ITCP_EJEMPLOS</c>, por defecto
    /// <c>C:\MDT25_Ejemplos\Ejemplo11</c>) ejecuta cada conversión con las mismas rutinas que los comandos (longitudinal, interpolar, sección sencilla,
    /// puntos, planta, perfiles dibujados por vínculo y por capas, entrada manual sin ventana), comprueba que ninguna modifica el dibujo, dibuja las
    /// vistas previas a PNG y escribe el informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>conv_probe.txt</c>).
    /// </summary>
    public class CrossConvertProbe
    {
        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static int Count(Database db)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead)) { var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e != null && !e.IsErased) n++; }
                tr.Commit();
            }
            return n;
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

        [CommandMethod("ITCP", "ITPRUEBACONV", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string src = Environment.GetEnvironmentVariable("ITCP_EJEMPLOS");
            src = Path.Combine(string.IsNullOrWhiteSpace(src) ? @"C:\MDT25_Ejemplos" : src, "Ejemplo11");
            string work = Path.Combine(outDir, "conv_probe_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                string tra = Path.Combine(src, "Solera.TRA"), eje = Path.Combine(src, "Solera.EJE"), lonf = Path.Combine(src, "Solera.LON"), sup = Path.Combine(src, "Solera.SUP");
                if (!File.Exists(tra) || !File.Exists(eje) || !File.Exists(lonf) || !File.Exists(sup)) { sb.AppendLine("OMITIDO No están los ficheros de Solera en " + src + " (variable ITCP_EJEMPLOS)."); return; }
                Directory.CreateDirectory(work);
                EraseAll(db);
                var axis = CrossCommands.LoadAxisFile(eje);
                var surface = SurfaceIO.Load(sup);
                var orig = TraFile.Read(tra);
                int n0 = Count(db);

                // Longitudinal
                string outLon = Path.Combine(work, "lon.TRA");
                string m1 = CrossConvertCommands.RunConvLon(new CrossConvLonOptions { LonFile = lonf, OutputFile = outLon, PkInterval = 50, VertexInterval = 5, LeftWidth = 20, RightWidth = 15, LeftSlope = 10, RightSlope = -5, Singular = true });
                var lon = TraFile.Read(outLon);
                Check(sb, ref bad, "Longitudinal: 99 cortes con el eje con código Eje", lon.Profiles.Count == 99 && lon.Profiles[0].Points.Count(t => t.Layer == "Eje") == 1, m1);
                string sameBak = null;
                try { CrossConvertCommands.RunConvLon(new CrossConvLonOptions { LonFile = lonf, OutputFile = outLon }); } catch (IOException ex) { sameBak = ex.Message; }
                Check(sb, ref bad, "Longitudinal: no sobrescribe sin pedirlo", sameBak != null, sameBak);
                CrossConvertCommands.RunConvLon(new CrossConvLonOptions { LonFile = lonf, OutputFile = outLon, Overwrite = true, PkInterval = 100, Singular = false });
                Check(sb, ref bad, "Longitudinal: sobrescribir deja una copia .BAK", File.Exists(Path.ChangeExtension(outLon, ".BAK")), "");

                // Interpolar
                string outInt = Path.Combine(work, "interp.TRA");
                string m2 = CrossConvertCommands.RunInterpolate(new CrossInterpolateCadOptions { SourceFile = tra, OutputFile = outInt, Interval = 0.5 });
                var interp = TraFile.Read(outInt);
                Check(sb, ref bad, "Interpolar: más cortes que los 194 originales y todos los originales presentes", interp.Profiles.Count > orig.Profiles.Count && orig.Profiles.All(p => interp.Profiles.Any(q => Math.Abs(q.Pk - p.Pk) < 1e-6)), m2.Split('\n')[0]);

                // Sección sencilla
                string outSec = Path.Combine(work, "sec.TRA");
                string m3 = CrossConvertCommands.RunConvSection(new CrossConvSectionOptions { TerrainFile = tra, OutputFile = outSec, AxisElevation = 1233.8, LeftCant = 2, RightCant = -3, LeftPlatform = 5, RightPlatform = 4 }, null);
                var sec = TraFile.Read(outSec);
                Check(sb, ref bad, "Sección sencilla: cinco vértices por corte", sec.Profiles.Count == orig.Profiles.Count && sec.Profiles.All(p => p.Points.Count == 5), m3);
                string outRas = Path.Combine(work, "secras.TRA");
                string m3b = CrossConvertCommands.RunConvSection(new CrossConvSectionOptions { TerrainFile = tra, OutputFile = outRas, GradeFile = Path.Combine(src, "Solera.RAS"), CantFile = Path.Combine(src, "solera.PER"), LeftPlatform = 5, RightPlatform = 4 }, null);
                Check(sb, ref bad, "Sección sencilla con rasante y peraltes de fichero", TraFile.Read(outRas).Profiles.Count > 0, m3b);

                // Puntos: una rejilla de puntos sobre la superficie junto al eje
                var pts = new List<PointRecord>();
                int k = 0;
                for (double pk = 0; pk <= axis.EndPk; pk += 7)
                    foreach (double off in new[] { -9.0, -3.0, 2.5, 8.0 })
                    {
                        var q = CrossPlanDraw.At(AxisQuery.PointAt(axis, pk), off);
                        double z;
                        if (surface.TryGetZ(q.X, q.Y, out z)) pts.Add(new PointRecord { Name = (++k).ToString(), X = q.X, Y = q.Y, Z = z, Code = "T" });
                    }
                string outPun = Path.Combine(work, "pun.TRA");
                string m4 = CrossConvertCommands.RunConvPoints(new CrossConvPointsOptions { OutputFile = outPun, Width = 30, Strip = 3, Interval = 20 }, axis, pts);
                var pun = TraFile.Read(outPun);
                Check(sb, ref bad, "Puntos: cortes con vértices ordenados por distancia y código «T,n»", pun.Profiles.Count > 10 && pun.Profiles.All(p => p.Points.Zip(p.Points.Skip(1), (a, b) => a.Offset <= b.Offset).All(x => x)) && pun.Profiles[0].Points[0].Layer.StartsWith("T,"), m4);

                // Planta: tres líneas normales al eje de 30 m
                var cuts = new List<PlanCut>();
                foreach (double pk in new[] { 40.0, 100.0, 160.0 })
                {
                    var l = CrossPlanDraw.At(AxisQuery.PointAt(axis, pk), -30); var r = CrossPlanDraw.At(AxisQuery.PointAt(axis, pk), 30);
                    cuts.Add(new PlanCut { X1 = l.X, Y1 = l.Y, X2 = r.X, Y2 = r.Y });
                }
                string outPl = Path.Combine(work, "planta.TRA");
                string m5 = CrossConvertCommands.RunConvPlan(new CrossConvPlanOptions { OutputFile = outPl }, axis, surface, cuts);
                var pl = TraFile.Read(outPl);
                Check(sb, ref bad, "Planta: tres cortes en los P.K. de las líneas con código MDT", pl.Profiles.Count == 3 && pl.Profiles.All(p => p.Points.All(t => t.Layer == "MDT")) && Math.Abs(pl.Profiles[1].Pk - 100) < 0.26, m5);

                // Perfiles dibujados: dibujar 12 perfiles y convertir por vínculo y por capas
                var small = new TraDocument(); small.HeaderLines.AddRange(orig.HeaderLines); small.Profiles.AddRange(orig.Profiles.Take(12));
                string small12 = Path.Combine(work, "pequeno.TRA"); TraFile.Write(small, small12, true);
                CrossDrawCommands.RunDraw(new CrossDrawCadOptions { TraFile = small12, AxisFile = eje, Title = "PRB-CONV", Rows = 3, Columns = 4 }, new XYZ(0, 0, 0));
                int nDraw = Count(db);
                string outDib = Path.Combine(work, "dib.TRA");
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var link = CrossLink.Find(CrossDrawService.LoadLinks(tr, db).Values, "PRB-CONV").FirstOrDefault();
                    if (link == null) throw new InvalidOperationException("sin vínculo");
                    string m6 = CrossConvertCommands.RunConvDrawing(new CrossConvDrawingOptions { Source = OrigenPerfilesDibujados.Vinculo, OutputFile = outDib }, link, tr, db);
                    var dib = TraFile.Read(outDib);
                    Check(sb, ref bad, "Perfiles dibujados (vínculo): ida y vuelta de 12 perfiles a ±1 mm", dib.Profiles.Count == 12 && small.Profiles.Zip(dib.Profiles, (a, b) => a.Points.Count == b.Points.Count && a.Points.Zip(b.Points, (x, y) => Math.Abs(x.Offset - y.Offset) < 1e-3 && Math.Abs(x.Elevation - y.Elevation) < 1e-3).All(z => z)).All(z => z), m6.Split('\n')[0]);
                    string outCap = Path.Combine(work, "cap.TRA");
                    string m7 = CrossConvertCommands.RunConvDrawing(new CrossConvDrawingOptions { Source = OrigenPerfilesDibujados.Capas, OutputFile = outCap, VerticalFactor = 1 }, null, tr, db);
                    var cap = TraFile.Read(outCap);
                    Check(sb, ref bad, "Perfiles dibujados (capas): 12 perfiles con los mismos P.K.", cap.Profiles.Count == 12 && small.Profiles.Zip(cap.Profiles, (a, b) => Math.Abs(a.Pk - b.Pk) < 1e-3).All(z => z), m7.Split('\n')[0]);
                    tr.Commit();
                }
                Check(sb, ref bad, "Ninguna conversión modifica el dibujo", Count(db) == nDraw, Count(db) + " entidades");

                // Entrada manual sin ventana
                int idx;
                var man = CrossManual.Insert(new TraDocument(), 10, -3, 100.5, "AB", out idx);
                man = CrossManual.Insert(man, 10, 4, 99.2, null, out idx);
                string outMan = Path.Combine(work, "manual.TRA");
                CrossEdit.Save(man, outMan, true);
                var mb = TraFile.Read(outMan);
                Check(sb, ref bad, "Entrada manual: dos vértices en el P.K. 10 con el código heredado", mb.Profiles.Count == 1 && mb.Profiles[0].Points.Count == 2 && mb.Profiles[0].Points[1].Layer == "AB", "");

                // Vistas previas a PNG
                foreach (var t in new[] { typeof(CrossConvLonOptions), typeof(CrossConvPointsOptions), typeof(CrossConvSectionOptions), typeof(CrossInterpolateCadOptions), typeof(CrossConvPlanOptions), typeof(CrossConvDrawingOptions), typeof(CrossManualOptions) })
                {
                    string png = Path.Combine(outDir, "conv_preview_" + t.Name + ".png");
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
                var st = AppSettings.Current.Transversales;
                Check(sb, ref bad, "Ajustes: sección Transversales con las opciones de los siete comandos", st.ConvLon != null && st.ConvPoints != null && st.ConvSection != null && st.Interpolate != null && st.ConvPlan != null && st.ConvDrawing != null && st.Manual != null, "");
            }
            catch (System.Exception ex)
            {
                sb.AppendLine("FALLO excepción: " + ex);
                bad++;
            }
            finally
            {
                try { EraseAll(db); } catch { }
                try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "conv_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
