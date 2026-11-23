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

[assembly: CommandClass(typeof(IMTerra.Cad.UtilProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para las utilidades de la spec 029b (<c>ITPRUEBAUTIL</c>): con una superficie sintética (plano z = 10 + 0,1·x) eleva una línea, una polilínea con
    /// arco y un punto fuera de la superficie, un arco y una polilínea 3D; mide y rotula longitudes; rotula pendientes; aísla y limpia capas (también congeladas y
    /// bloqueadas) con listas .CAP; dibuja las vistas previas a PNG; después restaura el estado de las capas, borra lo creado y escribe el informe en
    /// <c>ITCP_PRUEBA_SALIDA</c> (<c>util_probe.txt</c>). Úsese en un dibujo nuevo.
    /// </summary>
    public class UtilProbe
    {
        const string LA = "PRB-UTIL-A", LB = "PRB-UTIL-B", LC = "PRB-UTIL-C", L1 = "PRB-UTIL-L1", L2 = "PRB-UTIL-L2", L3 = "PRB-UTIL-L3", LUp = "PRB-UTIL-UP", LDown = "PRB-UTIL-DOWN";

        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
        }

        static List<Entity> OnLayer(Transaction tr, Database db, string layer)
        {
            var res = new List<Entity>();
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e != null && !e.IsErased && string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase)) res.Add(e);
            }
            return res;
        }

        static List<ObjectId> IdsOn(Transaction tr, Database db, params string[] layers)
        {
            var res = new List<ObjectId>();
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e != null && !e.IsErased && layers.Any(l => string.Equals(l, e.Layer, StringComparison.OrdinalIgnoreCase))) res.Add(id);
            }
            return res;
        }

        static List<Point3d> Pts3d(Transaction tr, Polyline3d p)
        {
            var l = new List<Point3d>();
            foreach (ObjectId vid in p) { var v = tr.GetObject(vid, OpenMode.ForRead) as PolylineVertex3d; if (v != null) l.Add(v.Position); }
            return l;
        }

        static string Rm(string s) { return (s ?? "").Replace("\r", "").Replace("\n", "|"); }

        [CommandMethod("ITCP", "ITPRUEBAUTIL", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_probe_util_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmp);
            var sb = new StringBuilder();
            var db = CadUtil.Doc.Database;
            int bad = 0;
            var layerState = new Dictionary<string, bool[]>(); // nombre -> {congelada, bloqueada}
            string currentLayer = null;
            try
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    foreach (ObjectId id in lt) { var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead); layerState[l.Name] = new[] { l.IsFrozen, l.IsLocked }; }
                    currentLayer = ((LayerTableRecord)tr.GetObject(db.Clayer, OpenMode.ForRead)).Name;
                    tr.Commit();
                }

                // ---- superficie sintética: plano z = 10 + 0,1·x sobre 0..200
                int dup;
                var tin = TinBuilder.Build(new List<XYZ> { new XYZ(0, 0, 10), new XYZ(200, 0, 30), new XYZ(200, 200, 30), new XYZ(0, 200, 10) }, new TinBuildOptions(), out dup);
                ObjectId idLine, idPl, idArc, idP3;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var l in new[] { LA, LB, LC }) CadUtil.EnsureLayer(tr, db, l, 7);
                    var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
                    idLine = CadUtil.Add(tr, ms, new Line(new Point3d(20, 20, 0), new Point3d(60, 40, 0)) { Layer = LA });
                    var pl = new Polyline { Layer = LB, Elevation = 5, ColorIndex = 2 };
                    pl.AddVertexAt(0, new Point2d(20, 60), 0, 0, 0);
                    pl.AddVertexAt(1, new Point2d(100, 60), -0.5, 0, 0);
                    pl.AddVertexAt(2, new Point2d(150, 100), 0, 0, 0);
                    pl.AddVertexAt(3, new Point2d(250, 100), 0, 0, 0);
                    idPl = CadUtil.Add(tr, ms, pl);
                    idArc = CadUtil.Add(tr, ms, new Arc(new Point3d(100, 150, 0), 30, 0, Math.PI) { Layer = LC });
                    var pts = new Point3dCollection { new Point3d(20, 180, 0), new Point3d(60, 180, 0), new Point3d(100, 180, 0) };
                    idP3 = CadUtil.Add(tr, ms, new Polyline3d(Poly3dType.SimplePoly, pts, false) { Layer = LA });
                    tr.Commit();
                }
                var allIds = new List<ObjectId> { idLine, idPl, idArc, idP3 };

                // ---- elevar a la superficie (T2)
                var eo = new ElevOptions { Include3D = false, MaxSag = 0.05, ChangeColor = false };
                string m1 = UtilCommands.RunElevate(db, tin, allIds, eo);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ln = (Line)tr.GetObject(idLine, OpenMode.ForRead);
                    Check(sb, ref bad, "Elevar: la línea toma la cota del plano en sus extremos (12 y 16)", Math.Abs(ln.StartPoint.Z - 12) < 1e-6 && Math.Abs(ln.EndPoint.Z - 16) < 1e-6, "z " + ln.StartPoint.Z.ToString("0.###", CultureInfo.InvariantCulture) + " y " + ln.EndPoint.Z.ToString("0.###", CultureInfo.InvariantCulture) + " — " + Rm(m1));
                    var b = OnLayer(tr, db, LB);
                    var p3b = b.OfType<Polyline3d>().FirstOrDefault();
                    Check(sb, ref bad, "Elevar: la LWPOLYLINE pasa a polilínea 3D en su capa y con su color", b.Count == 1 && p3b != null && p3b.Layer == LB && p3b.ColorIndex == 2, b.Count + " entidades en " + LB);
                    if (p3b != null)
                    {
                        var pts = Pts3d(tr, p3b);
                        var inside = pts.Where(p => p.X <= 200).ToList();
                        Check(sb, ref bad, "Elevar: el tramo con bulge se discretiza (más de 4 vértices) y los puntos dentro toman la cota 10 + 0,1·x", pts.Count > 6 && inside.All(p => Math.Abs(p.Z - (10 + 0.1 * p.X)) < 1e-6), pts.Count + " vértices");
                        Check(sb, ref bad, "Elevar: el vértice fuera de la superficie conserva su cota (5)", Math.Abs(pts[pts.Count - 1].X - 250) < 1e-9 && Math.Abs(pts[pts.Count - 1].Z - 5) < 1e-9, "último vértice " + pts[pts.Count - 1].X + ", z " + pts[pts.Count - 1].Z);
                    }
                    var c = OnLayer(tr, db, LC);
                    var p3c = c.OfType<Polyline3d>().FirstOrDefault();
                    Check(sb, ref bad, "Elevar: el arco pasa a polilínea 3D con la cota del plano", c.Count == 1 && p3c != null && Pts3d(tr, p3c).Count > 8 && Pts3d(tr, p3c).All(p => Math.Abs(p.Z - (10 + 0.1 * p.X)) < 1e-6), c.Count + " entidades en " + LC);
                    var p3 = (Polyline3d)tr.GetObject(idP3, OpenMode.ForRead);
                    Check(sb, ref bad, "Elevar: la polilínea 3D no se toca si no se marca «incluir 3D» y se avisa", Pts3d(tr, p3).All(p => Math.Abs(p.Z) < 1e-12) && m1.Contains("no se han tocado"), "");
                    tr.Commit();
                }
                Check(sb, ref bad, "Elevar: el mensaje cuenta 1 línea, 1 polilínea, 1 arco y los puntos fuera", m1.Contains("1 líneas") && m1.Contains("1 polilíneas") && m1.Contains("1 arcos") && m1.Contains("1 de "), Rm(m1));
                string m2 = UtilCommands.RunElevate(db, tin, new[] { idP3 }, new ElevOptions { Include3D = true, ChangeColor = true, ColorIndex = 3 });
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var p3 = (Polyline3d)tr.GetObject(idP3, OpenMode.ForRead);
                    var q = Pts3d(tr, p3);
                    Check(sb, ref bad, "Elevar con «incluir 3D»: se mueven los vértices (12, 16, 20) y cambia el color a 3", q.Count == 3 && Math.Abs(q[0].Z - 12) < 1e-6 && Math.Abs(q[2].Z - 20) < 1e-6 && p3.ColorIndex == 3, Rm(m2));
                    tr.Commit();
                }
                bool noSurf = false; try { UtilCommands.RunElevate(db, null, allIds, eo); } catch (InvalidOperationException) { noSurf = true; }
                Check(sb, ref bad, "Elevar sin superficie: error", noSurf, "");

                // ---- longitud de polilíneas (T3)
                string ml = UtilCommands.RunLength(db, new[] { idP3 }, new LengthOptions { Show = RotuloLongitud.Ambos, ShowName = true, TextHeight = 1.5, Layer = "", Draw = true });
                string leg = (40.0 * 40 + 4 * 4).ToString();
                double l3 = 2 * Math.Sqrt(40.0 * 40 + 4 * 4);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var txt = OnLayer(tr, db, LA).OfType<MText>().ToList();
                    string expect = "Pol 1\\PDist 2D:80.000\\PDist 3D:" + l3.ToString("0.000", CultureInfo.InvariantCulture);
                    Check(sb, ref bad, "Longitud: texto en el primer vértice, en la capa de la polilínea y como el de el programa de referencia (Pol n / Dist 2D / Dist 3D)", txt.Count == 1 && txt[0].Contents == expect && Math.Abs(txt[0].Location.X - 20) < 1e-9 && Math.Abs(txt[0].TextHeight - 1.5) < 1e-9, txt.Count > 0 ? txt[0].Contents.Replace("\\P", "|") : "sin texto");
                    tr.Commit();
                }
                Check(sb, ref bad, "Longitud: el listado trae los totales 2D y 3D", ml.Contains("Longitud Total en 2D: 80.000") && ml.Contains("Longitud Total en 3D: " + l3.ToString("0.000", CultureInfo.InvariantCulture)), Rm(ml));
                UtilCommands.RunLength(db, new[] { idP3 }, new LengthOptions { Show = RotuloLongitud.L2D, ShowName = false, Layer = LC, Draw = true });
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var txt = OnLayer(tr, db, LC).OfType<MText>().ToList();
                    Check(sb, ref bad, "Longitud: solo 2D, sin nombre y en la capa elegida", txt.Count == 1 && txt[0].Contents == "Dist 2D:80.000", txt.Count > 0 ? txt[0].Contents : "sin texto");
                    tr.Commit();
                }
                string mnd = UtilCommands.RunLength(db, new[] { idP3 }, new LengthOptions { Draw = false });
                using (var tr = db.TransactionManager.StartTransaction()) { Check(sb, ref bad, "Longitud sin dibujar: no se crean textos nuevos", OnLayer(tr, db, LA).OfType<MText>().Count() == 1, ""); tr.Commit(); }
                bool noPol = false; try { UtilCommands.RunLength(db, new ObjectId[0], new LengthOptions()); } catch (InvalidOperationException) { noPol = true; }
                Check(sb, ref bad, "Longitud sin polilíneas: error", noPol, "");

                // ---- pendiente (T5)
                var so = new SlopeMarkOptions { TextHeight = 1.5, Arrow = true, LayerUp = LUp, LayerDown = LDown };
                string mp = UtilCommands.RunSlopes(db, new List<double[]> { new[] { 0.0, 0, 12, 20, 0, 10 }, new[] { 0.0, 10, 10, 20, 10, 12 }, new[] { 5.0, 5, 0, 5, 5, 3 } }, so);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var down = OnLayer(tr, db, LDown); var up = OnLayer(tr, db, LUp);
                    var tD = down.OfType<MText>().FirstOrDefault(); var tU = up.OfType<MText>().FirstOrDefault();
                    Check(sb, ref bad, "Pendiente: «-10.0%» en la capa de pendientes negativas y «10.0%» en la de positivas", tD != null && tD.Contents == "-10.0%" && tU != null && tU.Contents == "10.0%", (tD != null ? tD.Contents : "-") + " / " + (tU != null ? tU.Contents : "-") + " — " + mp);
                    Check(sb, ref bad, "Pendiente: una flecha triangular por tramo", down.OfType<Polyline>().Count() == 1 && up.OfType<Polyline>().Count() == 1 && down.OfType<Polyline>().First().NumberOfVertices == 3 && down.OfType<Polyline>().First().Closed, "");
                    Check(sb, ref bad, "Pendiente: el tramo sin longitud en planta se salta", mp.Contains("1 tramos sin longitud"), Rm(mp));
                    tr.Commit();
                }
                var lcols = new Dictionary<string, short>();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    short cu = ((LayerTableRecord)tr.GetObject(lt[LUp], OpenMode.ForRead)).Color.ColorIndex, cd = ((LayerTableRecord)tr.GetObject(lt[LDown], OpenMode.ForRead)).Color.ColorIndex;
                    Check(sb, ref bad, "Pendiente: las capas se crean azul (positivas) y rojo (negativas)", cu == 5 && cd == 1, cu + " / " + cd);
                    tr.Commit();
                }
                bool noSeg = false; try { UtilCommands.RunSlopes(db, new List<double[]>(), so); } catch (InvalidOperationException) { noSeg = true; }
                Check(sb, ref bad, "Pendiente sin tramos: error", noSeg, "");

                // ---- aislar y limpiar capas (T4)
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (var l in new[] { L1, L2, L3 }) CadUtil.EnsureLayer(tr, db, l, 7);
                    var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
                    foreach (var l in new[] { L1, L2, L3 })
                    {
                        CadUtil.Add(tr, ms, new Line(new Point3d(0, 0, 0), new Point3d(10, 10, 0)) { Layer = l });
                        CadUtil.Add(tr, ms, new Line(new Point3d(0, 5, 0), new Point3d(10, 15, 0)) { Layer = l });
                    }
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    var r2 = (LayerTableRecord)tr.GetObject(lt[L2], OpenMode.ForWrite);
                    // la capa 0 pasa a ser la actual (para comprobar que la actual cambia a la primera elegida)
                    db.Clayer = lt["0"];
                    tr.Commit();
                }
                string cap = Path.Combine(tmp, "prueba.CAP");
                string mi = UtilCommands.RunLayers(db, new LayerPickOptions { Layers = L1, SaveFile = cap }, null, true);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    Func<string, LayerTableRecord> L = n => (LayerTableRecord)tr.GetObject(lt[n], OpenMode.ForRead);
                    Check(sb, ref bad, "Aislar: la capa elegida queda visible y las demás congeladas", !L(L1).IsFrozen && L(L2).IsFrozen && L(L3).IsFrozen && L(LA).IsFrozen, Rm(mi));
                    Check(sb, ref bad, "Aislar: la capa 0 no se congela y la actual pasa a ser la primera elegida", !L("0").IsFrozen && ((LayerTableRecord)tr.GetObject(db.Clayer, OpenMode.ForRead)).Name == L1, ((LayerTableRecord)tr.GetObject(db.Clayer, OpenMode.ForRead)).Name);
                    tr.Commit();
                }
                Check(sb, ref bad, "Aislar: el .CAP guardado tiene el formato de el programa de referencia (una capa por línea, CRLF)", File.Exists(cap) && File.ReadAllText(cap) == L1 + "\r\n", File.Exists(cap) ? Rm(File.ReadAllText(cap)) : "sin fichero");
                File.WriteAllText(cap, L2 + "\r\nNO-EXISTE\r\n" + L3 + "\r\n");
                string mc = UtilCommands.RunLayers(db, new LayerPickOptions { LoadFile = cap }, null, true);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    Func<string, LayerTableRecord> L = n => (LayerTableRecord)tr.GetObject(lt[n], OpenMode.ForRead);
                    Check(sb, ref bad, "Aislar con .CAP: se descongelan las de la lista, se congela la anterior y se avisa de la que no existe", !L(L2).IsFrozen && !L(L3).IsFrozen && L(L1).IsFrozen && mc.Contains("NO-EXISTE"), Rm(mc));
                    tr.Commit();
                }
                // limpiar: una capa bloqueada y otra congelada
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    ((LayerTableRecord)tr.GetObject(lt[L2], OpenMode.ForWrite)).IsLocked = true;
                    ((LayerTableRecord)tr.GetObject(lt[L1], OpenMode.ForWrite)).IsFrozen = true;
                    tr.Commit();
                }
                string mcl = UtilCommands.RunLayers(db, new LayerPickOptions { Layers = L1 + "," + L2 }, null, false);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                    var l2 = (LayerTableRecord)tr.GetObject(lt[L2], OpenMode.ForRead); var l1 = (LayerTableRecord)tr.GetObject(lt[L1], OpenMode.ForRead);
                    Check(sb, ref bad, "Limpiar: borra las entidades de capas bloqueada y congelada (4 entidades) y deja las capas como estaban", OnLayer(tr, db, L1).Count == 0 && OnLayer(tr, db, L2).Count == 0 && OnLayer(tr, db, L3).Count == 2 && l2.IsLocked && l1.IsFrozen, Rm(mcl));
                    tr.Commit();
                }
                // por entidades designadas
                ObjectId pick;
                using (var tr = db.TransactionManager.StartTransaction()) { pick = OnLayer(tr, db, L3).Select(e => e.ObjectId).First(); tr.Commit(); }
                string mpk = UtilCommands.RunLayers(db, new LayerPickOptions { Layers = "" }, new[] { pick }, false);
                using (var tr = db.TransactionManager.StartTransaction()) { Check(sb, ref bad, "Limpiar por designación de entidades: se toma la capa de la entidad", OnLayer(tr, db, L3).Count == 0, Rm(mpk)); tr.Commit(); }
                bool noLay = false; try { UtilCommands.RunLayers(db, new LayerPickOptions { Layers = "" }, null, true); } catch (InvalidOperationException) { noLay = true; }
                Check(sb, ref bad, "Aislar sin capas elegidas: error", noLay, "");

                // ---- vistas previas a PNG
                foreach (var t in new[] { typeof(ElevOptions), typeof(LengthOptions), typeof(LayerPickOptions), typeof(SlopeMarkOptions) })
                {
                    string png = Path.Combine(outDir, "util_preview_" + t.Name + ".png");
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
                    Check(sb, ref bad, "Vista previa de " + t.Name + " dibujada", okp, png);
                }
            }
            catch (System.Exception ex) { sb.AppendLine("FALLO: " + ex); bad++; }
            finally
            {
                try
                {
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                        foreach (var kv in layerState)
                            if (lt.Has(kv.Key)) { var l = (LayerTableRecord)tr.GetObject(lt[kv.Key], OpenMode.ForWrite); l.IsLocked = kv.Value[1]; l.IsFrozen = kv.Value[0]; }
                        foreach (var n in new[] { LA, LB, LC, L1, L2, L3, LUp, LDown })
                            if (lt.Has(n)) { var l = (LayerTableRecord)tr.GetObject(lt[n], OpenMode.ForWrite); l.IsLocked = false; l.IsFrozen = false; }
                        if (currentLayer != null && lt.Has(currentLayer)) db.Clayer = lt[currentLayer];
                        foreach (var id in IdsOn(tr, db, LA, LB, LC, L1, L2, L3, LUp, LDown)) tr.GetObject(id, OpenMode.ForWrite).Erase();
                        tr.Commit();
                    }
                }
                catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "util_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
