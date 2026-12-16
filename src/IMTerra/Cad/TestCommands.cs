using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.TestCommands))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Prueba automática sin interfaz (para accoreconsole). Usa los ejemplos de referencia.
    /// Variables de entorno: ITCP_EJEMPLOS (carpeta de ejemplos), ITCP_SALIDA (carpeta de resultados).
    /// </summary>
    public class TestCommands
    {
        int _fail;

        [CommandMethod("ITCP", "ITPRUEBA", CommandFlags.Modal)]
        public void RunTests()
        {
            string ex = Environment.GetEnvironmentVariable("ITCP_EJEMPLOS");
            if (string.IsNullOrWhiteSpace(ex)) { CadUtil.Msg("ITPRUEBA: omitida. No está definida la variable ITCP_EJEMPLOS (carpeta de ejemplos)."); return; }
            string outDir = Environment.GetEnvironmentVariable("ITCP_SALIDA") ?? Path.Combine(Path.GetTempPath(), "itcp_prueba");
            Directory.CreateDirectory(outDir);
            var db = CadUtil.Doc.Database;
            _fail = 0;

            Step("Importar puntos Demo1.pun", () =>
            {
                var lines = PointFile.ReadLines(Path.Combine(ex, @"Ejemplo01\Demo1.pun"));
                var pts = PointFile.Parse(lines, PointFile.Guess(lines), null);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ids = PointService.Insert(tr, db, pts, new PointDrawOptions { Layer = "PRUEBA-PUNTOS", TextHeight = 0.3 });
                    var back = PointService.Read(tr, (BlockReference)tr.GetObject(ids[15], OpenMode.ForRead));
                    Check(back.Name == pts[15].Name && Math.Abs(back.Z - pts[15].Z) < 1e-9 && back.Code == pts[15].Code, "lectura del punto insertado");
                    Check(PointService.NextNumber(tr, db) > 100, "siguiente número");
                    tr.Commit();
                    return pts.Count + " puntos";
                }
            });

            Step("Exportar puntos a CSV", () =>
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var ids = PointService.AllPointIds(tr, db);
                    var pts = PointService.Collect(tr, ids, new PointService.CollectOptions());
                    string f = Path.Combine(outDir, "exportados.csv");
                    PointFile.Write(f, pts, new PointFormat { Fields = PointFormat.ParseFields("NXYZC"), Separator = FieldSeparator.PuntoYComa, WriteHeader = true });
                    tr.Commit();
                    Check(File.ReadAllLines(f).Length == pts.Count + 1, "líneas del CSV");
                    return pts.Count + " puntos -> " + f;
                }
            });

            ISurface sup = null;
            Step("Superficie actual .SUP", () =>
            {
                sup = SurfaceIO.Load(Path.Combine(ex, @"Ejemplo04\topografico.SUP"));
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    SurfaceManager.Set(tr, db, sup);
                    tr.Commit();
                }
                Check(SurfaceManager.GetStoredPath(db) == sup.SourcePath, "ruta guardada en el dibujo");
                return sup.Describe();
            });

            Step("Dibujar superficie (triángulos y contorno)", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    int n = SurfaceService.Draw(tr, db, sup, new SurfaceDrawOptions { Mode = DibujoSuperficie.Triangulos, Layer = "PRUEBA-SUP" });
                    int m = SurfaceService.Draw(tr, db, sup, new SurfaceDrawOptions { Mode = DibujoSuperficie.Contorno, Layer = "PRUEBA-SUP-CONTORNO" });
                    tr.Commit();
                    return n + " caras, " + m + " aristas de contorno";
                }
            });

            Step("Curvar", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    int n = ContourService.Draw(tr, db, sup, new ContourOptions(), out int m);
                    tr.Commit();
                    Check(n > 20 && m > 3, "curvas generadas");
                    return n + " curvas, " + m + " directoras";
                }
            });

            Step("Etiquetado automático con máscara (directoras)", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var o = new LabelOptions { CurveLayers = "Cv_5m", AutoInterval = 100, MinCurveLength = 10 };
                    var lab = new ContourLabeler(tr, db, o, sup);
                    foreach (var id in ContourLabeler.CurvesOnLayers(tr, db, new[] { "Cv_5m" }))
                        lab.LabelAt(id, lab.AutoDistances((Curve)tr.GetObject(id, OpenMode.ForRead)));
                    tr.Commit();
                    Check(lab.Count > 3, "etiquetas creadas");
                    return lab.Count + " etiquetas";
                }
            });

            Step("Etiquetado partiendo curvas (normales, extremos, hacia cota superior)", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var o = new LabelOptions { CurveLayers = "Cv_1m", Layer = "PRUEBA-ETIQ-PARTIDAS", BreakCurve = true, Mask = false,
                        AutoPosition = PosicionAutomatica.Extremos, Uphill = true, Decimals = 1 };
                    var curves = ContourLabeler.CurvesOnLayers(tr, db, new[] { "Cv_1m" });
                    int before = curves.Count;
                    var lab = new ContourLabeler(tr, db, o, sup);
                    foreach (var id in curves.Take(15))
                        lab.LabelAt(id, lab.AutoDistances((Curve)tr.GetObject(id, OpenMode.ForRead)));
                    int after = ContourLabeler.CurvesOnLayers(tr, db, new[] { "Cv_1m" }).Count;
                    tr.Commit();
                    Check(lab.BrokenCurves > 0 && after > before, "curvas partidas");
                    return lab.Count + " etiquetas, " + lab.BrokenCurves + " curvas partidas (" + before + " -> " + after + " entidades)";
                }
            });

            Step("Etiquetado por línea de dirección", () =>
            {
                var b = sup.Bounds;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var o = new LabelOptions { Layer = "PRUEBA-ETIQ-LINEA" };
                    var lab = new ContourLabeler(tr, db, o, sup);
                    lab.LabelAlongLine(ContourLabeler.CurvesOnLayers(tr, db, new[] { "Cv_1m", "Cv_5m" }),
                        new Point3d(b.MinX, b.MinY, 0), new Point3d(b.MaxX, b.MaxY, 0));
                    tr.Commit();
                    Check(lab.Count > 5, "etiquetas en la línea");
                    return lab.Count + " etiquetas";
                }
            });

            Step("Borrar etiquetas propias de una capa", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    int n = ContourLabeler.DeleteLabels(tr, db, "PRUEBA-ETIQ-LINEA", false, true, false, out _);
                    tr.Abort(); // sólo comprobar
                    Check(n > 0, "etiquetas borradas");
                    return n + " (deshecho)";
                }
            });

            Step("Situar cotas (punto y rejilla)", () =>
            {
                var b = sup.Bounds;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    // Centroide de un triángulo: siempre dentro de la superficie
                    var tin = (Tin)sup;
                    int t0 = tin.TriangleCount / 2;
                    double cx = (tin.X[tin.T[3 * t0]] + tin.X[tin.T[3 * t0 + 1]] + tin.X[tin.T[3 * t0 + 2]]) / 3;
                    double cy = (tin.Y[tin.T[3 * t0]] + tin.Y[tin.T[3 * t0 + 1]] + tin.Y[tin.T[3 * t0 + 2]]) / 3;
                    Check(sup.TryGetZ(cx, cy, out double z), "cota en un triángulo");
                    SpotService.Place(tr, db, new Point3d(cx, cy, 0), z, new SpotOptions { Layer = "PRUEBA-COTAS" });
                    int n = SpotService.PlaceGrid(tr, db, sup, new Point3d(b.MinX, b.MinY, 0), new Point3d(b.MaxX, b.MaxY, 0),
                        new SpotOptions { Layer = "PRUEBA-COTAS", GridSpacing = 50, Marker = Marcador.Circulo });
                    tr.Commit();
                    return "1 + " + n + " cotas";
                }
            });

            Step("Cotas como texto de una línea, separables de las etiquetas (spec 067)", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = CadUtil.ModelSpace(tr, db);
                    const string L = "PRUEBA-COTAS-TXT";
                    var o = new SpotOptions { Layer = L, TextHeight = 1.5, Decimals = 2, OffsetX = 0.6, OffsetY = 0.3, Angle = 30, Marker = Marcador.Punto, TextStyle = "ARIAL" };
                    var at = new Point3d(5000, 5000, 0);
                    double z = 123.456;
                    SpotService.Place(tr, db, at, z, o);
                    var texts = new List<Entity>();
                    var marks = new List<Entity>();
                    int labels = 0, labelsNotM = 0;
                    foreach (ObjectId id in ms)
                    {
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                        string k = CadUtil.XKind(e);
                        if (e.Layer == L && k == SpotService.Kind) texts.Add(e);
                        if (e.Layer == L && k == SpotService.KindMarker) marks.Add(e);
                        if (k == ContourLabeler.Kind) { labels++; if (!(e is MText)) labelsNotM++; }
                    }
                    Check(texts.Count == 1, texts.Count + " textos de cota");
                    Check(texts[0] is DBText, "la cota es " + texts[0].GetType().Name + ", no un texto de una línea (RF-1)");
                    var t = (DBText)texts[0];
                    double a = 30 * Math.PI / 180, ox = 0.6 * 1.5, oy = 0.3 * 1.5;
                    var exp = new Point3d(at.X + ox * Math.Cos(a) - oy * Math.Sin(a), at.Y + ox * Math.Sin(a) + oy * Math.Cos(a), z);
                    Check(t.Position.DistanceTo(exp) < 1e-6, "posición " + t.Position + " frente a " + exp + " (RF-2)");
                    Check(t.HorizontalMode == TextHorizontalMode.TextLeft && t.VerticalMode == TextVerticalMode.TextBase, "alineada a la izquierda en la línea base (RF-2)");
                    Check(Math.Abs(t.Height - 1.5) < 1e-9 && Math.Abs(t.Rotation - a) < 1e-9 && t.TextString == "123.46", "altura, giro y valor: " + t.Height + ", " + t.Rotation + ", " + t.TextString);
                    var style = (TextStyleTableRecord)tr.GetObject(t.TextStyleId, OpenMode.ForRead);
                    Check(style.Name.Equals("ARIAL", StringComparison.OrdinalIgnoreCase), "estilo " + style.Name);
                    var x = CadUtil.GetXData(t);
                    Check(x != null && x.Length >= 4 && x[3].Value is Point3d p && p.DistanceTo(new Point3d(at.X, at.Y, z)) < 1e-9, "punto acotado en sus datos (RF-5)");
                    Check(marks.Count == 1 && marks[0] is DBPoint, marks.Count + " marcadores");
                    Check(labels > 0 && labelsNotM == 0, labels + " etiquetas, " + labelsNotM + " no son MText (RF-3)");
                    tr.Abort(); // sólo comprobar
                    return "cota en texto de una línea en su sitio; las " + labels + " etiquetas siguen en MText";
                }
            });

            Step("Cotas en rejilla sin valores exactos ni solapes con etiquetas, y etiquetas que respetan las cotas", () =>
            {
                var b = sup.Bounds;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = CadUtil.ModelSpace(tr, db);
                    List<OBox> Boxes(string kind, string layer)
                    {
                        var l = new List<OBox>();
                        foreach (ObjectId id in ms)
                            if (tr.GetObject(id, OpenMode.ForRead) is Entity e && IsKindText(e, kind) && (layer == null || e.Layer == layer))
                                l.Add(TextBox(e));
                        return l;
                    }
                    var labels = Boxes(ContourLabeler.Kind, null);
                    var o = new SpotOptions { Layer = "PRUEBA-COTAS-REJ", GridSpacing = 12, GridJitter = 3 };
                    int n = SpotService.PlaceGrid(tr, db, sup, new Point3d(b.MinX, b.MinY, 0), new Point3d(b.MaxX, b.MaxY, 0), o);
                    string adjust = SpotService.LastAdjust;
                    int exact = 0, hits = 0;
                    foreach (ObjectId id in ms)
                        if (tr.GetObject(id, OpenMode.ForRead) is Entity m && IsKindText(m, SpotService.Kind) && m.Layer == "PRUEBA-COTAS-REJ")
                        {
                            if (TextOf(m).EndsWith(".00")) exact++;
                            var box = TextBox(m);
                            foreach (var l in labels.Where(l => l.Intersects(box)))
                            {
                                hits++;
                                CadUtil.Msg(string.Format("SOLAPE cota '{0}' caja ({1:F2},{2:F2}) {3:F2}x{4:F2} a={5:F2} / etiqueta ({6:F2},{7:F2}) {8:F2}x{9:F2} a={10:F2}",
                                    TextOf(m), box.Cx, box.Cy, box.Hw, box.Hh, box.Angle, l.Cx, l.Cy, l.Hw, l.Hh, l.Angle));
                            }
                        }
                    // Etiquetas nuevas con "no pisar": ninguna sobre las cotas de la rejilla
                    var spots = Boxes(SpotService.Kind, "PRUEBA-COTAS-REJ");
                    var lo = new LabelOptions { CurveLayers = "Cv_1m", Layer = "PRUEBA-ETIQ-RESPETA", AutoInterval = 60, MinCurveLength = 10 };
                    var lab = new ContourLabeler(tr, db, lo, sup) { AvoidOverlap = true };
                    foreach (var id in ContourLabeler.CurvesOnLayers(tr, db, new[] { "Cv_1m" }))
                        lab.LabelAt(id, lab.AutoDistances((Curve)tr.GetObject(id, OpenMode.ForRead)));
                    int labelHits = Boxes(ContourLabeler.Kind, "PRUEBA-ETIQ-RESPETA").Count(l => spots.Any(s => s.Intersects(l)));
                    tr.Abort(); // sólo comprobar
                    Check(n > 10 && exact == 0 && hits == 0, string.Format("{0} cotas, {1} exactas, {2} sobre etiquetas", n, exact, hits));
                    Check(labelHits == 0, labelHits + " etiquetas sobre cotas");
                    return string.Format("{0} cotas{1}; {2} etiquetas ({3} desplazadas, {4} omitidas), sin solapes (deshecho)", n, adjust, lab.Count, lab.Shifted, lab.Skipped);
                }
            });

            Step("Etiquetado automático alineado (en columnas) y aire de la máscara", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = CadUtil.ModelSpace(tr, db);
                    var o = new LabelOptions { Mode = ModoEtiquetado.AutomaticoAlineado, Layer = "PRUEBA-ETIQ-ALINEADAS", CurveLayers = "Cv_1m", AlignSpacing = 60, MaskGap = 0.3 };
                    var curves = ContourLabeler.CurvesOnLayers(tr, db, new[] { "Cv_1m" });
                    var paths = FlowLines.Trace(sup, ContourLabeler.CurvesExtent(tr, curves), new FlowLines.Options { Spacing = o.AlignSpacing });
                    var lab = new ContourLabeler(tr, db, o, sup) { AvoidOverlap = true, ShiftOnOverlap = true, ShiftLimit = 2 * o.TextHeight * 3 };
                    lab.LabelAligned(curves, null, paths.Cast<IList<XYZ>>().ToList());
                    int off = 0, n = 0; double factor = 0;
                    foreach (ObjectId id in ms)
                        if (tr.GetObject(id, OpenMode.ForRead) is MText m && m.Layer == "PRUEBA-ETIQ-ALINEADAS")
                        {
                            n++;
                            factor = m.BackgroundScaleFactor;
                            var p = m.Location;
                            var q = new XYZ(p.X, p.Y, 0);
                            double d = paths.Min(l => Enumerable.Range(1, l.Count - 1).Min(k => RasterOps.SegDist(q, new XYZ(l[k - 1].X, l[k - 1].Y, 0), new XYZ(l[k].X, l[k].Y, 0))));
                            if (d > 2 * o.TextHeight * 3 + 0.05) off++; // como mucho el desplazamiento por solape
                        }
                    // Imagen de control: curvas (cian), líneas de máxima pendiente (amarillo) y etiquetas (blanco)
                    try
                    {
                        var ext = ContourLabeler.CurvesExtent(tr, curves);
                        int W = 1400, H = (int)(W * ext.Height / ext.Width);
                        double k = W / ext.Width;
                        System.Drawing.PointF P(double x, double y) => new System.Drawing.PointF((float)((x - ext.MinX) * k), (float)((ext.MaxY - y) * k));
                        using (var bmp = new System.Drawing.Bitmap(W, H))
                        using (var gr = System.Drawing.Graphics.FromImage(bmp))
                        {
                            gr.Clear(System.Drawing.Color.FromArgb(33, 40, 48));
                            gr.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            using (var pc = new System.Drawing.Pen(System.Drawing.Color.FromArgb(0, 150, 170), 1))
                                foreach (var id in curves)
                                {
                                    var v = CadUtil.CurveVertices((Curve)tr.GetObject(id, OpenMode.ForRead), 2);
                                    if (v.Count > 1) gr.DrawLines(pc, v.Select(q2 => P(q2.X, q2.Y)).ToArray());
                                }
                            using (var pf = new System.Drawing.Pen(System.Drawing.Color.FromArgb(230, 220, 60), 1.5f))
                                foreach (var l in paths) gr.DrawLines(pf, l.Select(q2 => P(q2.X, q2.Y)).ToArray());
                            foreach (ObjectId id in ms)
                                if (tr.GetObject(id, OpenMode.ForRead) is MText m && m.Layer == "PRUEBA-ETIQ-ALINEADAS")
                                {
                                    var c = P(m.Location.X, m.Location.Y);
                                    gr.FillRectangle(System.Drawing.Brushes.White, c.X - 4, c.Y - 2.5f, 8, 5);
                                }
                            bmp.Save(Path.Combine(Environment.GetEnvironmentVariable("ITCP_SALIDA") ?? Path.GetTempPath(), "etiquetas_pendiente.png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                    catch (System.Exception ex) { CadUtil.Msg("Imagen de control: " + ex.Message); }
                    tr.Abort(); // sólo comprobar
                    Check(paths.Count > 1 && n > 10 && off == 0, string.Format("{0} líneas, {1} etiquetas, {2} fuera de línea", paths.Count, n, off));
                    Check(Math.Abs(factor - 1.6) < 1e-6, "factor de máscara " + factor);
                    return string.Format("{0} etiquetas en {1} líneas de máxima pendiente, todas sobre su línea; máscara ×{2} (deshecho)", n, paths.Count, factor);
                }
            });

            Step("Borrar sólo etiquetas o sólo cotas de una misma capa (también textos de otros programas)", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = CadUtil.ModelSpace(tr, db);
                    // Todo en la misma capa, como CV-COTAS en los planos de INGEMISUR
                    var b = sup.Bounds;
                    var lab = new ContourLabeler(tr, db, new LabelOptions { Layer = "PRUEBA-MIXTA", CurveLayers = "Cv_5m", AutoInterval = 80 }, sup);
                    foreach (var id in ContourLabeler.CurvesOnLayers(tr, db, new[] { "Cv_5m" }))
                        lab.LabelAt(id, lab.AutoDistances((Curve)tr.GetObject(id, OpenMode.ForRead)));
                    int grid = SpotService.PlaceGrid(tr, db, sup, new Point3d(b.MinX, b.MinY, 0), new Point3d(b.MaxX, b.MaxY, 0), new SpotOptions { Layer = "PRUEBA-MIXTA", GridSpacing = 40 });
                    // Textos de otros programas sin datos ITCP: uno sobre una directora con su cota y otro suelto
                    Curve cv = null;
                    foreach (var id in ContourLabeler.CurvesOnLayers(tr, db, new[] { "Cv_5m" })) { cv = (Curve)tr.GetObject(id, OpenMode.ForRead); if (cv.GetDistanceAtParameter(cv.EndParam) > 30) break; }
                    var onCurve = cv.GetPointAtDist(cv.GetDistanceAtParameter(cv.EndParam) / 2);
                    double cz = CadUtil.CurveZ(cv, onCurve);
                    var f1 = new MText { Location = onCurve, Contents = CadUtil.F(cz, 0), TextHeight = 1.2, Attachment = AttachmentPoint.MiddleCenter, Layer = "PRUEBA-MIXTA" };
                    var f2 = new MText { Location = new Point3d(onCurve.X + 0.5, onCurve.Y + 200, 0), Contents = "123.45", TextHeight = 1.2, Layer = "PRUEBA-MIXTA" };
                    CadUtil.Add(tr, ms, f1); CadUtil.Add(tr, ms, f2);
                    var ids = new List<ObjectId>();
                    foreach (ObjectId id in ms) if (tr.GetObject(id, OpenMode.ForRead) is Entity e && e.Layer == "PRUEBA-MIXTA") ids.Add(id);
                    int labels = ContourLabeler.DeleteLabels(tr, db, "", ids, true, false, true, out int spots1, out int foreign1);
                    int leftSpots = 0, leftLabels = 0;
                    foreach (ObjectId id in ms)
                        if (tr.GetObject(id, OpenMode.ForRead) is Entity m && m.Layer == "PRUEBA-MIXTA")
                        {
                            if (IsKindText(m, SpotService.Kind)) leftSpots++;
                            if (IsKindText(m, ContourLabeler.Kind)) leftLabels++;
                        }
                    bool f1Gone = f1.IsErased, f2Kept = !f2.IsErased;
                    tr.Abort(); // sólo comprobar
                    Check(spots1 == 0 && leftLabels == 0 && leftSpots == grid, string.Format("borradas {0}, quedan {1} cotas de {2} y {3} etiquetas", labels, leftSpots, grid, leftLabels));
                    Check(f1Gone && f2Kept && foreign1 == 1, "texto ajeno sobre la curva = etiqueta, el suelto = cota");
                    return string.Format("{0} etiquetas borradas (1 ajena), {1} cotas intactas (deshecho)", labels, leftSpots);
                }
            });

            Step("Borrar cotas con su marcador (también de dibujos anteriores)", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    // Cota "antigua": texto sin el punto en sus datos y cruz sin marcar; y una línea larga ajena
                    var ms = CadUtil.ModelSpace(tr, db);
                    var so = AppSettings.Current.Spots;
                    var at = new Point3d(1000, 1000, 0);
                    double h = 1.2, s2 = so.MarkerSize / 2;
                    CadUtil.AddLine(tr, ms, "PRUEBA-COTAS", new Point3d(at.X - s2, at.Y, 0), new Point3d(at.X + s2, at.Y, 0));
                    CadUtil.AddLine(tr, ms, "PRUEBA-COTAS", new Point3d(at.X, at.Y - s2, 0), new Point3d(at.X, at.Y + s2, 0));
                    var old = new MText { Location = new Point3d(at.X + so.OffsetX * h, at.Y + so.OffsetY * h, 0), Contents = "100.00", TextHeight = h, Layer = "PRUEBA-COTAS" };
                    CadUtil.Add(tr, ms, old);
                    CadUtil.SetXData(old, SpotService.Kind, new TypedValue((int)DxfCode.ExtendedDataReal, 100.0));
                    var foreign = CadUtil.AddLine(tr, ms, "PRUEBA-COTAS", new Point3d(at.X - 20, at.Y + 0.1, 0), new Point3d(at.X + 20, at.Y + 0.1, 0));
                    int n = ContourLabeler.DeleteLabels(tr, db, "PRUEBA-COTAS", false, false, true, out int spots);
                    int left = 0;
                    foreach (ObjectId id in ms)
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (e != null && e.Layer == "PRUEBA-COTAS" && (e is Line || e is Circle || e is DBPoint)) left++;
                    }
                    bool foreignErased = foreign.IsErased;
                    tr.Abort(); // sólo comprobar
                    Check(spots == n && left == 1 && !foreignErased, string.Format("textos {0}, cotas {1}, quedan {2} objetos, línea ajena borrada: {3}", n, spots, left, foreignErased));
                    return spots + " cotas borradas con sus marcadores (deshecho)";
                }
            });

            Step("Cotas antiguas (MText) y nuevas en la misma capa: respetar, esquivar y borrar (spec 067)", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = CadUtil.ModelSpace(tr, db);
                    const string L = "PRUEBA-COTAS-MEZCLA";
                    CadUtil.EnsureLayer(tr, db, L, 7);
                    CadUtil.EnsureRegApp(tr, db);
                    // Cota de la versión anterior: MText con su marca y su punto, y círculo marcado
                    var oldAt = new Point3d(6000, 6000, 50);
                    var old = new MText { Location = new Point3d(oldAt.X + 0.72, oldAt.Y + 0.36, 50), Contents = "50.00", TextHeight = 1.2, Attachment = AttachmentPoint.BottomLeft, Layer = L };
                    CadUtil.Add(tr, ms, old);
                    CadUtil.SetXData(old, SpotService.Kind, new TypedValue((int)DxfCode.ExtendedDataReal, 50.0), new TypedValue((int)DxfCode.ExtendedDataXCoordinate, oldAt));
                    var oc = new Circle(oldAt, Vector3d.ZAxis, 0.3) { Layer = L };
                    CadUtil.Add(tr, ms, oc);
                    CadUtil.SetXData(oc, SpotService.KindMarker, new TypedValue((int)DxfCode.ExtendedDataXCoordinate, oldAt));
                    // Dos cotas nuevas con cruz
                    var o = new SpotOptions { Layer = L, Marker = Marcador.Cruz };
                    SpotService.Place(tr, db, new Point3d(6010, 6000, 0), 51.23, o);
                    SpotService.Place(tr, db, new Point3d(6020, 6000, 0), 52.34, o);
                    var newBoxes = new List<OBox>();
                    foreach (ObjectId id in ms)
                        if (tr.GetObject(id, OpenMode.ForRead) is DBText t && t.Layer == L && CadUtil.XKind(t) == SpotService.Kind) newBoxes.Add(SpotService.Box(t));
                    int existing = SpotService.Existing(tr, db, L).Count;
                    var obst = SpotService.TextObstacles(tr, db, 5990, 5990, 6040, 6010, 5);
                    int seen = newBoxes.Count(nb => obst.Hits(nb));
                    bool oldKept = old.Contents == "50.00" && !old.IsErased;
                    int n = ContourLabeler.DeleteLabels(tr, db, L, false, false, true, out int spots);
                    int left = 0;
                    foreach (ObjectId id in ms)
                        if (tr.GetObject(id, OpenMode.ForRead) is Entity e && e.Layer == L) left++;
                    tr.Abort(); // sólo comprobar
                    Check(newBoxes.Count == 2, newBoxes.Count + " cotas nuevas en texto de una línea (RF-1)");
                    Check(oldKept, "la cota antigua sigue en MText (RF-9)");
                    Check(existing == 3, existing + " cotas existentes de 3 (RF-6)");
                    Check(seen == 2 && obst.Count >= 3, seen + " cotas nuevas entre " + obst.Count + " obstáculos (RF-8)");
                    Check(spots == 3 && left == 0, spots + " cotas borradas, quedan " + left + " objetos en la capa (RF-7)");
                    return "3 cotas (1 antigua) respetadas, esquivadas y borradas con sus marcadores (deshecho)";
                }
            });

            Step("Configuración antigua de ITCOTAS con máscara: se lee sin perder lo demás (spec 067)", () =>
            {
                const string xml = "<?xml version=\"1.0\"?><AppSettings xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">"
                    + "<Spots><TextHeight>2.5</TextHeight><Decimals>3</Decimals><Layer>COTAS-X</Layer><Mask>true</Mask><MaskGap>0.4</MaskGap><GridSpacing>40</GridSpacing></Spots></AppSettings>";
                AppSettings a;
                using (var r = new StringReader(xml))
                    a = (AppSettings)new System.Xml.Serialization.XmlSerializer(typeof(AppSettings)).Deserialize(r);
                Check(a.Spots.TextHeight == 2.5 && a.Spots.Decimals == 3 && a.Spots.Layer == "COTAS-X" && a.Spots.GridSpacing == 40, "valores leídos (RNF-3)");
                Check(typeof(SpotOptions).GetProperty("Mask") == null && typeof(SpotOptions).GetProperty("MaskGap") == null, "ITCOTAS todavía tiene opciones de máscara (RF-4)");
                return "leída; la máscara se ignora";
            });

            Step("Cotas automáticas en zonas llanas (zona y toda la superficie)", () =>
            {
                var b = sup.Bounds;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var o = new SpotOptions { Layer = "PRUEBA-COTAS-AUTO", AutoMaxSlope = 8, AutoSpacing = 30 };
                    var zone = new List<XYZ> { new XYZ(b.MinX, b.MinY, 0), new XYZ((b.MinX + b.MaxX) / 2, b.MinY, 0),
                                               new XYZ((b.MinX + b.MaxX) / 2, b.MaxY, 0), new XYZ(b.MinX, b.MaxY, 0) };
                    int a = SpotService.PlaceAuto(tr, db, sup, zone, o, out int ex0);
                    int c = SpotService.PlaceAuto(tr, db, sup, null, o, out int ex1);
                    // La segunda pasada respeta las de la primera
                    var all = SpotService.Existing(tr, db, "PRUEBA-COTAS-AUTO");
                    for (int i = 0; i < all.Count; i++)
                        for (int j = i + 1; j < all.Count; j++)
                            Check(Math.Sqrt(Math.Pow(all[i].X - all[j].X, 2) + Math.Pow(all[i].Y - all[j].Y, 2)) >= 30 - 1e-6, "separación entre cotas");
                    tr.Commit();
                    Check(a > 0 && ex1 == a, "zona y existentes");
                    return a + " en la zona, " + c + " más en el resto (respetando " + ex1 + ")";
                }
            });

            ObjectId axisId = ObjectId.Null;
            Step("Perfil longitudinal", () =>
            {
                var b = sup.Bounds;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = CadUtil.ModelSpace(tr, db);
                    CadUtil.EnsureLayer(tr, db, "EJE", 1);
                    var pl = new Polyline();
                    pl.AddVertexAt(0, new Point2d(b.MinX + b.Width * 0.1, b.MinY + b.Height * 0.2), 0, 0, 0);
                    pl.AddVertexAt(1, new Point2d(b.MinX + b.Width * 0.5, b.MinY + b.Height * 0.6), 0.3, 0, 0); // tramo curvo
                    pl.AddVertexAt(2, new Point2d(b.MinX + b.Width * 0.9, b.MinY + b.Height * 0.5), 0, 0, 0);
                    pl.Layer = "EJE";
                    axisId = CadUtil.Add(tr, ms, pl);

                    var o = new LongProfileOptions { DrawGrid = true, PartialDistances = true, PkFormat = true };
                    var al = CadUtil.ToAlignment(pl, 1);
                    Check(Math.Abs(al.Length - pl.Length) < 0.05, "longitud del eje discretizado " + al.Length + " / " + pl.Length);
                    var profs = new List<List<ProfilePoint>> { al.Sample(sup, o.SampleInterval, true) };
                    var lay = ProfileDrawer.ComputeLayout(profs, o);
                    ProfileDrawer.DrawLongitudinal(tr, db, "EJE PRUEBA", al, new[] { "Terreno" }, profs, o, new Point3d(b.MinX, b.MinY - 700, 0), lay);
                    ProfileExport.WriteLongitudinalCsv(Path.Combine(outDir, "perfil.csv"), 0, new[] { "Terreno" }, profs);
                    tr.Commit();
                    return string.Format("{0:F2} m, {1} puntos, PC {2}", al.Length, profs[0].Count, lay.Datum);
                }
            });

            Step("Perfiles longitudinal y transversal desde curvas de nivel (sin modelo del terreno)", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pl = (Polyline)tr.GetObject(axisId, OpenMode.ForRead);
                    var e = pl.GeometricExtents;
                    var zone = new Bounds2 { MinX = e.MinPoint.X, MinY = e.MinPoint.Y, MaxX = e.MaxPoint.X, MaxY = e.MaxPoint.Y };
                    var cs = Commands.ProfileCommands.ContourSurfaceFrom(tr, db, new[] { "Cv_1m", "Cv_5m" }, zone);
                    Check(cs != null, "superficie desde las curvas del dibujo");
                    var al = CadUtil.ToAlignment(pl, 1);
                    var prof = al.Sample(cs, 5, true);
                    var errs = prof.Where(p => !double.IsNaN(p.Z) && sup.TryGetZ(p.X, p.Y, out _)).Select(p => { sup.TryGetZ(p.X, p.Y, out double z); return Math.Abs(z - p.Z); }).ToList();
                    var o = new LongProfileOptions { Source = OrigenTerreno.Curvas, LayerPrefix = "PERLONG-CURVAS" };
                    var profs = new List<List<ProfilePoint>> { prof };
                    var lay = ProfileDrawer.ComputeLayout(profs, o);
                    ProfileDrawer.DrawLongitudinal(tr, db, "EJE DESDE CURVAS", al, new[] { "Curvas" }, profs, o, new Point3d(sup.Bounds.MinX, sup.Bounds.MinY - 1100, 0), lay);
                    var sec = al.Section(al.Length / 2, 25, 25, new List<ISurface> { cs }, 1, true);
                    tr.Commit();
                    Check(errs.Count > 50 && errs.Average() < 0.3, string.Format("error medio frente al modelo del terreno {0:F2} m", errs.Count > 0 ? errs.Average() : -1));
                    Check(sec.Terrains[0].Count(p => !double.IsNaN(p.Z)) > 10, "transversal desde curvas");
                    return string.Format("{0}: perfil de {1} puntos, error medio frente al modelo del terreno {2:F2} m (máx. {3:F2}); transversal de {4} puntos",
                        cs.Describe(), prof.Count, errs.Average(), errs.Max(), sec.Terrains[0].Count);
                }
            });

            Step("Perfil longitudinal con dos superficies (SUP + MDE)", () =>
            {
                var mde = Path.Combine(ex, @"Ejemplo03\Resultados\topograficoFinal.MDE");
                if (!File.Exists(mde)) return "sin MDE";
                var s2 = SurfaceIO.Load(mde);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pl = (Curve)tr.GetObject(axisId, OpenMode.ForRead);
                    var al = CadUtil.ToAlignment(pl, 1);
                    var o = new LongProfileOptions();
                    var profs = new List<List<ProfilePoint>> { al.Sample(sup, 5, true), al.Sample(s2, 5, true) };
                    var lay = ProfileDrawer.ComputeLayout(profs, o);
                    ProfileDrawer.DrawLongitudinal(tr, db, "DOS SUPERFICIES", al, new[] { "Inicial", "Final" }, profs, o, new Point3d(sup.Bounds.MinX, sup.Bounds.MinY - 1500, 0), lay);
                    tr.Commit();
                    return profs[1].Count(p => !double.IsNaN(p.Z)) + " puntos en la segunda superficie";
                }
            });

            Step("Perfiles transversales", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pl = (Curve)tr.GetObject(axisId, OpenMode.ForRead);
                    var al = CadUtil.ToAlignment(pl, 1);
                    var o = new CrossOptions { Interval = 25, Left = 20, Right = 20, DrawPlan = true };
                    var secs = al.Stations(o.Interval, o.IncludeVertices, o.IncludeEnds).Select(d => al.Section(d, o.Left, o.Right, new[] { sup }, o.SampleInterval, true)).ToList();
                    ProfileDrawer.DrawSections(tr, db, secs, new[] { "Terreno" }, o, new Point3d(sup.Bounds.MaxX + 100, sup.Bounds.MaxY, 0), 0);
                    ProfileExport.WriteSectionsCsv(Path.Combine(outDir, "transversales.csv"), 0, new[] { "Terreno" }, secs);
                    tr.Commit();
                    return secs.Count + " secciones";
                }
            });

            Step("Cotas a lo largo de un eje de pista", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var o = new SpotOptions { Layer = "PRUEBA-COTAS-PISTA", Marker = Marcador.Punto };
                    int n = SpotService.PlaceAlong(tr, db, sup, new[] { axisId }, 25, o);
                    var pl = (Curve)tr.GetObject(axisId, OpenMode.ForRead);
                    tr.Commit();
                    Check(n >= 10, "cotas en el eje");
                    return n + " cotas cada 25 m en " + pl.GetDistanceAtParameter(pl.EndParam).ToString("F1") + " m de eje";
                }
            });

            Step("Crear superficie desde puntos y curvas (TIN) y LandXML", () =>
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ids = PointService.AllPointIds(tr, db);
                    var tin = SurfaceService.Create(tr, ids, new SurfaceCreateOptions { MaxEdgeLength = 30 }, out int n, out int dup);
                    string f = Path.Combine(outDir, "demo1.xml");
                    LandXml.Write(f, tin, "demo1");
                    var back = LandXml.Read(f);
                    Check(back.TriangleCount == tin.TriangleCount, "LandXML");
                    SurfaceService.Draw(tr, db, tin, new SurfaceDrawOptions { Layer = "PRUEBA-TIN-PUNTOS", Mode = DibujoSuperficie.Lineas });

                    // Desde curvas de nivel (polilíneas elevadas)
                    var cv = ContourLabeler.CurvesOnLayers(tr, db, new[] { "Cv_1m", "Cv_5m" });
                    var tin2 = SurfaceService.Create(tr, cv, new SurfaceCreateOptions { MaxEdgeLength = 40, RemoveFlat = false }, out int n2, out _);
                    tr.Commit();
                    return n + " puntos -> " + tin.TriangleCount + " triángulos; curvas: " + n2 + " vértices -> " + tin2.TriangleCount + " triángulos";
                }
            });

            Step("Malla MDE como superficie y dibujo como malla poligonal", () =>
            {
                var mde = Path.Combine(ex, @"Ejemplo03\Resultados\topograficoInicial.MDE");
                if (!File.Exists(mde)) return "sin MDE";
                var g = (GridDem)SurfaceIO.Load(mde);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    int n = SurfaceService.Draw(tr, db, g, new SurfaceDrawOptions { Layer = "PRUEBA-MALLA", GridStep = 10 });
                    tr.Commit();
                    return n + " entidades";
                }
            });

            Step("Insertar imagen georreferenciada y georreferenciar", () =>
            {
                var jpg = Directory.GetFiles(ex, "*.jpg", SearchOption.AllDirectories).FirstOrDefault(f => WorldFile.TryFind(f, out _) != null);
                if (jpg == null) return "sin imagen de ejemplo";
                // Trabajar con una copia para no tocar los ejemplos
                string copy = Path.Combine(outDir, Path.GetFileName(jpg));
                File.Copy(jpg, copy, true);
                WorldFile.TryFind(jpg, out string wpath);
                File.Copy(wpath, WorldFile.DefaultPath(copy), true);
                var wf = ImageService.FindGeoreference(copy, out string src);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var def = ImageService.GetOrCreateDef(tr, db, copy);
                    int w = (int)def.Size.X, h = (int)def.Size.Y;
                    Check(w > 0 && h > 0, "tamaño de la imagen " + w + "x" + h);
                    wf.ToImageFrame(w, h, out var o0, out var u0, out var v0);
                    var img = ImageService.Insert(tr, db, copy, new Point3d(o0.X, o0.Y, 0), new Vector3d(u0.X, u0.Y, 0), new Vector3d(v0.X, v0.Y, 0),
                        new ImageOptions());
                    var back = ImageService.ToWorldFile(tr, img);
                    Check(Math.Abs(back.C - wf.C) < 1e-6 && Math.Abs(back.F - wf.F) < 1e-6 && Math.Abs(back.A - wf.A) < 1e-9, "fichero de mundo coherente");

                    // Georreferenciar: desplazar 10 m y girar 1° con Helmert
                    var srcP = new List<XYZ> { new XYZ(o0.X, o0.Y, 0), new XYZ(o0.X + u0.X, o0.Y + u0.Y, 0), new XYZ(o0.X + v0.X, o0.Y + v0.Y, 0) };
                    double a = Math.PI / 180;
                    var dstP = srcP.Select(p => new XYZ(o0.X + (p.X - o0.X) * Math.Cos(a) - (p.Y - o0.Y) * Math.Sin(a) + 10,
                                                        o0.Y + (p.X - o0.X) * Math.Sin(a) + (p.Y - o0.Y) * Math.Cos(a) + 10, 0)).ToList();
                    var t = Transform2D.Fit(srcP, dstP, TransformType.Helmert);
                    ImageService.Transform(img, t);
                    var w2 = ImageService.ToWorldFile(tr, img);
                    w2.Write(WorldFile.DefaultPath(copy));
                    tr.Commit();
                    return Path.GetFileName(copy) + " " + w + "x" + h + " (" + src + "), ECM " + t.Rms.ToString("F6");
                }
            });

            Step("Vial: seguir pista y dibujar ambos bordes (ladera sintética)", () =>
            {
                var g = SyntheticHillside();
                var o = new TrackSettings { LayerEdges = "PRUEBA-VIAL-BORDE", DrawAxis = true, LayerAxis = "PRUEBA-VIAL-EJE", UseImage = false };
                var ta = new TrackAnalyzer(g, o.ToCore());
                var axis = ta.FollowPath(new XYZ(20, 101, 0), new XYZ(180, 101.5, 0));
                var e = ta.Edges(axis, true);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    int n = TrackService.Draw(tr, db, e, o);
                    tr.Commit();
                    Check(n == 3 && Math.Abs(e.MeanWidth - 6) < 0.8, "eje y dos bordes, ancho " + e.MeanWidth.ToString("F2"));
                    return n + " polilíneas (" + o.Finish + "), ancho medio " + e.MeanWidth.ToString("F2") + " m";
                }
            });

            Step("Vial: dibujar sólo un borde (izquierdo, derecho o el más cercano a los puntos)", () =>
            {
                var g = SyntheticHillside();
                var o = new TrackSettings { UseImage = false };
                var ta = new TrackAnalyzer(g, o.ToCore());
                var axis = ta.FollowPath(new XYZ(20, 101, 0), new XYZ(180, 101.5, 0));
                var e = ta.Edges(axis, true);
                // Puntos marcados junto al borde derecho (sur, en sentido de avance hacia el este)
                var clicks = new List<XYZ> { new XYZ(40, 99, 0), new XYZ(100, 99, 0), new XYZ(160, 99.5, 0) };
                string S(bool[] s) => (s[0] ? "I" : "") + (s[1] ? "D" : "");
                o.Sides = BordesVial.MasCercano; string near = S(TrackService.Sides(e, o, clicks));
                o.Sides = BordesVial.Izquierdo; string left = S(TrackService.Sides(e, o, clicks));
                o.Sides = BordesVial.Derecho; string right = S(TrackService.Sides(e, o, null));
                o.Sides = BordesVial.Ambos; string both = S(TrackService.Sides(e, o, clicks));
                Check(near == "D" && left == "I" && right == "D" && both == "ID", string.Format("cercano {0}, izq {1}, der {2}, ambos {3}", near, left, right, both));
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    o.Sides = BordesVial.MasCercano;
                    o.LayerEdges = "PRUEBA-VIAL-UNBORDE";
                    int n = TrackService.Draw(tr, db, e, o, clicks);
                    tr.Abort();
                    Check(n == 1, "una sola polilínea: " + n);
                }
                return "cercano → derecho; izquierdo/derecho/ambos correctos";
            });

            Step("Vial asfaltado a su capa y unión del extremo a un borde existente", () =>
            {
                // Plataforma llana gris oscuro (asfalto) y un borde existente que cruza el final del vial
                int n = 200;
                var flat = new float[n * n];
                for (int k = 0; k < flat.Length; k++) flat[k] = 100f;
                var dem = new GridDem(n, n, 1000.25, 2099.75, 0.5, 0.5, flat);
                int w = 400;
                var px = new byte[w * w * 4];
                for (int j = 0; j < w; j++)
                    for (int i = 0; i < w; i++)
                    {
                        double y = 2100 - (j + 0.5) * 0.25; int o = (j * w + i) * 4;
                        bool road = y > 2047 && y < 2053;
                        px[o] = road ? (byte)78 : (byte)60; px[o + 1] = road ? (byte)75 : (byte)110; px[o + 2] = road ? (byte)75 : (byte)150; px[o + 3] = 255;
                    }
                var img = new RgbRaster(w, w, px, new WorldFile { A = 0.25, E = -0.25, C = 1000.125, F = 2099.875 });
                var o2 = new TrackSettings { LayerEdges = "PRUEBA-VIAL-TIERRA", LayerPaved = "PRUEBA-VIAL-ASFALTO", DefaultWidth = 6, UseImage = true, SnapDistance = 3 };
                var ta = new TrackAnalyzer(dem, o2.ToCore(), img);
                var axis = new List<XYZ>();
                for (double x = 1010; x <= 1088; x += 1) axis.Add(new XYZ(x, 2050, 0));
                var e = ta.Edges(axis, false);
                ta.ClassifySurface(e);
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = CadUtil.ModelSpace(tr, db);
                    CadUtil.EnsureRegApp(tr, db);
                    // Borde existente (de otro vial) a 2 m del final
                    CadUtil.EnsureLayer(tr, db, "PRUEBA-VIAL-TIERRA", 2);
                    var ex = new Polyline();
                    ex.AddVertexAt(0, new Point2d(1090, 2000), 0, 0, 0);
                    ex.AddVertexAt(1, new Point2d(1090, 2100), 0, 0, 0);
                    ex.Layer = "PRUEBA-VIAL-TIERRA";
                    CadUtil.Add(tr, ms, ex);
                    CadUtil.SetXData(ex, TrackService.KindEdge, new TypedValue((int)DxfCode.ExtendedDataAsciiString, "IZQUIERDO"), new TypedValue((int)DxfCode.ExtendedDataAsciiString, "otro"));
                    int drawn = TrackService.Draw(tr, db, e, o2);
                    int snapped = TrackService.LastSnapped;
                    int onPaved = 0; double maxX = 0;
                    foreach (ObjectId id in ms)
                        if (tr.GetObject(id, OpenMode.ForRead) is Polyline pl && pl.Layer == "PRUEBA-VIAL-ASFALTO")
                        {
                            onPaved++;
                            maxX = Math.Max(maxX, Math.Max(pl.GetPoint2dAt(0).X, pl.GetPoint2dAt(pl.NumberOfVertices - 1).X));
                        }
                    tr.Abort(); // sólo comprobar
                    Check(e.Paved == true && onPaved == 2, "bordes en la capa de asfaltados: " + onPaved);
                    Check(snapped == 2 && Math.Abs(maxX - 1090) < 0.01, "extremos unidos al borde existente: " + snapped + ", x=" + maxX.ToString("F2"));
                    return string.Format("firme gris (brillo {0:F0}) → asfalto; {1} extremos unidos (deshecho)", e.Brightness, snapped);
                }
            });

            Step("Árboles y zonas verdes dibujados (bloque, escala de copa, sombreado)", () =>
            {
                var res = new VegetationResult();
                res.Trees.Add(new TreeSpot { X = 3000, Y = 3000, Ground = 50, Height = 6, Radius = 2.5 });
                res.Trees.Add(new TreeSpot { X = 3010, Y = 3004, Ground = 51, Height = 4, Radius = 1.5 });
                res.Zones.Add(new List<XYZ> { new XYZ(3020, 3000, 0), new XYZ(3040, 3000, 0), new XYZ(3040, 3015, 0), new XYZ(3020, 3015, 0) });
                var o = new VegetationOptions { LayerTrees = "PRUEBA-ARBOLES", LayerZones = "PRUEBA-ZONAS-VERDES", HatchZones = true };
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    VegetationCommands.DrawResult(tr, db, res, o, new Bounds2 { MinX = 2990, MinY = 2990, MaxX = 3050, MaxY = 3020 }, out int trees, out int skipped, out int zones);
                    // Segunda pasada: los árboles ya están y no se repiten
                    VegetationCommands.DrawResult(tr, db, res, new VegetationOptions { LayerTrees = "PRUEBA-ARBOLES", DrawZones = false }, new Bounds2 { MinX = 2990, MinY = 2990, MaxX = 3050, MaxY = 3020 }, out int trees2, out int skipped2, out _);
                    double scale = 0; int hatches = 0;
                    foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                    {
                        var ent = tr.GetObject(id, OpenMode.ForRead);
                        if (ent is BlockReference br && br.Layer == "PRUEBA-ARBOLES" && Math.Abs(br.Position.X - 3000) < 1e-6)
                        {
                            var ext = br.GeometricExtents; // radio dibujado = radio de copa
                            scale = Math.Max(ext.MaxPoint.X - 3000, 3000 - ext.MinPoint.X);
                        }
                        if (ent is Hatch h && h.Layer == "PRUEBA-ZONAS-VERDES") hatches++;
                    }
                    tr.Commit();
                    Check(trees == 2 && zones == 1 && hatches == 1, string.Format("{0} árboles, {1} zonas, {2} sombreados", trees, zones, hatches));
                    Check(trees2 == 0 && skipped2 == 2, "sin repetir árboles existentes");
                    Check(Math.Abs(scale - 2.5) < 0.05, "copa dibujada con su radio: " + scale.ToString("F2"));
                    return string.Format("{0} árboles (copa de {1:F1} m de radio), {2} zona verde sombreada; segunda pasada sin repetir", trees, scale, zones);
                }
            });

            if (Environment.GetEnvironmentVariable("ITCP_SIN_RED") == null)
                Step("Datos abiertos: edificios del Catastro dibujados y sin duplicar (Internet)", () =>
                {
                    var bb = new Bounds2 { MinX = 561600, MinY = 4132100, MaxX = 561800, MaxY = 4132300 };
                    var feats = OpenData.Buildings(bb, 25830);
                    var zone = new List<XYZ> { new XYZ(bb.MinX, bb.MinY, 0), new XYZ(bb.MaxX, bb.MinY, 0), new XYZ(bb.MaxX, bb.MaxY, 0), new XYZ(bb.MinX, bb.MaxY, 0) };
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        int drawn = 0;
                        foreach (var f in feats) if (OpenDataCommands.Draw(tr, db, f, OpenDataCommands.KindBuilding, "PRUEBA-CATASTRO", 30, zone, false).Count > 0) drawn++;
                        var ids = OpenDataCommands.ExistingIds(tr, db);
                        int known = feats.Count(f => ids.Contains(OpenDataCommands.KindBuilding + "|" + f.Id));
                        tr.Commit();
                        Check(feats.Count > 20 && drawn > 20 && known == drawn, string.Format("{0} descargados, {1} dibujados, {2} reconocidos", feats.Count, drawn, known));
                        return string.Format("{0} edificios dibujados en PRUEBA-CATASTRO; al repetir se reconocen y no se duplican", drawn);
                    }
                });

            Step("Vial: no se duplica un tramo ya dibujado", () =>
            {
                var g = SyntheticHillside();
                var o = new TrackSettings { LayerEdges = "PRUEBA-VIAL-BORDE", UseImage = false };
                var ta = new TrackAnalyzer(g, o.ToCore());
                // Ida por la pista ya dibujada y prolongación hasta x=195
                var axis = ta.FollowPath(new XYZ(60, 101, 0), new XYZ(195, 101, 0));
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var pieces = TrackService.NewPieces(tr, db, axis, o, out double removed);
                    tr.Commit();
                    double len = pieces.Sum(p => RasterOps.Length(p));
                    Check(removed > 100 && len < 25, "omitido " + removed.ToString("F0") + " m, nuevo " + len.ToString("F0") + " m");
                    return string.Format("{0} trozo(s) nuevos ({1:F0} m), {2:F0} m omitidos", pieces.Count, len, removed);
                }
            });

            Step("Lectura de la ortofoto insertada para bordes por color", () =>
            {
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    RasterImage img = null;
                    foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                        if (tr.GetObject(id, OpenMode.ForRead) is RasterImage ri) { img = ri; break; }
                    if (img == null) return "sin imagen";
                    var cs = img.Orientation;
                    var c = cs.Origin + cs.Xaxis * 0.5 + cs.Yaxis * 0.5;
                    var found = ImageService.FindImageAt(tr, db, c.X, c.Y);
                    Check(found != null, "imagen bajo el punto");
                    var r = ImageService.LoadRaster(tr, found, 0.5);
                    Check(r != null && r.TryGet(c.X, c.Y, out double R, out double G, out double B), "color en el centro");
                    tr.Commit();
                    return r.Width + "x" + r.Height + " px en memoria";
                }
            });

            CadUtil.Msg(_fail == 0 ? "ITPRUEBA: TODAS LAS PRUEBAS OK" : "ITPRUEBA: FALLOS = " + _fail);
        }

        /// <summary>
        /// Resumen de un plano para estudiar cómo se dibuja: entidades por capa, polilíneas de caminos (tramos rectos
        /// y de arco, radios) y textos de cota/etiqueta (tipo, giro, si están sobre una curva). Salida en ITCP_SALIDA\analisis.txt.
        /// </summary>
        [CommandMethod("ITCP", "ITPRUEBAANALIZAR", CommandFlags.Modal)]
        public void Analyze()
        {
            var db = CadUtil.Doc.Database;
            string dir = Environment.GetEnvironmentVariable("ITCP_SALIDA") ?? Path.GetTempPath();
            var sb = new System.Text.StringBuilder();
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
                var byLayer = new SortedDictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
                var ents = new List<Entity>();
                foreach (ObjectId id in ms)
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    ents.Add(e);
                    if (!byLayer.TryGetValue(e.Layer, out var d)) byLayer[e.Layer] = d = new Dictionary<string, int>();
                    string t = id.ObjectClass.DxfName;
                    d[t] = d.TryGetValue(t, out int c) ? c + 1 : 1;
                }
                sb.AppendLine("== Entidades por capa");
                foreach (var kv in byLayer)
                    sb.AppendLine(kv.Key + ": " + string.Join(", ", kv.Value.OrderByDescending(x => x.Value).Select(x => x.Key + " " + x.Value)));

                sb.AppendLine().AppendLine("== Polilíneas de capas con 'camin' o 'vial'");
                foreach (var g in ents.OfType<Polyline>().Where(p => p.Layer.IndexOf("camin", StringComparison.OrdinalIgnoreCase) >= 0 || p.Layer.IndexOf("vial", StringComparison.OrdinalIgnoreCase) >= 0).GroupBy(p => p.Layer))
                {
                    int segs = 0, arcs = 0; var lens = new List<double>(); var radii = new List<double>(); var sweeps = new List<double>();
                    int tangentJoins = 0, joins = 0;
                    foreach (var p in g)
                    {
                        int n = p.Closed ? p.NumberOfVertices : p.NumberOfVertices - 1;
                        Vector2d? prevEnd = null;
                        for (int i = 0; i < n; i++)
                        {
                            segs++;
                            double bulge = p.GetBulgeAt(i);
                            var a = p.GetPoint2dAt(i); var b = p.GetPoint2dAt((i + 1) % p.NumberOfVertices);
                            double chord = a.GetDistanceTo(b);
                            Vector2d startDir, endDir;
                            if (Math.Abs(bulge) > 1e-9)
                            {
                                arcs++;
                                var arc = p.GetArcSegment2dAt(i);
                                radii.Add(arc.Radius);
                                double sweep = 4 * Math.Atan(Math.Abs(bulge)) * 180 / Math.PI;
                                sweeps.Add(sweep);
                                lens.Add(arc.Radius * sweep * Math.PI / 180);
                                double th = 4 * Math.Atan(bulge);
                                var chordDir = (b - a).GetNormal();
                                startDir = chordDir.RotateBy(-th / 2); endDir = chordDir.RotateBy(th / 2);
                            }
                            else
                            {
                                lens.Add(chord);
                                startDir = endDir = (b - a).Length > 0 ? (b - a).GetNormal() : new Vector2d(1, 0);
                            }
                            if (prevEnd.HasValue)
                            {
                                joins++;
                                if (prevEnd.Value.GetAngleTo(startDir) < 2 * Math.PI / 180) tangentJoins++;
                            }
                            prevEnd = endDir;
                        }
                    }
                    string Pct(List<double> v, double q) { if (v.Count == 0) return "-"; var s = v.OrderBy(x => x).ToList(); return s[(int)Math.Min(s.Count - 1, q * s.Count)].ToString("F1", ci); }
                    sb.AppendLine(string.Format(ci, "{0}: {1} polilíneas, {2} tramos, {3} arcos ({4:P0}); longitud tramo p10/p50/p90 = {5}/{6}/{7} m; radio p10/p50/p90 = {8}/{9}/{10} m; ángulo de arco p50 = {11}°; uniones tangentes {12}/{13}; elevación {14}",
                        g.Key, g.Count(), segs, arcs, segs > 0 ? (double)arcs / segs : 0, Pct(lens, .1), Pct(lens, .5), Pct(lens, .9), Pct(radii, .1), Pct(radii, .5), Pct(radii, .9), Pct(sweeps, .5), tangentJoins, joins,
                        string.Join("/", g.Select(p => p.Elevation.ToString("F0", ci)).Distinct().Take(3))));
                }
                foreach (var g in ents.Where(e => (e is Polyline3d || e is Spline || e is Line || e is Arc) && (e.Layer.IndexOf("camin", StringComparison.OrdinalIgnoreCase) >= 0 || e.Layer.IndexOf("vial", StringComparison.OrdinalIgnoreCase) >= 0)).GroupBy(e => e.Layer + " " + e.GetType().Name))
                    sb.AppendLine(g.Key + ": " + g.Count());

                sb.AppendLine().AppendLine("== Textos de capas con 'cota'");
                var curves = ents.OfType<Curve>().Where(c => !(c is Line) && c.Layer.IndexOf("cota", StringComparison.OrdinalIgnoreCase) < 0).ToList();
                foreach (var g in ents.Where(e => (e is MText || e is DBText) && e.Layer.IndexOf("cota", StringComparison.OrdinalIgnoreCase) >= 0).GroupBy(e => e.Layer))
                {
                    int mt = 0, dt = 0, onCurve = 0, ours = 0, horiz = 0, sample = 0, matchZ = 0;
                    var kinds = new Dictionary<string, int>();
                    var examples = new List<string>();
                    foreach (var e in g)
                    {
                        string k = CadUtil.XKind(e) ?? "(sin datos ITCP)";
                        kinds[k] = kinds.TryGetValue(k, out int c) ? c + 1 : 1;
                        Point3d p; double rot, h; string txt;
                        if (e is MText m) { mt++; p = m.Location; rot = m.Rotation; h = m.TextHeight; txt = m.Text; }
                        else { var t = (DBText)e; dt++; p = t.Position; rot = t.Rotation; h = t.Height; txt = t.TextString; }
                        if (Math.Abs(Math.Sin(rot)) < 0.02) horiz++;
                        // Sólo una muestra (la búsqueda sobre curvas es lenta en planos grandes)
                        if (sample++ < 300)
                        {
                            var near = curves.Where(c => { try { var ex = c.GeometricExtents; return p.X > ex.MinPoint.X - h && p.X < ex.MaxPoint.X + h && p.Y > ex.MinPoint.Y - h && p.Y < ex.MaxPoint.Y + h; } catch { return false; } })
                                .Select(c => { try { var q = c.GetClosestPointTo(new Point3d(p.X, p.Y, c.StartPoint.Z), Vector3d.ZAxis, false); return new { c, d = Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y)) }; } catch { return null; } })
                                .Where(x => x != null && x.d < 1.5 * h).OrderBy(x => x.d).FirstOrDefault();
                            if (near != null)
                            {
                                onCurve++;
                                if (double.TryParse(txt.Replace(',', '.'), System.Globalization.NumberStyles.Float, ci, out double v) && Math.Abs(v - near.c.StartPoint.Z) < 0.51) matchZ++;
                            }
                            if (examples.Count < 6) examples.Add(string.Format(ci, "'{0}' {1} rot {2:F0}° h {3:F2}{4}", txt, e.GetType().Name, rot * 180 / Math.PI, h, near != null ? " sobre curva " + near.c.Layer : ""));
                        }
                    }
                    sb.AppendLine(string.Format("{0}: {1} MText, {2} textos; horizontales {3}; de la muestra ({4}) sobre una curva {5} (con su cota {6}); tipos: {7}",
                        g.Key, mt, dt, horiz, Math.Min(sample, 300), onCurve, matchZ, string.Join(", ", kinds.Select(x => x.Key + " " + x.Value))));
                    foreach (var ex in examples) sb.AppendLine("   " + ex);
                }
                foreach (var g in ents.Where(e => !(e is MText) && !(e is DBText) && e.Layer.IndexOf("cota", StringComparison.OrdinalIgnoreCase) >= 0).GroupBy(e => e.Layer + " " + e.GetType().Name))
                    sb.AppendLine("  otras en " + g.Key + ": " + g.Count());
                tr.Commit();
            }
            File.WriteAllText(Path.Combine(dir, "analisis.txt"), sb.ToString());
            CadUtil.Msg("ITPRUEBAANALIZAR: escrito analisis.txt");
        }

        /// <summary>
        /// Medida de tiempos del etiquetado alineado y del borrado sobre un plano real (ITCP_CAPAS = capas de curvas,
        /// ITCP_SUP = superficie si el dibujo no la tiene). Informe en ITCP_SALIDA\rendimiento.txt e imagen de control.
        /// </summary>
        [CommandMethod("ITCP", "ITPRUEBARENDIMIENTO", CommandFlags.Modal)]
        public void Performance()
        {
            var db = CadUtil.Doc.Database;
            string dir = Environment.GetEnvironmentVariable("ITCP_SALIDA") ?? Path.GetTempPath();
            var log = new System.Text.StringBuilder();
            void L(string s) { log.AppendLine(s); File.WriteAllText(Path.Combine(dir, "rendimiento.txt"), log.ToString()); }
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var surf = SurfaceManager.Get(db);
                if (surf == null && Environment.GetEnvironmentVariable("ITCP_SUP") != null) surf = SurfaceIO.Load(Environment.GetEnvironmentVariable("ITCP_SUP"));
                L("Superficie: " + (surf == null ? "ninguna" : surf.Describe()) + string.Format(" ({0:F1} s)", sw.Elapsed.TotalSeconds));
                var layers = (Environment.GetEnvironmentVariable("ITCP_CAPAS") ?? "Cv_5m").Split(',');
                var o = new LabelOptions { Mode = ModoEtiquetado.AutomaticoAlineado, Layer = "PRUEBA-ALINEADAS", CurveLayers = string.Join(",", layers), AlignSpacing = 50, Mask = true };
                // Se parte sin etiquetas (las que ya tuviera el plano se quitan en la copia)
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    int del = ContourLabeler.DeleteLabels(tr, db, "", null, true, false, false, out _, out _);
                    tr.Commit();
                    L("Etiquetas previas quitadas: " + del);
                }
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var curves = ContourLabeler.CurvesOnLayers(tr, db, layers);
                    var area = ContourLabeler.CurvesExtent(tr, curves);
                    L(string.Format("{0} curvas en {1}; extensión {2:F0} x {3:F0} m", curves.Count, string.Join(",", layers), area.Width, area.Height));
                    sw.Restart();
                    var flows = surf != null ? FlowLines.Trace(surf, area, new FlowLines.Options { Spacing = o.AlignSpacing }).Cast<IList<XYZ>>().ToList() : new List<IList<XYZ>>();
                    L(string.Format("Líneas de máxima pendiente: {0} ({1} de relleno) en {2:F1} s", flows.Count, FlowLines.Filled, sw.Elapsed.TotalSeconds));
                    sw.Restart();
                    var edges = ContourLabeler.EdgesOnLayers(tr, db, LayerListEditor.SplitLayers(o.RoadLayers), area);
                    var roads = RoadAxes.FromEdges(edges, terrain: surf).Cast<IList<XYZ>>().ToList();
                    L(string.Format("Ejes de caminos: {0} ({1:F0} m) de {2} bordes en {3:F1} s", roads.Count, roads.Sum(r => RasterOps.Length(r)), edges.Count, sw.Elapsed.TotalSeconds));

                    // Método antiguo (IntersectWith por recorrido) sobre 10 líneas, para comparar
                    sw.Restart();
                    var old = new ContourLabeler(tr, db, new LabelOptions { Layer = "PRUEBA-ANTIGUO", CurveLayers = o.CurveLayers, Mask = true }, surf) { AvoidOverlap = true, ShiftOnOverlap = false };
                    foreach (var path in flows.Take(10)) old.LabelAlongPath(curves, path);
                    double oldPer = sw.Elapsed.TotalSeconds / Math.Max(1, Math.Min(10, flows.Count));
                    L(string.Format("Método antiguo: {0:F2} s por línea -> unos {1:F0} s para las {2} líneas", oldPer, oldPer * flows.Count, flows.Count));
                    // Se deshacen las etiquetas de la comparación
                    foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                        if (tr.GetObject(id, OpenMode.ForRead) is MText m && m.Layer == "PRUEBA-ANTIGUO") { m.UpgradeOpen(); m.Erase(); }

                    sw.Restart();
                    var lab = new ContourLabeler(tr, db, o, surf) { AvoidOverlap = true, ShiftOnOverlap = true, ShiftLimit = o.MaxShift, SameValueDistance = o.AlignSpacing / 2 };
                    lab.LabelAligned(curves, roads, flows);
                    L(string.Format("Método nuevo: {0} etiquetas ({1} por caminos, {2} desplazadas, {3} omitidas, {4} sin repetir) en {5:F1} s", lab.Count, lab.OnRoads, lab.Shifted, lab.Skipped, lab.Repeated, sw.Elapsed.TotalSeconds));

                    // Huecos: cruces de cada columna sin etiqueta cerca
                    var labels = new List<XYZ>();
                    var values = new List<string>();
                    foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                        if (tr.GetObject(id, OpenMode.ForRead) is MText m && m.Layer == "PRUEBA-ALINEADAS") { labels.Add(new XYZ(m.Location.X, m.Location.Y, 0)); values.Add(m.Contents); }
                    int dupes = 0, crowded = 0;
                    for (int i = 0; i < labels.Count; i++)
                        for (int j = i + 1; j < labels.Count; j++)
                        {
                            double d2 = (labels[i].X - labels[j].X) * (labels[i].X - labels[j].X) + (labels[i].Y - labels[j].Y) * (labels[i].Y - labels[j].Y);
                            if (values[i] == values[j] && d2 < 25 * 25) dupes++;
                            if (d2 < 3 * 3) crowded++;
                        }
                    L(string.Format("Misma cota a menos de 25 m: {0} parejas; etiquetas a menos de 3 m: {1} parejas", dupes, crowded));
                    var verts = curves.Select(id => (IList<XYZ>)CadUtil.CurveVertices((Curve)tr.GetObject(id, OpenMode.ForRead), 2)).ToList();
                    var idx = new CrossingIndex(verts);
                    int crossings = 0, missing = 0;
                    foreach (var path in flows.Concat(roads))
                        foreach (var x in idx.Cross(path))
                        {
                            crossings++;
                            if (!labels.Any(p => (p.X - x.X) * (p.X - x.X) + (p.Y - x.Y) * (p.Y - x.Y) < 64)) missing++;
                        }
                    L(string.Format("Cruces {0}; sin etiqueta a menos de 8 m: {1} ({2:P1})", crossings, missing, (double)missing / Math.Max(1, crossings)));

                    // Imagen de control
                    try
                    {
                        int W = 2000, H = (int)(W * area.Height / area.Width);
                        double k = W / area.Width;
                        System.Drawing.PointF P(double x, double y) => new System.Drawing.PointF((float)((x - area.MinX) * k), (float)((area.MaxY - y) * k));
                        using (var bmp = new System.Drawing.Bitmap(W, H))
                        using (var gr = System.Drawing.Graphics.FromImage(bmp))
                        {
                            gr.Clear(System.Drawing.Color.FromArgb(33, 40, 48));
                            using (var pc = new System.Drawing.Pen(System.Drawing.Color.FromArgb(0, 150, 170), 1))
                                foreach (var v in verts) if (v.Count > 1) gr.DrawLines(pc, v.Select(q => P(q.X, q.Y)).ToArray());
                            using (var pe = new System.Drawing.Pen(System.Drawing.Color.FromArgb(200, 120, 60), 1))
                                foreach (var v in edges) if (v.Count > 1) gr.DrawLines(pe, v.Select(q => P(q.X, q.Y)).ToArray());
                            using (var pf = new System.Drawing.Pen(System.Drawing.Color.FromArgb(120, 230, 220, 60), 1))
                                foreach (var l in flows) gr.DrawLines(pf, l.Select(q => P(q.X, q.Y)).ToArray());
                            using (var pr = new System.Drawing.Pen(System.Drawing.Color.FromArgb(255, 80, 80), 1.5f))
                                foreach (var l in roads) gr.DrawLines(pr, l.Select(q => P(q.X, q.Y)).ToArray());
                            foreach (var p in labels) { var c = P(p.X, p.Y); gr.FillRectangle(System.Drawing.Brushes.White, c.X - 3, c.Y - 2, 6, 4); }
                            bmp.Save(Path.Combine(dir, "rendimiento.png"), System.Drawing.Imaging.ImageFormat.Png);
                        }
                        // Recorte a escala de una ventana (ITCP_RECORTE = x0,y0,x1,y1): curvas de 1 y 5 m y etiquetas con su tamaño real
                        var rc = Environment.GetEnvironmentVariable("ITCP_RECORTE");
                        if (!string.IsNullOrEmpty(rc))
                        {
                            var v4 = rc.Split(',').Select(t => double.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                            double kx = 1600 / (v4[2] - v4[0]);
                            int H2 = (int)((v4[3] - v4[1]) * kx);
                            System.Drawing.PointF Q(double x, double y) => new System.Drawing.PointF((float)((x - v4[0]) * kx), (float)((v4[3] - y) * kx));
                            using (var bmp = new System.Drawing.Bitmap(1600, H2))
                            using (var gr = System.Drawing.Graphics.FromImage(bmp))
                            {
                                gr.Clear(System.Drawing.Color.FromArgb(33, 40, 48));
                                gr.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                                var win = new Bounds2 { MinX = v4[0], MinY = v4[1], MaxX = v4[2], MaxY = v4[3] };
                                foreach (var lay in new[] { "Cv_1m", "Cv_5m" })
                                    using (var pc = new System.Drawing.Pen(lay == "Cv_5m" ? System.Drawing.Color.FromArgb(60, 200, 60) : System.Drawing.Color.FromArgb(0, 130, 150), lay == "Cv_5m" ? 1.4f : 1f))
                                        foreach (var id in ContourLabeler.CurvesOnLayers(tr, db, new[] { lay }))
                                        {
                                            var c = (Curve)tr.GetObject(id, OpenMode.ForRead);
                                            try { var e = c.GeometricExtents; if (e.MaxPoint.X < win.MinX || e.MinPoint.X > win.MaxX || e.MaxPoint.Y < win.MinY || e.MinPoint.Y > win.MaxY) continue; } catch { continue; }
                                            var v = CadUtil.CurveVertices(c, 1);
                                            if (v.Count > 1) gr.DrawLines(pc, v.Select(q => Q(q.X, q.Y)).ToArray());
                                        }
                                using (var pe = new System.Drawing.Pen(System.Drawing.Color.FromArgb(230, 230, 230), 1.5f))
                                    foreach (var v in edges) if (v.Count > 1) gr.DrawLines(pe, v.Select(q => Q(q.X, q.Y)).ToArray());
                                using (var pf = new System.Drawing.Pen(System.Drawing.Color.FromArgb(255, 60, 255), 2.5f))
                                    foreach (var l in flows) gr.DrawLines(pf, l.Select(q => Q(q.X, q.Y)).ToArray());
                                using (var pr = new System.Drawing.Pen(System.Drawing.Color.FromArgb(255, 80, 80), 1.5f))
                                    foreach (var l in roads) gr.DrawLines(pr, l.Select(q => Q(q.X, q.Y)).ToArray());
                                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                                    if (tr.GetObject(id, OpenMode.ForRead) is MText m && m.Layer == "PRUEBA-ALINEADAS")
                                    {
                                        var b = SpotService.Box(m);
                                        double ca = Math.Cos(b.Angle), sa = Math.Sin(b.Angle);
                                        var poly = new[] { new[] { -1, -1 }, new[] { 1, -1 }, new[] { 1, 1 }, new[] { -1, 1 } }
                                            .Select(s => Q(b.Cx + s[0] * b.Hw * ca - s[1] * b.Hh * sa, b.Cy + s[0] * b.Hw * sa + s[1] * b.Hh * ca)).ToArray();
                                        gr.FillPolygon(System.Drawing.Brushes.White, poly);
                                    }
                                bmp.Save(Path.Combine(dir, "recorte.png"), System.Drawing.Imaging.ImageFormat.Png);
                            }
                        }
                    }
                    catch (System.Exception ex) { L("Imagen: " + ex.Message); }
                    tr.Commit();
                }
                // Borrado de todas las etiquetas creadas (todo el dibujo)
                sw.Restart();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    int n = ContourLabeler.DeleteLabels(tr, db, "", null, true, false, false, out _, out _);
                    tr.Commit();
                    L(string.Format("Borrar etiquetas (todo el dibujo): {0} en {1:F1} s", n, sw.Elapsed.TotalSeconds));
                }
            }
            catch (System.Exception ex) { L("ERROR " + ex); }
        }

        /// <summary>Capturas PNG de los diálogos de opciones (revisión del diseño sin abrir AutoCAD).</summary>
        [CommandMethod("ITCP", "ITPRUEBADIALOGOS", CommandFlags.Modal)]
        public void DialogShots()
        {
            string dir = Environment.GetEnvironmentVariable("ITCP_SALIDA") ?? Path.GetTempPath();
            string log = Path.Combine(dir, "dlg_log.txt");
            void Log(string t) => File.AppendAllText(log, t + Environment.NewLine);
            File.WriteAllText(log, "");
            var forms = new List<KeyValuePair<string, Func<System.Windows.Forms.Form>>>
            {
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("etiquetas", () => new OptionsForm("Etiquetas de curvas de nivel", new LabelOptions { Mode = ModoEtiquetado.AutomaticoAlineado, AlignSpacing = 100 }, "Se etiquetan las curvas de las capas elegidas.")),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("cotas", () => new OptionsForm("Situar cotas", new SpotOptions())),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("pistas", () => new OptionsForm("Pistas y viales", new TrackSettings(), "Los bordes se buscan con perfiles transversales: cambio de pendiente (talud, cuneta), escalón (bordillo) y, si hay ortofoto bajo la pista, cambio de color.")),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("curvar", () => new OptionsForm("Curvar", new ContourOptions(), "Superficie: demo   Z[480,00 .. 560,00]")),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("perfil", () => new OptionsForm("Perfil longitudinal", new LongProfileOptions())),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("imagenes", () => new OptionsForm("Insertar imágenes georreferenciadas", new ImageOptions())),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("datosabiertos", () => new OptionsForm("Infraestructuras de datos abiertos", new OpenDataOptions(), "Descarga de los servicios oficiales (WFS INSPIRE) las huellas de los edificios y las parcelas del Catastro y los ejes de carreteras y caminos del IGN en la zona que indique.")),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("vegetacion", () => new OptionsForm("Árboles y zonas verdes", new VegetationOptions(), "La superficie actual debe ser el MDS del vuelo y debe haber una ortofoto insertada en la zona.")),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("crearsup", () => new OptionsForm("Crear superficie (triangulación)", new SurfaceCreateOptions())),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("dibujarsup", () => new OptionsForm("Dibujar superficie", new SurfaceDrawOptions { GridStep = 2 })),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("transversales", () => new OptionsForm("Perfiles transversales", new CrossOptions())),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("actualizar", () => new OptionsForm("Actualizaciones de IM-Terra", new UpdateOptions(), "Origen de las nuevas versiones y comprobación al iniciar AutoCAD.")),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("aviso-version", () => new UpdateForm(new Version(0, 2, 0),
                    new UpdateInfo { Version = new Version(0, 3, 0), Date = "2026-11-10", Notes = "Perfiles: sentido desde el extremo más cercano.\nCruces con el color de la capa.\nRetícula y escala del cajetín." })),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("reticula", () => new OptionsForm("Retícula de coordenadas", new GridOptions(), "Medidas en unidades de papel (mm).")),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("cajetin", () => new OptionsForm("Escala del cajetín", new ScaleBarOptions(), "Bloque AE_ESCALAS con los atributos ESC_NUM y M1...M6.")),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("importar", () => new ImportPointsForm(new ImportFormatOptions(), new PointDrawOptions())),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("menu", () =>
                {
                    // Spec 065 (T5.2): con una pestaña y un panel ocultos y la barra de menús del CAD oculta (MENUBAR = 0)
                    var o = new IMTerra.Core.MenuOptions();
                    o.HiddenTabs.Add("ITCP_TAB_HOJAS");
                    o.HiddenPanels.Add("Mallas");
                    return new MenuForm(o, IMTerra.Core.CommandTable.Tabs, 0);
                }),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("menu_125", () =>
                {
                    // Spec 065: el cuadro con la pantalla al 125 % (simulado: medidas y letra por 1,25)
                    MenuForm.TestScale = 1.25f;
                    try { return new MenuForm(new IMTerra.Core.MenuOptions(), IMTerra.Core.CommandTable.Tabs, 0); }
                    finally { MenuForm.TestScale = 0; }
                }),
                new KeyValuePair<string, Func<System.Windows.Forms.Form>>("menu_barra", () =>
                {
                    // Spec 065 (T7.5): página «Barra de menús», con un orden propio y un submenú elegido; Mallas llevada a IM-Terra
                    var o = new IMTerra.Core.MenuOptions();
                    IMTerra.Core.MenuEdit.MovePanel(o, IMTerra.Core.CommandTable.Tabs, "Mallas", "ITCP_TAB", int.MaxValue);
                    var f = new MenuForm(o, IMTerra.Core.CommandTable.Tabs, 1);
                    f.SelectBar("Superficies");
                    f.Up(); f.Up();
                    return f;
                }),
            };
            foreach (var kv in forms)
            {
                System.Windows.Forms.Form f = null;
                try
                {
                    Log("creando " + kv.Key);
                    f = kv.Value();
                    f.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
                    f.Location = new System.Drawing.Point(-4000, -4000);
                    f.ShowInTaskbar = false;
                    f.Show();
                    System.Windows.Forms.Application.DoEvents();
                    using (var bmp = new System.Drawing.Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(Path.Combine(dir, "dlg_" + kv.Key + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Log(kv.Key + " " + f.Width + "x" + f.Height);
                }
                catch (System.Exception ex) { Log(kv.Key + " ERROR " + ex); }
                finally { if (f != null) { f.Close(); f.Dispose(); } }
            }
            Log("fin");
        }

        /// <summary>
        /// Demostración sobre un dibujo real: superficie (ITCP_SUP) y cotas automáticas en la capa ITCP_CAPA.
        /// Variables: ITCP_SUP, ITCP_CAPA, ITCP_PENDIENTE, ITCP_SEPARACION.
        /// </summary>
        [CommandMethod("ITCP", "ITPRUEBACOTAS", CommandFlags.Modal)]
        public void DemoFlatSpots()
        {
            var db = CadUtil.Doc.Database;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            string path = Environment.GetEnvironmentVariable("ITCP_SUP");
            var o = new SpotOptions
            {
                Layer = Environment.GetEnvironmentVariable("ITCP_CAPA") ?? "CV-COTAS-AUTO",
                AutoMaxSlope = double.Parse(Environment.GetEnvironmentVariable("ITCP_PENDIENTE") ?? "5", ci),
                AutoSpacing = double.Parse(Environment.GetEnvironmentVariable("ITCP_SEPARACION") ?? "30", ci),
                Mask = true
            };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var s = SurfaceIO.Load(path);
            CadUtil.Msg("Superficie: " + s.Describe() + " (" + sw.ElapsedMilliseconds + " ms)");
            using (var tr = db.TransactionManager.StartTransaction())
            {
                sw.Restart();
                int n = SpotService.PlaceAuto(tr, db, s, null, o, out int ex);
                tr.Commit();
                CadUtil.Msg("ITPRUEBACOTAS: " + n + " cotas automáticas en " + o.Layer + " (" + sw.ElapsedMilliseconds + " ms)");
            }
        }

        /// <summary>Ladera al 40 % con una pista de 6 m (y entre 100 y 106).</summary>
        static GridDem SyntheticHillside()
        {
            int n = 400; double cell = 0.5;
            var data = new float[n * n];
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    double x = (c + 0.5) * cell, y = 200 - (r + 0.5) * cell;
                    double zHill = 600 + 0.40 * y + 0.06 * x;
                    double z = (y >= 100 && y <= 106) ? 640 + 0.06 * x : (y > 106 ? zHill - 2.4 : zHill);
                    data[r * n + c] = (float)z;
                }
            return new GridDem(n, n, 0, n * cell, cell, cell, data) { Name = "ladera" };
        }

        /// <summary>
        /// Demostración de viales sobre un dibujo real (con su ortofoto insertada): sigue la pista por los puntos
        /// de ITCP_PUNTOS ("x1,y1;x2,y2;..|x1,y1;..." una pista por grupo) sobre la superficie ITCP_SUP.
        /// </summary>
        [CommandMethod("ITCP", "ITPRUEBAPISTA", CommandFlags.Modal)]
        public void DemoTracks()
        {
            var db = CadUtil.Doc.Database;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var s = SurfaceIO.Load(Environment.GetEnvironmentVariable("ITCP_SUP"));
            var o = new TrackSettings { DrawAxis = true };
            foreach (var group in (Environment.GetEnvironmentVariable("ITCP_PUNTOS") ?? "").Split('|'))
            {
                var pts = group.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => t.Split(',')).Select(a => new XYZ(double.Parse(a[0], ci), double.Parse(a[1], ci), 0)).ToList();
                if (pts.Count < 2) continue;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var ta = TrackService.Analyzer(tr, db, s, o, pts[0], out string imageName);
                    var axis = new List<XYZ>();
                    double off = 0;
                    for (int k = 1; k < pts.Count; k++)
                    {
                        var seg = ta.FollowPath(pts[k - 1], pts[k]);
                        off += ta.LastOffTrackLength;
                        if (axis.Count > 0) seg.RemoveAt(0);
                        axis.AddRange(seg);
                    }
                    var e = ta.Edges(axis, true);
                    TrackService.Draw(tr, db, e, o);
                    tr.Commit();
                    CadUtil.Msg(string.Format("ITPRUEBAPISTA: {0:F0} m, ancho {1:F1} m, bordes {2:P0}, fuera de pista {3:F0} m, ortofoto: {4} ({5} ms)",
                        RasterOps.Length(e.Axis), e.MeanWidth, e.Detected, off, imageName ?? "ninguna", sw.ElapsedMilliseconds));
                }
            }
        }

        void Step(string name, Func<string> f)
        {
            try
            {
                var r = f();
                CadUtil.Msg("[OK]   " + name + ": " + r);
            }
            catch (System.Exception e)
            {
                _fail++;
                CadUtil.Msg("[FAIL] " + name + ": " + e);
            }
        }

        static void Check(bool c, string msg)
        {
            if (!c) throw new System.Exception("Comprobación fallida: " + msg);
        }

        /// <summary>Texto (MText o de una línea) marcado con el tipo dado: etiquetas y cotas de cualquier versión (spec 067).</summary>
        static bool IsKindText(Entity e, string kind) => (e is MText || e is DBText) && CadUtil.XKind(e) == kind;

        static OBox TextBox(Entity e) => e is MText m ? SpotService.Box(m) : SpotService.Box((DBText)e);

        static string TextOf(Entity e) => e is MText m ? m.Contents : ((DBText)e).TextString;
    }
}
