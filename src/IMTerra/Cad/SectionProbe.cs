using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.SectionProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para las secciones de la spec 007 (<c>ITPRUEBASEC</c>): con un eje, una rasante sobre un perfil y una superficie inclinada en memoria ejecuta
    /// la planta, las transversales, la superficie y la exportación del .TRA con las mismas rutinas que los comandos; borra lo creado y escribe el informe en
    /// <c>ITCP_PRUEBA_SALIDA</c> (<c>secciones_probe.txt</c>).
    /// </summary>
    public class SectionProbe
    {
        const string Prefix = "PRB-SEC", VLayer = "PRB-SEC-V", ELayer = "PRB-SEC-EJE", GLayer = "PRB-SEC-RAS";

        static int Erase(Database db, string layerPrefix, bool onlyCount)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
                var ids = new List<ObjectId>();
                foreach (ObjectId id in ms)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && !e.IsErased && e.Layer.StartsWith(layerPrefix, StringComparison.OrdinalIgnoreCase)) ids.Add(id);
                }
                n = ids.Count;
                if (!onlyCount) foreach (var id in ids) tr.GetObject(id, OpenMode.ForWrite).Erase();
                tr.Commit();
            }
            return n;
        }

        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static ObjectId DrawPoly(Database db, IList<double> x, IList<double> y, string layer)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                CadUtil.EnsureLayer(tr, db, layer, 3);
                var pl = new Polyline { Layer = layer };
                for (int i = 0; i < x.Count; i++) pl.AddVertexAt(i, new Point2d(x[i], y[i]), 0, 0, 0);
                var id = CadUtil.Add(tr, CadUtil.ModelSpace(tr, db, OpenMode.ForWrite), pl);
                tr.Commit();
                return id;
            }
        }

        static ObjectId FirstPolyOnLayer(Database db, string layer)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Polyline;
                    if (e != null && !e.IsErased && e.Layer == layer) return id;
                }
                tr.Commit();
            }
            return ObjectId.Null;
        }

        [CommandMethod("ITCP", "ITPRUEBASEC", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_probe_sec_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmp);
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            try
            {
                Erase(db, "PRB-", false);

                // perfil de muestra y rasante (PK 1000 a 1300)
                var o = new LongProfileOptions { StartPk = 1000, Exaggeration = 10, LayerPrefix = "PRB-SEC-PERLON" };
                var terr = new List<ProfilePoint>();
                for (double d = 0; d <= 300 + 1e-9; d += 10) terr.Add(new ProfilePoint { Dist = d, Z = 100 });
                var al = new Alignment(new List<XYZ> { new XYZ(0, 0, 0), new XYZ(300, 0, 0) });
                var profs = new List<List<ProfilePoint>> { terr };
                var lay = ProfileDrawer.ComputeLayout(profs, o);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    ProfileDrawer.DrawLongitudinal(tr, db, "Prueba", al, new List<string> { "Terreno" }, profs, o, new Point3d(5000, 5000, 0), lay);
                    tr.Commit();
                }
                var terrId = FirstPolyOnLayer(db, "PRB-SEC-PERLON-TERRENO");
                ProfileDrawer.ProfileData prof;
                using (var tr = db.TransactionManager.StartTransaction()) { prof = ProfileDrawer.ReadProfile(tr, terrId); tr.Commit(); }
                if (prof == null) throw new InvalidOperationException("sin datos de perfil");
                var vpk = new[] { 1000.0, 1100, 1200, 1300 }; var vz = new[] { 100.0, 102, 99, 101 };
                var vx = new double[4]; var vy = new double[4];
                for (int i = 0; i < 4; i++) prof.Frame.ToDrawing(vpk[i], vz[i], out vx[i], out vy[i]);
                var vid = DrawPoly(db, vx, vy, VLayer);
                ObjectId gid;
                GradeCommands.RunDefine(db, terrId, vid, new GradeDefineOptions { Name = "RasanteSec", WithCurves = false, Layer = GLayer, Labels = false, Guitar = false, Export = false }, out gid);

                // eje de 006a sobre el mismo recorrido
                var eid = DrawPoly(db, new[] { 0.0, 300.0 }, new[] { 0.0, 0.0 }, ELayer);
                ObjectId axId;
                AxisCommands.RunConvert(db, eid, new AxisConvertOptions { Name = "EjeSec", StartPk = 1000, InsertCurves = false, KeepOriginal = false, Layer = ELayer }, out axId);

                // superficie inclinada en memoria: z = 99 + 0,02·x (cruza la rasante de desmonte a terraplén)
                double[] xs = { -60, 360, 360, -60 }, ys = { -100, -100, 100, 100 };
                double[] zs = xs.Select(x => 99 + 0.02 * x).ToArray();
                SurfaceManager.SetInMemory(db, new Tin(xs, ys, zs, new[] { 0, 1, 2, 0, 2, 3 }));

                // planta
                string mp = SectionCommands.RunPlan(db, axId, gid, new SectionPlanOptions { LayerPrefix = Prefix + "-PL", Interval = 5 });
                int lines = Erase(db, Prefix + "-PL", true);
                Check(sb, ref bad, "Planta: líneas 3D por código de 61 secciones (PK 1000 a 1300)", mp.Contains("61 secciones") && lines >= 8, mp.Split('\n')[0] + " (" + lines + " entidades)");

                // transversales
                string md = SectionCommands.RunDraw(db, axId, gid, new Point3d(0, -500, 0), new SectionDrawOptions { Layer = Prefix + "-DIB", Interval = 5, Columns = 10, Spacing = 80 });
                int draw = Erase(db, Prefix + "-DIB", true);
                Check(sb, ref bad, "Transversales: 61 secciones con terreno, proyecto y rótulo", md.Contains("61 dibujadas") && draw >= 61 * 3, md.Split('\n')[0] + " (" + draw + " entidades)");

                // superficie
                string ms = SectionCommands.RunSurface(db, axId, gid, new SectionSurfaceOptions { Layer = Prefix + "-SUP", Interval = 5 });
                int faces = Erase(db, Prefix + "-SUP", true);
                Check(sb, ref bad, "Superficie de proyecto: caras 3D entre secciones", ms.Contains("caras 3D") && faces >= 60 * 8, ms.Split('\n')[0] + " (" + faces + " caras)");

                // exportar
                string tra = Path.Combine(tmp, "Modif.TRA");
                string me = SectionCommands.RunExport(db, axId, gid, new SectionExportOptions { File = tra, Interval = 5 });
                var doc = TraFile.Read(tra);
                var codes = new HashSet<string>(doc.Profiles.SelectMany(p => p.Points).Select(p => p.Layer));
                Check(sb, ref bad, "Exportar: 61 perfiles con los códigos de el programa de referencia", doc.Profiles.Count == 61 && new[] { "0", "30", "45", "48", "80" }.All(codes.Contains) && (codes.Contains("139") || codes.Contains("119")), me.Split('\n')[0] + " códigos " + string.Join(" ", codes.OrderBy(c => c)));
                Check(sb, ref bad, "El eje queda a la cota de rasante en el primer perfil (100)", doc.Profiles[0].Points.Any(p => p.Layer == "0" && Math.Abs(p.Elevation - 100) < 1e-3), "");

                // nivel Tierra
                string tra2 = Path.Combine(tmp, "Tierra.TRA");
                SectionCommands.RunExport(db, axId, gid, new SectionExportOptions { File = tra2, Interval = 5, Level = NivelSeccion.Tierra });
                var doc2 = TraFile.Read(tra2);
                Check(sb, ref bad, "Nivel Tierra: el eje queda 0,4 m bajo la rasante", doc2.Profiles[0].Points.Any(p => p.Layer == "0" && Math.Abs(p.Elevation - 99.6) < 1e-3), "");

                // vista previa del cuadro: se dibuja a un PNG (Firme y Tierra) y no debe fallar
                foreach (var lvl in new[] { NivelSeccion.Firme, NivelSeccion.Tierra })
                {
                    string png = Path.Combine(outDir, "secciones_preview_" + lvl + ".png");
                    bool okp = false;
                    try
                    {
                        var pv = Previews.For(typeof(SectionPlanOptions));
                        using (var bmp = new System.Drawing.Bitmap(560, 420))
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            pv(g, new System.Drawing.Rectangle(0, 0, 560, 420), new SectionPlanOptions { Level = lvl });
                            bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                        }
                        okp = File.Exists(png);
                    }
                    catch (System.Exception ex) { sb.AppendLine("  " + ex.Message); }
                    Check(sb, ref bad, "Vista previa " + lvl + " dibujada", okp, png);
                }

                // errores
                bool noFile = false; try { SectionCommands.RunExport(db, axId, gid, new SectionExportOptions { File = "" }); } catch (FormatException) { noFile = true; }
                Check(sb, ref bad, "Sin fichero de salida: error", noFile, "");
                bool badVec = false; try { SectionCommands.RunPlan(db, axId, gid, new SectionPlanOptions { LeftVectors = "Z 2 -2" }); } catch (FormatException) { badVec = true; }
                Check(sb, ref bad, "Vector no válido: error", badVec, "");
                bool noOver = false; try { SectionCommands.RunExport(db, axId, gid, new SectionExportOptions { File = tra, Overwrite = false }); } catch (IOException) { noOver = true; }
                Check(sb, ref bad, "No sobrescribe un .TRA existente", noOver, "");
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); bad++; }
            finally
            {
                try { Erase(db, "PRB-", false); } catch { }
                try { SurfaceManager.Forget(db); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "secciones_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
