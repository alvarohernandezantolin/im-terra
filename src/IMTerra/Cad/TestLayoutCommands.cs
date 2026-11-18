using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.TestLayoutCommands))]

namespace IMTerra.Cad
{
    /// <summary>Pruebas sin interfaz de la retícula y de la escala del cajetín (accoreconsole).</summary>
    public class TestLayoutCommands
    {
        static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        static List<string> Layouts(Database db)
        {
            var res = new List<string>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                foreach (DBDictionaryEntry e in dict)
                    if (!string.Equals(e.Key, "Model", StringComparison.OrdinalIgnoreCase)) res.Add(e.Key);
                tr.Commit();
            }
            return res;
        }

        sealed class Txt { public string S; public double X, Y; }

        /// <summary>
        /// Compara, ventana a ventana, la retícula que dibujaría Terra con la que ya hay en el dibujo (hecha con
        /// RETICULA.lsp en la capa MARCO COORDENADAS): mismo texto en el mismo sitio. Para validar el giro con
        /// ventanas reales del usuario (p. ej. una copia de PRUEBA_LISP.dwg).
        /// </summary>
        [CommandMethod("ITCP", "ITPRUEBARETICULA", CommandFlags.Modal)]
        public void CompareWithLisp()
        {
            var db = CadUtil.Doc.Database;
            string layer = AppSettings.Current.Grid.Layer;
            int total = 0, matched = 0;
            foreach (var name in Layouts(db))
            {
                LayoutManager.Current.CurrentLayout = name;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var space = ViewportService.CurrentSpace(tr, db);
                    var lay = (Layout)tr.GetObject(space.LayoutId, OpenMode.ForRead);
                    var vps = lay.GetViewports();
                    ObjectId paper = vps != null && vps.Count > 0 ? vps[0] : ObjectId.Null;
                    var texts = new List<Txt>();
                    var vpList = new List<Viewport>();
                    foreach (ObjectId id in space)
                    {
                        var ent = tr.GetObject(id, OpenMode.ForRead);
                        if (ent is DBText t && string.Equals(t.Layer, layer, StringComparison.OrdinalIgnoreCase))
                        {
                            var p = t.HorizontalMode == TextHorizontalMode.TextLeft && t.VerticalMode == TextVerticalMode.TextBase ? t.Position : t.AlignmentPoint;
                            texts.Add(new Txt { S = t.TextString, X = p.X, Y = p.Y });
                        }
                        else if (ent is Viewport vp && id != paper && vp.Width > 0 && vp.Height > 0 && vp.ViewHeight > 0) vpList.Add(vp);
                    }
                    CadUtil.Msg("Presentación " + name + ": " + vpList.Count + " ventanas, " + texts.Count + " textos de retícula.");
                    foreach (var vp in vpList)
                    {
                        var v = ViewportService.View(vp);
                        CadUtil.Msg(string.Format(CI, "  Ventana {0}: {1:0.##}x{2:0.##} 1:{3}  TwistAngle {4:0.###}°  giro deducido {5:0.###}°  centro {6:0.###}, {7:0.###}  planta {8}",
                            vp.Handle, vp.Width, vp.Height, ViewportService.Scale(vp, 1000), vp.TwistAngle * 180 / Math.PI, v.Theta * 180 / Math.PI, v.MsCx, v.MsCy, ViewportService.IsPlan(vp)));
                        // Textos de coordenadas de esta ventana (arriba: centrados a +2 del borde; izquierda: a −2)
                        var top = texts.Where(t => Math.Abs(t.Y - (v.Y2 + 2)) < 0.05 && t.X >= v.X1 - 0.05 && t.X <= v.X2 + 0.05 && !t.S.Contains("ETRS")).ToList();
                        var left = texts.Where(t => Math.Abs(t.X - (v.X1 - 2)) < 0.05 && t.Y >= v.Y1 - 0.05 && t.Y <= v.Y2 + 0.05 && !t.S.Contains("ETRS")).ToList();
                        var labels = texts.Where(t => t.S.Contains("ETRS") && (Math.Abs(t.X - v.X2) < 0.05 || Math.Abs(t.X - (v.X1 - 2)) < 0.05)).ToList();
                        if (top.Count + left.Count == 0) { CadUtil.Msg("    sin retícula del LISP en esta ventana"); continue; }
                        var vals = top.Concat(left).Select(t => ParseCoord(t.S)).Where(d => !double.IsNaN(d)).Distinct().OrderBy(d => d).ToList();
                        double step = double.MaxValue;
                        foreach (var grp in new[] { top, left })
                        {
                            var vv = grp.Select(t => ParseCoord(t.S)).Where(d => !double.IsNaN(d)).OrderBy(d => d).ToList();
                            for (int i = 1; i < vv.Count; i++) if (vv[i] - vv[i - 1] > 1e-6) step = Math.Min(step, vv[i] - vv[i - 1]);
                        }
                        if (step == double.MaxValue) step = 500;
                        var edges = top.Count == 0 ? GridEdges.Vertical : left.Count == 0 ? GridEdges.Horizontal : GridEdges.Ambos;
                        foreach (double sign in new[] { 1.0, -1.0 })
                        {
                            var vs = sign > 0 ? v : new GridView(v.PsCx, v.PsCy, v.PsW, v.PsH, v.MsCx, v.MsCy, v.MsH, -v.Theta);
                            var gen = CoordinateGrid.Generate(vs, step, edges, AppSettings.Current.Grid.ToStyle(), (s, h) => 0);
                            int ok = 0;
                            foreach (var t in top.Concat(left))
                                if (gen.Texts.Any(g => g.Text == t.S && Math.Abs(g.X - t.X) < 0.01 && Math.Abs(g.Y - t.Y) < 0.01)) ok++;
                            int okLab = labels.Count(t => (t.S.StartsWith("X") ? "X" : "Y") == (Math.Abs(t.X - v.X2) < 0.05 ? gen.TopRightLabel : gen.BottomLeftLabel).Substring(0, 1));
                            CadUtil.Msg(string.Format(CI, "    paso {0} {1}: giro {2}: {3}/{4} coordenadas en su sitio, etiquetas de eje {5}/{6}",
                                step, edges, sign > 0 ? "deducido" : "con signo cambiado", ok, top.Count + left.Count, okLab, labels.Count));
                            if (sign > 0) { total += top.Count + left.Count; matched += ok; }
                        }
                    }
                    tr.Commit();
                }
            }
            CadUtil.Msg(total == 0 ? "RETICULA: no había retícula del LISP para comparar." :
                (matched == total ? "RETICULA: OK, " : "RETICULA: DIFERENCIAS, ") + matched + "/" + total + " coordenadas idénticas al LISP.");
        }

        /// <summary>
        /// Cruces de perfiles en un dibujo real: todas las líneas de las capas ITCP_CAPAS hacen de ejes (como si se
        /// designaran todas juntas) y a la vez de capas a marcar, sin «cruces con otros perfiles».
        /// </summary>
        [CommandMethod("ITCP", "ITPRUEBACRUCES", CommandFlags.Modal)]
        public void Crossings()
        {
            var db = CadUtil.Doc.Database;
            string layers = Environment.GetEnvironmentVariable("ITCP_CAPAS") ?? "PERFILES";
            var o = new LongProfileOptions { MarkOtherAxes = false, MarkLayers = layers };
            int total = 0;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var ids = ContourLabeler.CurvesOnLayers(tr, db, LayerListEditor.SplitLayers(layers)).ToArray();
                var als = ids.Select(id => ProfileCommands.AlignmentFrom(tr, id, 1)).ToList();
                var axisLines = ids.Select(id => ProfileCommands.MarkLineOf(tr, id)).ToList();
                var b = Bounds2.Empty;
                foreach (var a in als) foreach (var p in a.V) b.Add(p.X, p.Y);
                var markLines = ProfileCommands.MarkLines(tr, db, layers, b);
                for (int i = 0; i < als.Count; i++)
                {
                    var m = ProfileCommands.MarksFor(i, ids, als, axisLines, markLines, o);
                    total += m.Count;
                    CadUtil.Msg(string.Format(CI, "  eje {0} ({1:0.#} m): {2} cruces {3}", ids[i].Handle, als[i].Length, m.Count,
                        string.Join(" ", m.Select(k => k.Label + "@" + k.Dist.ToString("0.#", CI) + (k.Rgb >= 0 ? "/rgb" : "/" + k.Aci)))));
                }
                tr.Commit();
            }
            CadUtil.Msg("CRUCES: " + total);
        }

        /// <summary>
        /// Genera el dibujo de ida y vuelta entre CAD (spec 012, RF-11): 5 puntos de IM-Terra (bloque ITCP_PUNTO con atributos y
        /// datos extendidos) y un bloque AE_ESCALAS al 1:10.000 en una presentación. Se abre en otro CAD para comprobar que
        /// se leen igual (ITPUNINFO, ITPUNEXP). El guion está en docs/guion-pruebas.md.
        /// </summary>
        [CommandMethod("ITCP", "ITPRUEBADATOS", CommandFlags.Modal)]
        public void RoundTripData()
        {
            var db = CadUtil.Doc.Database;
            var lines = new[]
            {
                "P1 500000.00 4100000.00 100.00 CIMA",
                "P2 500010.50 4100000.00 101.25 CAMINO",
                "P3 500010.50 4100012.25 103.50 CAMINO",
                "P4 500000.00 4100012.25 102.00 PIE",
                "P5 500005.25 4100006.12 928.13 NIVEL"
            };
            var pts = PointFile.Parse(lines, PointFile.Guess(lines), null);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = PointService.Insert(tr, db, pts, new PointDrawOptions { Layer = "ITCP-PUNTOS", TextHeight = 0.5 });
                tr.Commit();
                CadUtil.Msg(ids.Count + " puntos creados.");
            }
        }

        static double ParseCoord(string s)
        {
            s = s.Replace(".", "").Replace(',', '.');
            return double.TryParse(s, NumberStyles.Float, CI, out double v) ? v : double.NaN;
        }

        /// <summary>
        /// Presentación sintética: ventana girada 25° (caso de la memoria) con su retícula, y cajetín AE_ESCALAS en dos
        /// presentaciones más el bloque ESCALAS de el programa de referencia, que no debe tocarse.
        /// </summary>
        [CommandMethod("ITCP", "ITPRUEBAPRESENTACION", CommandFlags.Modal)]
        public void Synthetic()
        {
            var db = CadUtil.Doc.Database;
            int fail = 0;
            void Check(bool c, string m) { CadUtil.Msg((c ? "  [OK]   " : "  [FAIL] ") + m); if (!c) fail++; }
            var lm = LayoutManager.Current;
            string L1 = "PRUEBA-RET", L2 = "PRUEBA-RET2";
            foreach (var n in new[] { L1, L2 }) if (!Layouts(db).Contains(n)) lm.CreateLayout(n);

            // Bloques: AE_ESCALAS (atributos) y ESCALAS (el de el programa de referencia, con las mismas etiquetas)
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
                foreach (var bn in new[] { "AE_ESCALAS", "ESCALAS" })
                {
                    if (bt.Has(bn)) continue;
                    var b = new BlockTableRecord { Name = bn };
                    bt.Add(b); tr.AddNewlyCreatedDBObject(b, true);
                    double y = 0;
                    foreach (var tag in ScaleBar.Tags)
                    {
                        var ad = new AttributeDefinition(new Point3d(0, y, 0), "?", tag, tag, db.Textstyle) { Height = 2, Preset = true };
                        if (tag != "ESC_NUM") { ad.HorizontalMode = TextHorizontalMode.TextCenter; ad.AlignmentPoint = new Point3d(10, y, 0); }
                        b.AppendEntity(ad); tr.AddNewlyCreatedDBObject(ad, true);
                        y -= 3;
                    }
                }
                CadUtil.EnsureLayer(tr, db, "ACCESOS", 3);
                tr.Commit();
            }

            ObjectId vpId = ObjectId.Null;
            foreach (var n in new[] { L2, L1 })
            {
                lm.CurrentLayout = n;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var space = ViewportService.CurrentSpace(tr, db, OpenMode.ForWrite);
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    foreach (var bn in new[] { "AE_ESCALAS", "ESCALAS" })
                    {
                        var br = new BlockReference(new Point3d(300, 20, 0), bt[bn]) { Layer = "ACCESOS" };
                        space.AppendEntity(br); tr.AddNewlyCreatedDBObject(br, true);
                        var def = (BlockTableRecord)tr.GetObject(bt[bn], OpenMode.ForRead);
                        foreach (ObjectId aid in def)
                            if (tr.GetObject(aid, OpenMode.ForRead) is AttributeDefinition ad)
                            {
                                var ar = new AttributeReference();
                                ar.SetAttributeFromBlock(ad, br.BlockTransform);
                                ar.Layer = "ACCESOS";
                                br.AttributeCollection.AppendAttribute(ar); tr.AddNewlyCreatedDBObject(ar, true);
                            }
                    }
                    if (n == L1)
                    {
                        var vp = new Viewport { CenterPoint = new Point3d(200, 150, 0), Width = 360, Height = 240 };
                        space.AppendEntity(vp); tr.AddNewlyCreatedDBObject(vp, true);
                        vp.ViewDirection = Vector3d.ZAxis;
                        vp.ViewTarget = new Point3d(535000, 4105000, 0);
                        vp.ViewCenter = Point2d.Origin;
                        vp.ViewHeight = 2400;
                        vp.TwistAngle = 25 * Math.PI / 180;
                        vp.On = true;
                        vpId = vp.ObjectId;
                        // Ventana pequeña dentro de la grande: el clic en ella la elige a ella
                        var small = new Viewport { CenterPoint = new Point3d(100, 100, 0), Width = 40, Height = 30 };
                        space.AppendEntity(small); tr.AddNewlyCreatedDBObject(small, true);
                        small.ViewHeight = 300; small.ViewTarget = new Point3d(535000, 4105000, 0); small.On = true;
                    }
                    tr.Commit();
                }
            }

            // Localización por contención
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                Check(ViewportService.FindAt(tr, db, new Point3d(300, 200, 0)) == vpId, "clic dentro de la ventana grande");
                var sm = ViewportService.FindAt(tr, db, new Point3d(100, 100, 0));
                Check(!sm.IsNull && sm != vpId, "clic en la pequeña anidada: la de menor área");
                Check(ViewportService.FindAt(tr, db, new Point3d(380.05, 270.05, 0)) == vpId, "clic sobre el borde (holgura 0,1)");
                Check(ViewportService.FindAt(tr, db, new Point3d(390, 150, 0)).IsNull, "clic fuera de toda ventana");
                var vp = (Viewport)tr.GetObject(vpId, OpenMode.ForRead);
                Check(ViewportService.Scale(vp, 1000) == 10000, "escala 1:10.000 = " + ViewportService.Scale(vp, 1000));
                var v = ViewportService.View(vp);
                CadUtil.Msg(string.Format(CI, "  giro deducido {0:0.###}° (TwistAngle 25°), centro {1:0.###}, {2:0.###}", v.Theta * 180 / Math.PI, v.MsCx, v.MsCy));
                Check(Math.Abs(Math.Abs(v.Theta * 180 / Math.PI) - 25) < 1e-6 && Math.Abs(v.MsCx - 535000) < 1e-3 && Math.Abs(v.MsCy - 4105000) < 1e-3, "giro y centro desde las esquinas");
                tr.Commit();
            }

            // Retícula: dibujar dos veces = sustituye
            var o = new GridOptions();
            GridResult r = null;
            int removed = 0;
            for (int k = 0; k < 2; k++)
            {
                GridView v;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { v = ViewportService.View((Viewport)tr.GetObject(vpId, OpenMode.ForRead)); tr.Commit(); }
                r = LayoutCommands.DrawGrid(db, vpId, v, 500, GridEdges.Ambos, o, out removed);
            }
            Check(r.CountTop == 7 && (r.CountLeft == 4 || r.CountLeft == 5) && r.Crosses == 33, string.Format("retícula 7/{0}/{1} (memoria: 7/4/33)", r.CountLeft, r.Crosses));
            Check(removed == r.Lines.Count + r.Texts.Count, "volver a dibujarla sustituye la anterior (" + removed + " borrados)");
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                var ltr = (LayerTableRecord)tr.GetObject(lt[o.Layer], OpenMode.ForRead);
                Check(ltr.IsLocked, "capa " + o.Layer + " bloqueada");
                int n = 0;
                foreach (ObjectId id in ViewportService.CurrentSpace(tr, db))
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity e && e.LayerId == ltr.ObjectId) n++;
                Check(n == r.Lines.Count + r.Texts.Count, "entidades en papel: " + n);
                tr.Commit();
            }

            // Cajetín: sólo la presentación actual, sólo AE_ESCALAS, todo a CAJETIN
            LayoutCommands.Update(db, 10000, new ScaleBarOptions());
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var n in new[] { L1, L2 })
                {
                    var lay = (Layout)tr.GetObject(((DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead)).GetAt(n), OpenMode.ForRead);
                    var sp = (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, OpenMode.ForRead);
                    foreach (ObjectId id in sp)
                    {
                        if (!(tr.GetObject(id, OpenMode.ForRead) is BlockReference br)) continue;
                        string bn = ((BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead)).Name;
                        var atts = new Dictionary<string, AttributeReference>();
                        foreach (ObjectId aid in br.AttributeCollection) { var a = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead); atts[a.Tag] = a; }
                        bool updated = atts["ESC_NUM"].TextString == "1:10.000" && atts["M6"].TextString == "250m" && atts["M2"].TextString == "50";
                        bool shouldUpdate = n == L1 && bn == "AE_ESCALAS";
                        Check(updated == shouldUpdate, n + "/" + bn + (shouldUpdate ? " actualizado" : " sin tocar"));
                        if (shouldUpdate) Check(br.Layer == "CAJETIN" && atts.Values.All(a => a.Layer == "CAJETIN"), "inserción y atributos en CAJETIN");
                    }
                }
                tr.Commit();
            }
            // Imágenes: situar con su fichero de mundo (GEOREFIMG) y escribirlo de vuelta (WORLDOUT)
            string dir = System.IO.Path.Combine(Environment.GetEnvironmentVariable("ITCP_SALIDA") ?? System.IO.Path.GetTempPath(), "georef");
            System.IO.Directory.CreateDirectory(dir);
            string png = System.IO.Path.Combine(dir, "orto.png"), bmp = System.IO.Path.Combine(dir, "girada.bmp");
            using (var b = new System.Drawing.Bitmap(40, 20)) { b.Save(png, System.Drawing.Imaging.ImageFormat.Png); b.Save(bmp, System.Drawing.Imaging.ImageFormat.Bmp); }
            var wfOk = new WorldFile { A = 0.5, D = 0, B = 0, E = -0.5, C = 500000.25, F = 4100000.25 };
            wfOk.Write(System.IO.Path.Combine(dir, "orto.pgw"));
            var wfRot = new WorldFile { A = 0.5 * Math.Cos(0.3), D = 0.5 * Math.Sin(0.3), B = 0.5 * Math.Sin(0.3), E = -0.5 * Math.Cos(0.3), C = 500100, F = 4100100 };
            wfRot.Write(System.IO.Path.Combine(dir, "girada.bpw"));
            lm.CurrentLayout = "Model";
            ObjectId i1, i2;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var io = new ImageOptions();
                i1 = ImageService.Insert(tr, db, png, Point3d.Origin, new Vector3d(40, 0, 0), new Vector3d(0, 20, 0), io).ObjectId;
                i2 = ImageService.Insert(tr, db, bmp, Point3d.Origin, new Vector3d(40, 0, 0), new Vector3d(0, 20, 0), io).ObjectId;
                tr.Commit();
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var img = (RasterImage)tr.GetObject(i1, OpenMode.ForRead);
                var r1 = ImageService.PlaceByWorld(tr, img, 0.03, null, out string info);
                CadUtil.Msg("  " + info);
                var cs = img.Orientation;
                Check(r1 == ImageService.GeorefResult.Situada && Math.Abs(cs.Origin.X - 500000) < 1e-6 && Math.Abs(cs.Origin.Y - (4100000.5 - 10)) < 1e-6
                    && Math.Abs(cs.Xaxis.X - 20) < 1e-9 && Math.Abs(cs.Yaxis.Y - 10) < 1e-9, "imagen situada con su .pgw");
                var back = ImageService.ToWorldFile(tr, img);
                Check(Math.Abs(back.A - 0.5) < 1e-9 && Math.Abs(back.E + 0.5) < 1e-9 && Math.Abs(back.C - 500000.25) < 1e-6 && Math.Abs(back.F - 4100000.25) < 1e-6, "fichero de mundo de vuelta idéntico");
                var img2 = (RasterImage)tr.GetObject(i2, OpenMode.ForRead);
                new WorldFile { A = 0.5, E = 0.5, C = 500100, F = 4100100 }.Write(System.IO.Path.Combine(dir, "girada.bpw"));
                var r2 = ImageService.PlaceByWorld(tr, img2, 0.03, (n, iss) => false, out info);
                Check(r2 == ImageService.GeorefResult.Rechazada && img2.Orientation.Origin.X == 0, "fichero sospechoso (volteada) rechazado si no se acepta: " + info);
                wfRot.Write(System.IO.Path.Combine(dir, "girada.bpw"));
                r2 = ImageService.PlaceByWorld(tr, img2, 0.03, null, out info);
                CadUtil.Msg("  " + info);
                var b2 = ImageService.ToWorldFile(tr, img2);
                Check(r2 == ImageService.GeorefResult.Situada && Math.Abs(b2.D - wfRot.D) < 1e-9 && Math.Abs(b2.B - wfRot.B) < 1e-9 && Math.Abs(b2.C - 500100) < 1e-6, "fichero girado: se aplica el giro sin preguntar");
                tr.Commit();
            }

            // Perfiles con cruces: dibujo sin errores y una línea por cruce
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var surf = new ContourSurface(new[]
                {
                    (IList<XYZ>)new[] { new XYZ(-10, 0, 100), new XYZ(-10, 100, 100) },
                    new[] { new XYZ(110, 0, 110), new XYZ(110, 100, 110) }
                });
                var al = new Alignment(new[] { new XYZ(100, 50, 0), new XYZ(0, 50, 0) });
                al = al.RunsBackwards() ? al.Reversed() : al;
                var marks = al.Crossings(new[] { new XYZ(30, 0, 0), new XYZ(30, 100, 0) }, "LIMITE CANTERA");
                var prof = new List<List<ProfilePoint>> { al.Sample(surf, 5, true) };
                var lo = new LongProfileOptions { LayerPrefix = "PRUEBA-PERLONG" };
                var lay = ProfileDrawer.ComputeLayout(prof, lo);
                ProfileDrawer.DrawLongitudinal(tr, db, "P-1", al, new[] { "Terreno" }, prof, lo, new Point3d(0, -500, 0), lay, marks);
                var sec = al.Section(50, 30, 30, new ISurface[] { surf }, 1, true);
                sec.Marks.AddRange(new Alignment(new[] { new XYZ(sec.LeftX, sec.LeftY, 0), new XYZ(sec.RightX, sec.RightY, 0) })
                    .Crossings(new[] { new XYZ(0, 60, 0), new XYZ(100, 60, 0) }, "CAMINO").Select(m => { m.Dist -= 30; return m; }));
                ProfileDrawer.DrawSections(tr, db, new List<CrossSection> { sec }, new[] { "Terreno" }, new CrossOptions { LayerPrefix = "PRUEBA-PERTRANS", MarkDetails = true }, new Point3d(0, -800, 0), 0);
                int nl = 0, nt = 0;
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    if (e.Layer.EndsWith("-INTERSECCIONES")) { if (e is Line) nl++; else if (e is DBText t) { nt++; CadUtil.Msg("  rótulo: " + t.TextString); } }
                }
                Check(marks.Count == 1 && Math.Abs(marks[0].Dist - 30) < 1e-9, "cruce a 30 m del origen oeste");
                Check(sec.Marks.Count == 1 && Math.Abs(sec.Marks[0].Dist + 10) < 1e-9, "cruce del transversal a 10 m a la izquierda: desplazamiento " + (sec.Marks.Count > 0 ? sec.Marks[0].Dist.ToString(CI) : "-"));
                Check(nl == 2 && nt == 2, "líneas y rótulos de intersección: " + nl + "/" + nt);
                tr.Commit();
            }
            CadUtil.Msg(fail == 0 ? "PRESENTACION: TODO OK" : "PRESENTACION: FALLOS " + fail);
        }
    }
}
