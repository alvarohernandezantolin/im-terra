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

[assembly: CommandClass(typeof(IMTerra.Cad.SheetProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para las hojas de la spec 029a (<c>ITPRUEBAHOJAS</c>): en un dibujo sin esquema crea entidades de prueba, dibuja el esquema, renumera, crea las
    /// presentaciones (con y sin cajetín), parte el dibujo, guarda las hojas, borra hojas y dibuja las vistas previas a PNG; después borra lo creado y escribe el informe
    /// en <c>ITCP_PRUEBA_SALIDA</c> (<c>hojas_probe.txt</c>). Úsese en un dibujo nuevo.
    /// </summary>
    public class SheetProbe
    {
        const string LEnt = "PRB-HOJAS-ENT", LEsq = "PRB-HOJAS-ESQ", Cajetin = "PRB_CAJETIN";

        static string _outFile;

        /// <summary>Escribe el informe tal como está (si AutoCAD cae a mitad de la sonda, queda hasta dónde llegó).</summary>
        static void Flush(StringBuilder sb)
        {
            if (_outFile == null) return;
            try { File.WriteAllText(_outFile, sb.ToString(), new UTF8Encoding(true)); } catch { }
        }

        static void Check(StringBuilder sb, ref int bad, string name, bool ok, string detail)
        {
            sb.AppendLine((ok ? "OK    " : "FALLO ") + name + (!string.IsNullOrEmpty(detail) ? " — " + detail : ""));
            if (!ok) bad++;
            Flush(sb);
        }

        static void Trace(StringBuilder sb, string step)
        {
            sb.AppendLine("PASO  " + step);
            Flush(sb);
        }

        static List<ObjectId> OnLayers(Transaction tr, Database db, params string[] layers)
        {
            var ids = new List<ObjectId>();
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e != null && !e.IsErased && layers.Any(l => string.Equals(e.Layer, l, StringComparison.OrdinalIgnoreCase))) ids.Add(id);
            }
            return ids;
        }

        static Dictionary<string, int> Count(Database db)
        {
            var d = new Dictionary<string, int>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null || e.IsErased) continue;
                    string k = e.GetType().Name;
                    int n; d.TryGetValue(k, out n); d[k] = n + 1;
                }
                tr.Commit();
            }
            return d;
        }

        static int N(Dictionary<string, int> d, string k) { int n; return d.TryGetValue(k, out n) ? n : 0; }

        static void Cleanup(Database db, IEnumerable<string> layouts)
        {
            var lm = LayoutManager.Current;
            lm.CurrentLayout = "Model";
            foreach (var n in layouts) { try { lm.DeleteLayout(n); } catch { } }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in OnLayers(tr, db, LEnt, LEsq)) tr.GetObject(id, OpenMode.ForWrite).Erase();
                tr.Commit();
            }
        }

        [CommandMethod("ITCP", "ITPRUEBAHOJAS", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string tmp = Path.Combine(Path.GetTempPath(), "imterra_probe_hojas_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(tmp);
            var sb = new StringBuilder();
            _outFile = Path.Combine(outDir, "hojas_probe.txt");
            var db = CadUtil.Doc.Database;
            int bad = 0;
            var layouts = new List<string>();
            try
            {
                List<SheetRec> pre;
                using (var tr = db.TransactionManager.StartTransaction()) { pre = SheetService.Read(tr, db); tr.Commit(); }
                if (pre.Count > 0) { sb.AppendLine("FALLO: el dibujo ya tiene un esquema de hojas; use un dibujo nuevo."); bad++; return; }
                Cleanup(db, layouts);

                // ---- entidades de prueba (las del dibujo observado en el programa de referencia, §36)
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    CadUtil.EnsureLayer(tr, db, LEnt, 7);
                    var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
                    CadUtil.Add(tr, ms, new Line(new Point3d(500, 500, 0), new Point3d(4500, 3200, 0)) { Layer = LEnt });
                    CadUtil.Add(tr, ms, new Line(new Point3d(3000, 200, 0), new Point3d(3200, 4800, 0)) { Layer = LEnt });
                    double th = 2 * (Math.Atan2(400, 500) - Math.Atan2(100, 800));
                    var pl = new Polyline();
                    pl.AddVertexAt(0, new Point2d(200, 200), 0, 0, 0);
                    pl.AddVertexAt(1, new Point2d(1000, 300), Math.Tan(th / 4), 0, 0);
                    pl.AddVertexAt(2, new Point2d(1500, 700), 0, 0, 0);
                    pl.AddVertexAt(3, new Point2d(2000, 600), 0, 0, 0);
                    pl.Layer = LEnt;
                    CadUtil.Add(tr, ms, pl);
                    CadUtil.Add(tr, ms, new Arc(new Point3d(1300, 1000, 0), 200, 0, Math.PI) { Layer = LEnt });
                    CadUtil.Add(tr, ms, new Circle(new Point3d(1188, 1400, 0), Vector3d.ZAxis, 100) { Layer = LEnt });
                    var style = CadUtil.EnsureTextStyle(tr, db, "Standard");
                    CadUtil.AddText(tr, db, ms, LEnt, style, "abc", new Point3d(1180, 500, 0), 20, 0);
                    // bloque de cajetín con atributos
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    if (!bt.Has(Cajetin))
                    {
                        bt.UpgradeOpen();
                        var def = new BlockTableRecord { Name = Cajetin };
                        bt.Add(def);
                        tr.AddNewlyCreatedDBObject(def, true);
                        int y = 0;
                        foreach (var tag in new[] { "HOJA", "NHOJAS", "ESCALAS", "DESIGNACION", "FECHA" })
                        {
                            var ad = new AttributeDefinition { Tag = tag, Prompt = tag, TextString = "", Position = new Point3d(10, 10 + 12 * y++, 0), Height = 5 };
                            def.AppendEntity(ad);
                            tr.AddNewlyCreatedDBObject(ad, true);
                        }
                    }
                    tr.Commit();
                }

                // ---- esquema (T3)
                var draw = new SheetDrawOptions { Format = FormatoHoja.DinA0, Scale = 1000, Rounding = 100, Prefix = "h", TextHeight = 10, Layer = LEsq, Sense = SentidoHojas.SupIzqDcha };
                var onlyEnt = new List<ObjectId>();
                using (var tr = db.TransactionManager.StartTransaction()) { onlyEnt = OnLayers(tr, db, LEnt); tr.Commit(); }
                string md = SheetCommands.RunDraw(db, draw, 0, 0, 5000, 5000, onlyEnt, false);
                List<SheetRec> recs;
                using (var tr = db.TransactionManager.StartTransaction()) { recs = SheetService.Read(tr, db); tr.Commit(); }
                Check(sb, ref bad, "Esquema: marcos de 1188 × 840 con texto h01, h02… y una hoja por cada zona tocada (≥ 10, las 10 de el programa de referencia más las rozadas)",
                    recs.Count >= 10 && recs.All(r => Math.Abs(r.Sheet.X1 - r.Sheet.X0 - 1188) < 1e-6 && Math.Abs(r.Sheet.Y1 - r.Sheet.Y0 - 840) < 1e-6) && recs.All(r => r.Label.StartsWith("h")), md);
                var labels = recs.Select(r => r.Label).OrderBy(x => x).ToList();
                Check(sb, ref bad, "Esquema: números consecutivos 01…n sin repetir", labels.SequenceEqual(Enumerable.Range(1, recs.Count).Select(i => SheetNumbering.Label("h", i))), string.Join(" ", labels));
                var first = recs.OrderByDescending(r => r.Sheet.Y0).ThenBy(r => r.Sheet.X0).First();
                Check(sb, ref bad, "Esquema: la hoja h01 es la de arriba a la izquierda (sentido Sup izq → derecha)", first.Label == "h01", "h01 en (" + first.Sheet.X0 + ", " + first.Sheet.Y0 + ")");
                var tx = recs[0];
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var t = (DBText)tr.GetObject(tx.Text, OpenMode.ForRead);
                    Check(sb, ref bad, "Esquema: texto a (x0 + 0,4·ancho, y0 + 0,4·alto) y altura 10", Math.Abs(t.Position.X - (tx.Sheet.X0 + 0.4 * 1188)) < 1e-6 && Math.Abs(t.Position.Y - (tx.Sheet.Y0 + 0.4 * 840)) < 1e-6 && Math.Abs(t.Height - 10) < 1e-9, "");
                    var f = (Polyline)tr.GetObject(tx.Frame, OpenMode.ForRead);
                    Check(sb, ref bad, "Esquema: marco cerrado de 4 vértices en la capa elegida", f.Closed && f.NumberOfVertices == 4 && f.Layer == LEsq, f.Layer);
                    tr.Commit();
                }
                bool dup = false; try { SheetCommands.RunDraw(db, draw, 0, 0, 5000, 5000, onlyEnt, false); } catch (InvalidOperationException) { dup = true; }
                Check(sb, ref bad, "Esquema: con uno existente y sin permiso para borrarlo, error", dup, "");
                bool nowin = false; try { SheetCommands.RunDraw(db, draw, 10, 10, 10, 10, onlyEnt, true); } catch (InvalidOperationException) { nowin = true; }
                Check(sb, ref bad, "Esquema: ventana sin dimensión: error «Debe designar una ventana»", nowin, "");
                bool badPrefix = false; try { SheetCommands.RunDraw(db, new SheetDrawOptions { Prefix = "a:b", Layer = LEsq }, 0, 0, 5000, 5000, onlyEnt, true); } catch (ArgumentException) { badPrefix = true; }
                Check(sb, ref bad, "Esquema: prefijo con «:» no permitido", badPrefix, "");

                // ---- renumerar (T3.4)
                string mn = SheetCommands.RunNumber(db, new SheetNumberOptions { Sense = SentidoHojas.SupIzqAbajo, Prefix = "k", TextHeight = 0 });
                using (var tr = db.TransactionManager.StartTransaction()) { recs = SheetService.Read(tr, db); tr.Commit(); }
                var k1 = recs.OrderBy(r => r.Sheet.X0).ThenByDescending(r => r.Sheet.Y0).First();
                Check(sb, ref bad, "Renumerar «Sup izq → abajo» con prefijo k: k01 en la primera columna, arriba", recs.All(r => r.Label.StartsWith("k")) && k1.Label == "k01", mn);
                SheetCommands.RunNumber(db, new SheetNumberOptions { Sense = SentidoHojas.InfIzqArriba, Prefix = "m", TextHeight = 0 });
                using (var tr = db.TransactionManager.StartTransaction()) { recs = SheetService.Read(tr, db); tr.Commit(); }
                var m1 = recs.OrderBy(r => r.Sheet.Y0).ThenBy(r => r.Sheet.X0).First();
                Check(sb, ref bad, "Renumerar «Inf izq → arriba» con prefijo m: m01 abajo a la izquierda", m1.Label == "m01", m1.Label);

                // ---- presentaciones (T4)
                var warn = new List<string>();
                Trace(sb, "antes de RunLayouts (ml)");
                string ml = SheetCommands.RunLayouts(db, new SheetLayoutOptions { Range = RangoHojas.Todas, Update = true, Margin = 0, TitleBlock = "" });
                layouts.AddRange(recs.Select(r => SheetNames.LayoutName(r.Label)));
                int nLay;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var dict = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                    nLay = recs.Count(r => dict.Contains(SheetNames.LayoutName(r.Label)));
                    tr.Commit();
                }
                Check(sb, ref bad, "Presentaciones: una por hoja con el texto como nombre", nLay == recs.Count, nLay + " de " + recs.Count + " — " + ml.Replace("\n", " | "));
                var lm = LayoutManager.Current;
                var r0 = recs.First(r => r.Label == "m02");
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lay = (Layout)tr.GetObject(lm.GetLayoutId("m02"), OpenMode.ForRead);
                    var btrL = (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, OpenMode.ForRead);
                    var allVp = new List<Viewport>();
                    foreach (ObjectId id in btrL) { var v0 = tr.GetObject(id, OpenMode.ForRead) as Viewport; if (v0 != null) allVp.Add(v0); }
                    sb.AppendLine("  (m02: ventanas en el bloque de la presentación = " + allVp.Count + " [" + string.Join("; ", allVp.Select(v => "n°" + v.Number + " " + v.Width.ToString("0.#", CultureInfo.InvariantCulture) + "×" + v.Height.ToString("0.#", CultureInfo.InvariantCulture) + " esc " + v.CustomScale.ToString("0.####", CultureInfo.InvariantCulture))) + "]; GetViewports = " + lay.GetViewports().Count + ")");
                    var vps = allVp.OrderByDescending(v => v.Number).Take(1).ToList(); // en BricsCAD no hay ventana de papel previa: la propia es la n.º 1
                    Check(sb, ref bad, "Presentaciones: una ventana gráfica propia", vps.Count == 1, vps.Count + " ventanas; papel " + lay.CanonicalMediaName);
                    if (vps.Count == 1)
                    {
                        var vp = vps[0];
                        double cx = (r0.Sheet.X0 + r0.Sheet.X1) / 2, cy = (r0.Sheet.Y0 + r0.Sheet.Y1) / 2;
                        Check(sb, ref bad, "Presentaciones: la ventana está centrada en el marco de la hoja", Math.Abs(vp.ViewTarget.X - cx) < 1e-3 && Math.Abs(vp.ViewTarget.Y - cy) < 1e-3, "objetivo " + vp.ViewTarget.X.ToString("0.###", CultureInfo.InvariantCulture) + ", " + vp.ViewTarget.Y.ToString("0.###", CultureInfo.InvariantCulture) + " (marco " + cx + ", " + cy + ")");
                        Check(sb, ref bad, "Presentaciones: escala de la ventana = 1000/1000 (1 mm de papel por unidad)", Math.Abs(vp.CustomScale - 1.0) < 1e-6, "escala " + vp.CustomScale.ToString("0.#####", CultureInfo.InvariantCulture) + ", ventana " + vp.Width.ToString("0.#", CultureInfo.InvariantCulture) + " × " + vp.Height.ToString("0.#", CultureInfo.InvariantCulture));
                    }
                    tr.Commit();
                }
                // con cajetín (y solo un intervalo)
                Trace(sb, "antes de RunLayouts (mc)");
                string mc = SheetCommands.RunLayouts(db, new SheetLayoutOptions { Range = RangoHojas.Intervalo, First = 1, Last = 2, Update = true, Margin = 0, TitleBlock = Cajetin });
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lay = (Layout)tr.GetObject(lm.GetLayoutId("m01"), OpenMode.ForRead);
                    var btr = (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, OpenMode.ForRead);
                    string hoja = null, nh = null, esc = null, des = null;
                    foreach (ObjectId id in btr)
                    {
                        var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                        if (br == null) continue;
                        foreach (ObjectId aid in br.AttributeCollection)
                        {
                            var a = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead);
                            switch (a.Tag.ToUpperInvariant()) { case "HOJA": hoja = a.TextString; break; case "NHOJAS": nh = a.TextString; break; case "ESCALAS": esc = a.TextString; break; case "DESIGNACION": des = a.TextString; break; }
                        }
                    }
                    Check(sb, ref bad, "Cajetín: atributos HOJA=1, NHOJAS=2, ESCALAS=1:1000 y DESIGNACION=m01", hoja == "1" && nh == "2" && esc == "1:1000" && des == "m01", "HOJA=" + hoja + " NHOJAS=" + nh + " ESCALAS=" + esc + " DESIGNACION=" + des + " — " + mc.Split('\n')[0]);
                    tr.Commit();
                }
                Trace(sb, "antes de RunLayouts (mk)");
                string mk = SheetCommands.RunLayouts(db, new SheetLayoutOptions { Range = RangoHojas.Todas, Update = false, Margin = 0, TitleBlock = "" });
                Check(sb, ref bad, "Presentaciones: sin «actualizar», las existentes no se tocan", mk.Contains("ya existían"), mk.Split('\n')[0]);
                Trace(sb, "antes de RunLayouts (mm)");
                // El margen se calcula con el papel más alto que ofrece este CAD (AutoCAD los tiene mayores que BricsCAD), para que no quepa en ninguno
                double big = 300;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var sheet1 = SheetService.Read(tr, db).First(r => SheetLayouts.NumberOf(r.Label) == 1);
                    double needH = (sheet1.Sheet.Y1 - sheet1.Sheet.Y0) * 1000.0 / (sheet1.Scale > 0 ? sheet1.Scale : 1000);
                    double tallest = SheetLayouts.TallestPaper((Layout)tr.GetObject(lm.GetLayoutId("m01"), OpenMode.ForWrite));
                    if (tallest > 0) big = Math.Max(big, (tallest - needH) / 2 + 20);
                    tr.Commit();
                }
                string mm = SheetCommands.RunLayouts(db, new SheetLayoutOptions { Range = RangoHojas.Intervalo, First = 1, Last = 1, Update = true, Margin = big, TitleBlock = "" });
                Check(sb, ref bad, "Presentaciones: con un margen grande el marco no cabe: la escala se reduce y se avisa", mm.Contains("no cabe"), mm.Replace("\n", " | "));

                // ---- partir y guardar (T5)
                var c0 = Count(db);
                string mp = SheetSaver.SplitDrawing(db);
                var c1 = Count(db);
                Check(sb, ref bad, "Partir: las 2 líneas dan 13 tramos (7 + 6 como el programa de referencia)", N(c1, "Line") == 13, "líneas " + N(c0, "Line") + " → " + N(c1, "Line") + " — " + mp);
                Check(sb, ref bad, "Partir: la polilínea con arco se parte en dos", N(c1, "Polyline") - N(c0, "Polyline") == 1, "polilíneas (con los marcos) " + N(c0, "Polyline") + " → " + N(c1, "Polyline"));
                Check(sb, ref bad, "Partir: el arco y el círculo sobre un borde se parten (círculo → 2 arcos, arco → 2)", N(c1, "Circle") == 0 && N(c1, "Arc") == 4, "arcos " + N(c0, "Arc") + " → " + N(c1, "Arc") + ", círculos " + N(c0, "Circle") + " → " + N(c1, "Circle"));
                double len = 0;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                    {
                        var l = tr.GetObject(id, OpenMode.ForRead) as Line;
                        if (l != null && l.Layer == LEnt) len += l.Length;
                    }
                    tr.Commit();
                }
                double expLen = Math.Sqrt(4000.0 * 4000 + 2700.0 * 2700) + Math.Sqrt(200.0 * 200 + 4600.0 * 4600);
                Check(sb, ref bad, "Partir: la longitud total de las líneas se conserva", Math.Abs(len - expLen) < 1e-6, len.ToString("0.###", CultureInfo.InvariantCulture) + " de " + expLen.ToString("0.###", CultureInfo.InvariantCulture));
                string mp2 = SheetSaver.SplitDrawing(db);
                var c2 = Count(db);
                Check(sb, ref bad, "Partir dos veces: la segunda no cambia nada", mp2.StartsWith("0 ") && N(c2, "Line") == 13, mp2);

                int nFrames = recs.Count;
                string folder = Path.Combine(tmp, "hojas");
                Directory.CreateDirectory(folder);
                string msv = SheetCommands.RunSave(db, new SheetSaveOptions { FileBase = Path.Combine(folder, "sh"), Overwrite = false });
                var files = Directory.GetFiles(folder, "sh*.dwg");
                Check(sb, ref bad, "Guardar: un .dwg por hoja con nombre «sh» + texto de la hoja", files.Length == nFrames && files.Any(f => Path.GetFileName(f) == "shm01.dwg"), files.Length + " ficheros de " + nFrames + " — " + msv.Split('\n')[0]);
                int ents = 0;
                if (files.Length > 0)
                {
                    using (var d = new Database(false, true))
                    {
                        d.ReadDwgFile(Path.Combine(folder, "shm02.dwg"), FileShare.Read, true, "");
                        using (var tr = d.TransactionManager.StartTransaction())
                        {
                            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(d), OpenMode.ForRead)) ents++;
                            tr.Commit();
                        }
                    }
                }
                Check(sb, ref bad, "Guardar: shm02.dwg se abre y contiene el marco y las entidades de su hoja", ents >= 2, ents + " entidades");
                var c3 = Count(db);
                using (var tr = db.TransactionManager.StartTransaction()) { recs = SheetService.Read(tr, db); tr.Commit(); }
                Check(sb, ref bad, "Guardar: las entidades guardadas y los marcos desaparecen del dibujo", N(c3, "Line") == 0 && N(c3, "Arc") == 0 && recs.Count == 0, "líneas " + N(c3, "Line") + ", arcos " + N(c3, "Arc") + ", hojas " + recs.Count);
                Check(sb, ref bad, "Guardar: se queda el texto de cada hoja", N(c3, "DBText") >= nFrames, "textos " + N(c3, "DBText"));
                bool exists = false; try { SheetCommands.RunSave(db, new SheetSaveOptions { FileBase = Path.Combine(folder, "sh"), Overwrite = false }); } catch (InvalidOperationException) { exists = true; }
                Check(sb, ref bad, "Guardar sin esquema: error «No hay hojas dibujadas»", exists, "");

                // ---- borrar hojas (T3.4), en un esquema nuevo
                Cleanup(db, layouts); layouts.Clear();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms2 = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
                    CadUtil.Add(tr, ms2, new Line(new Point3d(500, 500, 0), new Point3d(4500, 3200, 0)) { Layer = LEnt });
                    tr.Commit();
                }
                using (var tr = db.TransactionManager.StartTransaction()) { onlyEnt = OnLayers(tr, db, LEnt); tr.Commit(); }
                SheetCommands.RunDraw(db, draw, 0, 0, 5000, 5000, onlyEnt, true);
                using (var tr = db.TransactionManager.StartTransaction()) { recs = SheetService.Read(tr, db); tr.Commit(); }
                int before = recs.Count;
                var victim = recs[2];
                string md2 = SheetCommands.RunDelete(db, new[] { victim.Text }, new SheetNumberOptions { Sense = SentidoHojas.SupIzqDcha, Prefix = "h", TextHeight = 0 });
                using (var tr = db.TransactionManager.StartTransaction()) { recs = SheetService.Read(tr, db); tr.Commit(); }
                Check(sb, ref bad, "Borrar hojas: designando el número se borran marco y texto, y se renumeran las demás", recs.Count == before - 1 && recs.OrderBy(r => r.Label).Select(r => r.Label).SequenceEqual(Enumerable.Range(1, recs.Count).Select(i => SheetNumbering.Label("h", i))), md2);
                bool nothing = false; using (var tr = db.TransactionManager.StartTransaction()) { try { SheetCommands.RunDelete(db, new[] { onlyEnt[0] }, null); } catch (InvalidOperationException) { nothing = true; } tr.Commit(); }
                Check(sb, ref bad, "Borrar hojas: una entidad que no es hoja: error", nothing, "");

                // ---- vistas previas a PNG
                foreach (var t in new[] { typeof(SheetDrawOptions), typeof(SheetNumberOptions), typeof(SheetLayoutOptions), typeof(SheetSaveOptions) })
                {
                    string png = Path.Combine(outDir, "hojas_preview_" + t.Name + ".png");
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
                try { Cleanup(db, layouts); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
                sb.AppendLine(bad == 0 ? "RESULTADO: todo correcto" : "RESULTADO: " + bad + " fallos");
                try { File.WriteAllText(Path.Combine(outDir, "hojas_probe.txt"), sb.ToString(), new UTF8Encoding(true)); } catch { }
                CadUtil.Msg(sb.ToString().Replace("\r\n", "\n"));
            }
        }
    }
}
