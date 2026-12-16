using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    public static class SurfaceService
    {
        /// <summary>Crea un TIN a partir de entidades (puntos, bloques, polilíneas/curvas de nivel, líneas 3D, caras...).</summary>
        public static Tin Create(Transaction tr, IEnumerable<ObjectId> ids, SurfaceCreateOptions o, out int nPoints, out int duplicates)
        {
            var pts = PointService.Collect(tr, ids, new PointService.CollectOptions
            {
                IncludeAllEntities = true,
                ArcStep = o.ArcStep,
                Densify = o.Densify,
                MinVertexDistance = o.MinVertexDistance,
                TextAsZ = true
            });
            var xyz = pts.Where(p => p.HasZ).Select(p => new XYZ(p.X, p.Y, p.Z)).ToList();
            nPoints = xyz.Count;
            return TinBuilder.Build(xyz, new TinBuildOptions
            {
                MaxEdgeLength = o.MaxEdgeLength,
                RemoveFlatTriangles = o.RemoveFlat,
                DuplicateTolerance = o.DuplicateTolerance
            }, out duplicates);
        }

        /// <summary>Capas indicadas en una lista separada por «;» (sin vacíos).</summary>
        public static List<string> SplitLayers(string text)
        {
            var l = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return l;
            foreach (var p in text.Split(';'))
            {
                string n = p.Trim();
                if (n.Length > 0 && !l.Contains(n, StringComparer.OrdinalIgnoreCase)) l.Add(n);
            }
            return l;
        }

        /// <summary>
        /// Crea la superficie con roturas, contorno e islas (spec 005): los puntos salen de las entidades designadas (menos las de las capas
        /// de roturas, contorno e islas) y las líneas de esas capas se leen de todo el dibujo. Devuelve el resultado del núcleo con la malla,
        /// los contadores y los avisos. <paramref name="window"/> = (xmin, ymin, xmax, ymax) o null.
        /// </summary>
        public static SurfaceBuildResult CreateMesh(Transaction tr, Database db, IEnumerable<ObjectId> ids, SurfaceCreateOptions o,
            double[] window, Func<double, bool> progress, out int nPoints)
        {
            var breakLayers = SplitLayers(o.BreakLayers);
            var contourLayers = SplitLayers(o.ContourLayer);
            var islandLayers = SplitLayers(o.IslandLayers);
            Func<Entity, bool> special = e =>
                breakLayers.Contains(e.Layer, StringComparer.OrdinalIgnoreCase) || contourLayers.Contains(e.Layer, StringComparer.OrdinalIgnoreCase) ||
                islandLayers.Contains(e.Layer, StringComparer.OrdinalIgnoreCase);
            var pointIds = new List<ObjectId>();
            foreach (var id in ids)
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e != null && !special(e)) pointIds.Add(id);
            }
            var pts = PointService.Collect(tr, pointIds, new PointService.CollectOptions
            {
                IncludeAllEntities = true,
                ArcStep = o.ArcStep,
                Densify = o.Densify,
                MinVertexDistance = o.MinVertexDistance,
                TextAsZ = true
            });
            var xyz = pts.Where(p => p.HasZ).Select(p => new XYZ(p.X, p.Y, p.Z)).ToList();
            nPoints = xyz.Count;

            var bo = new SurfaceBuildOptions
            {
                MaxEdgeLength = o.MaxEdgeLength,
                MaxEdgeExteriorOnly = o.MaxEdgeExteriorOnly,
                MinEdgeLength = o.MinEdgeLength,
                RemoveFlatTriangles = o.RemoveFlat,
                DuplicateTolerance = o.DuplicateTolerance,
                IgnoreZeroZPoints = o.IgnoreZeroPoints,
                IncludeBreaklineVertices = o.IncludeBreakVertices,
                Breaklines = new List<SurfaceBreakline>(),
                Contours = new List<SurfaceBreakline>(),
                Islands = new List<SurfaceBreakline>()
            };
            if (window != null)
            {
                bo.UseWindow = true;
                bo.WindowMinX = window[0]; bo.WindowMinY = window[1]; bo.WindowMaxX = window[2]; bo.WindowMaxY = window[3];
            }
            if (breakLayers.Count + contourLayers.Count + islandLayers.Count > 0)
            {
                var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                    if (c == null) continue;
                    bool isBreak = breakLayers.Contains(c.Layer, StringComparer.OrdinalIgnoreCase);
                    bool isContour = contourLayers.Contains(c.Layer, StringComparer.OrdinalIgnoreCase);
                    bool isIsland = islandLayers.Contains(c.Layer, StringComparer.OrdinalIgnoreCase);
                    if (!isBreak && !isContour && !isIsland) continue;
                    var vs = CadUtil.CurveVertices(c, o.ArcStep);
                    if (vs.Count < 2) continue;
                    var line = new SurfaceBreakline { Layer = c.Layer, Color = LayerColor(tr, db, c.Layer), Closed = c.Closed };
                    // Una polilínea 2D con elevación 0 no tiene cota propia: los vértices toman la de los puntos
                    bool flat2d = (c is Polyline pl2 && Math.Abs(pl2.Elevation) < 1e-12) || (c is Polyline2d p2 && Math.Abs(p2.Elevation) < 1e-12);
                    foreach (var v in vs) line.Points.Add(new XYZ(v.X, v.Y, isContour || isIsland || flat2d ? double.NaN : v.Z));
                    if (isContour) bo.Contours.Add(line);
                    else if (isIsland) bo.Islands.Add(line);
                    else bo.Breaklines.Add(line);
                }
            }
            return SurfaceBuilder.Build(xyz, bo, progress);
        }

        static short LayerColor(Transaction tr, Database db, string name)
        {
            try
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                if (!lt.Has(name)) return 7;
                var l = (LayerTableRecord)tr.GetObject(lt[name], OpenMode.ForRead);
                short ci = l.Color.ColorIndex;
                return ci > 0 && ci < 256 ? ci : (short)7;
            }
            catch (System.Exception) { return 7; }
        }

        public static int Draw(Transaction tr, Database db, ISurface s, SurfaceDrawOptions o)
        {
            string layer = CadUtil.CleanSymbolName(o.Layer);
            CadUtil.EnsureLayer(tr, db, layer, 8);
            if (o.CleanLayer) CadUtil.EraseOnLayer(tr, db, layer);
            var ms = CadUtil.ModelSpace(tr, db);
            int n = 0;
            if (o.Mode == DibujoSuperficie.Nada) return 0;
            // lo dibujado de una superficie queda marcado: es lo que quita «Borrar superficie» (spec 046, RF-22)
            CadUtil.EnsureRegApp(tr, db);
            var mark = SurfaceMarks.Of(s);

            if (s is Tin tin)
            {
                switch (o.Mode)
                {
                    case DibujoSuperficie.Triangulos:
                        for (int t = 0; t < tin.T.Length; t += 3)
                        {
                            var a = V(tin, tin.T[t]); var b = V(tin, tin.T[t + 1]); var c = V(tin, tin.T[t + 2]);
                            SurfaceMarks.Add(tr, ms, new Face(a, b, c, c, true, true, true, true) { Layer = layer }, mark);
                            n++;
                        }
                        break;
                    case DibujoSuperficie.Lineas:
                        var done = new HashSet<long>();
                        long nv = tin.VertexCount;
                        for (int t = 0; t < tin.T.Length; t += 3)
                            for (int e = 0; e < 3; e++)
                            {
                                int i = tin.T[t + e], j = tin.T[t + (e + 1) % 3];
                                if (!done.Add(Math.Min(i, j) * nv + Math.Max(i, j))) continue;
                                SurfaceMarks.Tag(CadUtil.AddLine(tr, ms, layer, V(tin, i), V(tin, j)), mark);
                                n++;
                            }
                        break;
                    case DibujoSuperficie.Contorno:
                        foreach (var e in tin.BoundaryEdges())
                        {
                            SurfaceMarks.Tag(CadUtil.AddLine(tr, ms, layer, V(tin, e[0]), V(tin, e[1])), mark);
                            n++;
                        }
                        break;
                }
                return n;
            }

            if (s is GridDem g0)
            {
                var g = g0.Subsample(Math.Max(1, o.GridStep));
                if (o.Mode == DibujoSuperficie.Contorno)
                {
                    var b = g.Bounds;
                    var pl = CadUtil.AddPolyline(tr, ms, layer, new[]
                    {
                        new Point2d(b.MinX, b.MinY), new Point2d(b.MaxX, b.MinY), new Point2d(b.MaxX, b.MaxY), new Point2d(b.MinX, b.MaxY)
                    }, true);
                    SurfaceMarks.Tag(pl, mark);
                    return 1;
                }
                bool anyNaN = g.Data.Any(float.IsNaN);
                if (!anyNaN && g.Cols <= 32767 && g.Rows <= 32767)
                {
                    // Malla poligonal: mucho más ligera que caras 3D
                    var pts = new Point3dCollection();
                    for (int r = g.Rows - 1; r >= 0; r--)
                        for (int c = 0; c < g.Cols; c++)
                            pts.Add(new Point3d(g.CellX(c), g.CellY(r), g.Get(c, r)));
                    var mesh = new PolygonMesh(PolyMeshType.SimpleMesh, g.Rows, g.Cols, pts, false, false) { Layer = layer };
                    SurfaceMarks.Add(tr, ms, mesh, mark);
                    return 1;
                }
                for (int r = 0; r < g.Rows - 1; r++)
                    for (int c = 0; c < g.Cols - 1; c++)
                    {
                        float z1 = g.Get(c, r), z2 = g.Get(c + 1, r), z3 = g.Get(c + 1, r + 1), z4 = g.Get(c, r + 1);
                        if (float.IsNaN(z1) || float.IsNaN(z2) || float.IsNaN(z3) || float.IsNaN(z4)) continue;
                        SurfaceMarks.Add(tr, ms, new Face(
                            new Point3d(g.CellX(c), g.CellY(r), z1), new Point3d(g.CellX(c + 1), g.CellY(r), z2),
                            new Point3d(g.CellX(c + 1), g.CellY(r + 1), z3), new Point3d(g.CellX(c), g.CellY(r + 1), z4),
                            true, true, true, true) { Layer = layer }, mark);
                        n++;
                    }
            }
            return n;
        }

        public static long EstimateFaces(ISurface s, SurfaceDrawOptions o)
        {
            if (s is Tin t) return o.Mode == DibujoSuperficie.Lineas ? t.TriangleCount * 3 / 2 : t.TriangleCount;
            if (s is GridDem g)
            {
                long step = Math.Max(1, o.GridStep);
                return (g.Cols / step) * (g.Rows / step);
            }
            return 0;
        }

        static Point3d V(Tin t, int i) => new Point3d(t.X[i], t.Y[i], t.Z[i]);
    }

    /// <summary>Malla con topología (roturas, capas) de la última superficie creada o cargada para guardarla como .SUP sin perder las roturas.</summary>
    public static class SurfaceMeshCache
    {
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Tin, TriMesh> Meshes = new System.Runtime.CompilerServices.ConditionalWeakTable<Tin, TriMesh>();

        public static void Set(Tin tin, TriMesh mesh)
        {
            Meshes.Remove(tin);
            Meshes.Add(tin, mesh);
        }

        /// <summary>La malla de esa superficie: la guardada si la hay y, si no, una nueva a partir de los triángulos (lanza SurfaceException si no es una malla plana válida).</summary>
        public static TriMesh Get(Tin tin)
        {
            TriMesh m;
            if (Meshes.TryGetValue(tin, out m)) return m;
            // Una superficie cargada de un .SUP conserva en el fichero sus aristas de rotura y capas: se leen de nuevo con la topología
            if (!string.IsNullOrEmpty(tin.SourcePath) && string.Equals(System.IO.Path.GetExtension(tin.SourcePath), ".sup", StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(tin.SourcePath))
            {
                try
                {
                    var sm = SupFile.ReadMesh(tin.SourcePath);
                    if (sm.Mesh.VertexCount == tin.VertexCount && sm.Mesh.TriangleCount == tin.TriangleCount) return sm.Mesh;
                }
                catch (SurfaceException) { }
            }
            m = TriMesh.FromTin(tin);
            var errs = m.Validate(true, true);
            if (errs.Count > 0) throw new SurfaceException("La superficie no es una malla plana válida: " + errs[0]);
            return m;
        }
    }

    public static class ContourService
    {
        public static int Draw(Transaction tr, Database db, ISurface s, ContourOptions o, out int masters)
        {
            masters = 0;
            if (o.Interval <= 0) throw new ArgumentException("La equidistancia debe ser mayor que cero.");
            string ln = CadUtil.CleanSymbolName(o.LayerNormal), lm = CadUtil.CleanSymbolName(o.LayerMaster);
            CadUtil.EnsureLayer(tr, db, ln, o.ColorNormal);
            CadUtil.EnsureLayer(tr, db, lm, o.ColorMaster);
            if (o.CleanLayers)
            {
                CadUtil.EraseOnLayer(tr, db, ln, e => e is Curve);
                CadUtil.EraseOnLayer(tr, db, lm, e => e is Curve);
            }
            var ms = CadUtil.ModelSpace(tr, db);
            double zmin = o.AutoRange ? s.MinZ : o.MinZ, zmax = o.AutoRange ? s.MaxZ : o.MaxZ;
            int n = 0;
            for (double z = Math.Ceiling(zmin / o.Interval - 1e-9) * o.Interval; z <= zmax + 1e-9; z += o.Interval)
            {
                double level = Math.Round(z, 6);
                bool master = o.MasterInterval > 0 && Math.Abs(level / o.MasterInterval - Math.Round(level / o.MasterInterval)) < 1e-6;
                foreach (var line in SpecialContour.Lines(s, level))
                {
                    if (o.MinLength > 0 && Length(line.Pts, line.Closed) < o.MinLength) continue;
                    var ent = CreateCurve(line, level, o.Entity);
                    ent.Layer = master ? lm : ln;
                    CadUtil.Add(tr, ms, ent);
                    n++;
                    if (master) masters++;
                }
            }
            return n;
        }

        /// <summary>La entidad de una curva de nivel, sin añadirla al dibujo: polilínea con elevación o polilínea 3D.</summary>
        public static Entity CreateCurve(CurveLine line, double level, EntidadCurva kind)
        {
            if (kind == EntidadCurva.Polilinea3D)
                return new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(line.Pts.Select(CadUtil.P).ToArray()), line.Closed);
            var pl = new Polyline(line.Count);
            for (int i = 0; i < line.Count; i++) pl.AddVertexAt(i, new Point2d(line.Pts[i].X, line.Pts[i].Y), 0, 0, 0);
            pl.Closed = line.Closed;
            pl.Elevation = level;
            return pl;
        }

        static double Length(List<XYZ> l, bool closed)
        {
            double s = 0;
            for (int i = 1; i < l.Count; i++) s += Math.Sqrt(Math.Pow(l[i].X - l[i - 1].X, 2) + Math.Pow(l[i].Y - l[i - 1].Y, 2));
            if (closed && l.Count > 1) s += Math.Sqrt(Math.Pow(l[0].X - l[l.Count - 1].X, 2) + Math.Pow(l[0].Y - l[l.Count - 1].Y, 2));
            return s;
        }
    }

    /// <summary>Etiquetado de curvas de nivel.</summary>
    public sealed class ContourLabeler
    {
        public const string Kind = "ETIQUETA_CURVA";

        readonly Transaction _tr;
        readonly Database _db;
        readonly LabelOptions _o;
        readonly ISurface _surf;
        readonly BlockTableRecord _ms;
        readonly ObjectId _style;
        readonly string _layer;
        public int Count;
        public int BrokenCurves;

        /// <summary>Factor del fondo de MText (1 = justo; AutoCAD admite de 1 a 5) para un margen en múltiplos de la altura.</summary>
        public static double MaskFactor(double gap) => Math.Max(1, Math.Min(5, 1 + 2 * Math.Max(0, gap)));

        /// <summary>Si una etiqueta pisa otro texto se desplaza a lo largo de la curva (si no, se omite).</summary>
        public bool ShiftOnOverlap = true;
        /// <summary>Desplazamiento máximo (m) al evitar un solape; 0 = automático.</summary>
        public double ShiftLimit = 0;
        /// <summary>Etiquetas desplazadas u omitidas para no tapar cotas u otros textos.</summary>
        public int Shifted, Skipped;

        /// <summary>Desplazar a lo largo de la curva las etiquetas que tapan otros textos (modo automático).</summary>
        public bool AvoidOverlap;
        BoxIndex _obstacles;

        public ContourLabeler(Transaction tr, Database db, LabelOptions o, ISurface surface)
        {
            _tr = tr; _db = db; _o = o; _surf = surface;
            _layer = CadUtil.CleanSymbolName(o.Layer);
            CadUtil.EnsureLayer(tr, db, _layer, 7);
            CadUtil.EnsureRegApp(tr, db);
            _style = CadUtil.EnsureTextStyle(tr, db, o.TextStyle);
            _ms = CadUtil.ModelSpace(tr, db);
        }

        public bool Accepts(double z)
        {
            if (_o.OnlyMultiplesOf <= 0) return true;
            double r = z / _o.OnlyMultiplesOf;
            return Math.Abs(r - Math.Round(r)) < 1e-6;
        }

        public string Text(double z) => CadUtil.F(z, _o.Decimals, _o.DecimalComma);

        double _charWidth = double.NaN;
        double CharWidth => double.IsNaN(_charWidth) ? (_charWidth = CadUtil.CharWidthFactor(_tr, _db, _style)) : _charWidth;

        double HalfWidth(string text) => text.Length * CharWidth * _o.TextHeight / 2 + _o.GapFactor * _o.TextHeight;

        /// <summary>Distancias de etiquetado automático a lo largo de la curva.</summary>
        public List<double> AutoDistances(Curve c)
        {
            var res = new List<double>();
            double len = c.GetDistanceAtParameter(c.EndParam);
            if (len < Math.Max(_o.MinCurveLength, 1e-6)) return res;
            double hw = HalfWidth(Text(CadUtil.CurveZ(c, c.StartPoint)));
            if (_o.AutoPosition == PosicionAutomatica.Extremos && !c.Closed)
            {
                double d = hw * 1.5;
                if (len > 4 * d) { res.Add(d); res.Add(len - d); }
                else res.Add(len / 2);
                return res;
            }
            double interval = _o.AutoInterval > 0 ? _o.AutoInterval : len;
            int n = Math.Max(1, (int)Math.Round(len / interval));
            for (int k = 0; k < n; k++) res.Add((k + 0.5) * len / n);
            return res;
        }

        sealed class Lbl { public double D; public Point3d P; }

        /// <summary>Etiqueta una curva en las distancias indicadas (y la parte si así se configura).</summary>
        public void LabelAt(ObjectId curveId, IList<double> dists)
        {
            var c = (Curve)_tr.GetObject(curveId, OpenMode.ForRead);
            double len = c.GetDistanceAtParameter(c.EndParam);
            var done = new List<Lbl>();
            foreach (double d0 in dists.OrderBy(v => v))
            {
                double d = Math.Max(0, Math.Min(len, d0));
                var p = c.GetPointAtDist(d);
                double z = CadUtil.CurveZ(c, p);
                if (!Accepts(z)) continue;
                if (AvoidOverlap && !FreeSpot(c, len, ref d, ref p, Text(z))) { Skipped++; continue; }
                double param = c.GetParameterAtDistance(d);
                var der = c.GetFirstDerivative(param);
                double ang = Math.Atan2(der.Y, der.X);
                while (ang > Math.PI / 2 + 1e-9) ang -= Math.PI;
                while (ang <= -Math.PI / 2 + 1e-9) ang += Math.PI;
                if (_o.Uphill && _surf != null)
                {
                    double off = _o.TextHeight * 2;
                    double nx = -Math.Sin(ang), ny = Math.Cos(ang);
                    if (_surf.TryGetZ(p.X + nx * off, p.Y + ny * off, out double zu) &&
                        _surf.TryGetZ(p.X - nx * off, p.Y - ny * off, out double zd) && zu < zd)
                        ang += Math.PI;
                }
                string text = Text(z);
                var mt = new MText
                {
                    Location = p,
                    Contents = text,
                    TextHeight = _o.TextHeight,
                    Rotation = ang,
                    Attachment = AttachmentPoint.MiddleCenter,
                    Layer = _layer,
                    TextStyleId = _style,
                };
                CadUtil.Add(_tr, _ms, mt);
                if (_o.Mask)
                {
                    mt.BackgroundFill = true;
                    mt.UseBackgroundColor = true;
                    mt.BackgroundScaleFactor = MaskFactor(_o.MaskGap);
                }
                CadUtil.SetXData(mt, Kind, new TypedValue((int)DxfCode.ExtendedDataReal, z));
                if (_obstacles != null) _obstacles.Add(LabelBox(c, d, text));
                done.Add(new Lbl { D = d, P = p });
                Count++;
            }
            if (_o.BreakCurve && done.Count > 0) Break(c, done, len);
        }

        /// <summary>Rectángulo de la etiqueta centrada en la distancia d de la curva.</summary>
        OBox LabelBox(Curve c, double d, string text)
        {
            var p = c.GetPointAtDist(d);
            var der = c.GetFirstDerivative(c.GetParameterAtDistance(d));
            // Con algo de aire alrededor: etiquetas pegadas unas a otras no se leen
            double hw = text.Length * CharWidth * _o.TextHeight / 2 + 0.8 * _o.TextHeight, hh = _o.TextHeight * 1.5; // más aire a lo alto: en frentes verticales se abren en diagonal
            return new OBox(p.X, p.Y, hw, hh, Math.Atan2(der.Y, der.X));
        }

        /// <summary>
        /// Si la etiqueta tapa una cota u otro texto, busca a lo largo de la curva (alternando adelante y atrás)
        /// la posición libre más próxima. Devuelve false si no la hay.
        /// </summary>
        bool FreeSpot(Curve c, double len, ref double d, ref Point3d p, string text)
        {
            if (_obstacles == null)
            {
                var ext = _db.Extmax.X > _db.Extmin.X ? new[] { _db.Extmin.X, _db.Extmin.Y, _db.Extmax.X, _db.Extmax.Y } : new[] { -1e9, -1e9, 1e9, 1e9 };
                _obstacles = SpotService.TextObstacles(_tr, _db, ext[0], ext[1], ext[2], ext[3], Math.Max(5, 8 * _o.TextHeight));
            }
            double hw = HalfWidth(text), step = Math.Max(hw, _o.TextHeight);
            double maxShift = !ShiftOnOverlap ? 0 : ShiftLimit > 0 ? ShiftLimit : Math.Max(4 * step, (_o.AutoInterval > 0 ? _o.AutoInterval : len) / 3);
            // Junto al extremo de un tramo de curva: se mete hacia dentro en vez de perder la etiqueta
            if (len >= 2 * hw) d = Math.Max(hw, Math.Min(len - hw, d));
            for (int k = 0; k * step <= maxShift; k++)
                foreach (int sign in k == 0 ? new[] { 1 } : new[] { 1, -1 })
                {
                    double dd = d + sign * k * step;
                    if (dd < hw || dd > len - hw) continue;
                    if (_obstacles.Hits(LabelBox(c, dd, text))) continue;
                    if (k > 0) { Shifted++; d = dd; p = c.GetPointAtDist(dd); }
                    return true;
                }
            return false;
        }

        void Break(Curve c, List<Lbl> labels, double len)
        {
            var dparams = new List<double>();
            double hw = HalfWidth(Text(CadUtil.CurveZ(c, labels[0].P)));
            double sp = c.StartParam, ep = c.EndParam;
            foreach (var l in labels)
            {
                foreach (double d in new[] { l.D - hw, l.D + hw })
                {
                    if (d <= 1e-6 || d >= len - 1e-6) continue;
                    double prm = c.GetParameterAtDistance(d);
                    if (prm > sp + 1e-9 && prm < ep - 1e-9) dparams.Add(prm);
                }
            }
            GeomUtil.SortUnique(dparams, 1e-9);
            if (dparams.Count == 0) return;
            DBObjectCollection pieces;
            try { pieces = c.GetSplitCurves(new DoubleCollection(dparams.ToArray())); }
            catch { return; }
            int kept = 0;
            foreach (DBObject o in pieces)
            {
                var pc = (Curve)o;
                double pl = pc.GetDistanceAtParameter(pc.EndParam);
                var mid = pc.GetPointAtDist(pl / 2);
                bool isGap = pl <= 2 * hw * 1.05 + 1e-6 &&
                             labels.Any(l => Math.Sqrt(Math.Pow(l.P.X - mid.X, 2) + Math.Pow(l.P.Y - mid.Y, 2)) < hw * 1.2);
                if (isGap) { pc.Dispose(); continue; }
                CadUtil.Add(_tr, _ms, pc);
                kept++;
            }
            if (kept > 0)
            {
                c.UpgradeOpen();
                c.Erase();
                BrokenCurves++;
            }
        }

        /// <summary>Curvas candidatas de las capas configuradas.</summary>
        public static List<ObjectId> CurvesOnLayers(Transaction tr, Database db, IEnumerable<string> layers)
        {
            var set = new HashSet<string>(layers, StringComparer.OrdinalIgnoreCase);
            var res = new List<ObjectId>();
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            var rxCurve = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));
            foreach (ObjectId id in ms)
            {
                if (!id.ObjectClass.IsDerivedFrom(rxCurve)) continue;
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (set.Count == 0 || set.Contains(e.Layer)) res.Add(id);
            }
            return res;
        }

        sealed class Cand { public double D; public XYZ P; public int Prio; }

        /// <summary>Etiquetas puestas sobre ejes de caminos en el último etiquetado alineado.</summary>
        public int OnRoads;
        /// <summary>Etiquetas no puestas por repetir la misma cota cerca.</summary>
        public int Repeated;
        /// <summary>Distancia mínima entre dos etiquetas de la misma cota (m); 0 = 25 m.</summary>
        public double SameValueDistance;
        /// <summary>Separación mínima entre etiquetas a lo largo de un camino (m).</summary>
        public double RoadGap = 12;

        /// <summary>
        /// Modo alineado rápido: calcula en el núcleo los cruces de todos los recorridos (ejes de caminos primero,
        /// después líneas de máxima pendiente) con las curvas y etiqueta cada curva una sola vez con todas sus
        /// posiciones (así, al partir la curva, las demás columnas no la pierden).
        /// </summary>
        public void LabelAligned(IList<ObjectId> curves, IList<IList<XYZ>> roads, IList<IList<XYZ>> flows)
        {
            var ids = new List<ObjectId>();
            var verts = new List<IList<XYZ>>();
            foreach (var id in curves)
            {
                if (id.IsErased) continue;
                var c = (Curve)_tr.GetObject(id, OpenMode.ForRead);
                List<XYZ> v;
                try
                {
                    if (!Accepts(CadUtil.CurveZ(c, c.StartPoint))) continue;
                    v = CadUtil.CurveVertices(c, 2);
                }
                catch { continue; }
                if (v.Count < 2) continue;
                ids.Add(id);
                verts.Add(v);
            }
            var index = new CrossingIndex(verts, 25);
            var per = new Dictionary<int, List<Cand>>();
            void Collect(IList<IList<XYZ>> paths, int prio)
            {
                if (paths == null) return;
                foreach (var path in paths)
                {
                    double lastAlong = double.NegativeInfinity;
                    foreach (var x in index.Cross(path))
                    {
                        if (prio == 0)
                        {
                            // Camino que va casi a lo largo de las curvas: sólo se etiquetan los cruces claros (> 35°)
                            // y como mucho una etiqueta cada RoadGap metros a lo largo del camino
                            if (x.Sin < 0.57 || x.AlongPath - lastAlong < RoadGap) continue;
                            lastAlong = x.AlongPath;
                        }
                        if (!per.TryGetValue(x.Curve, out var l)) per[x.Curve] = l = new List<Cand>();
                        l.Add(new Cand { D = x.AlongCurve, P = new XYZ(x.X, x.Y, 0), Prio = prio });
                    }
                }
            }
            Collect(roads, 0);
            Collect(flows, 1);
            // La misma cota no se repite cerca (dos columnas próximas, un camino que corre junto a la curva, cunetas...)
            double sameMin = SameValueDistance > 0 ? SameValueDistance : 25;
            var placedByValue = new Dictionary<long, List<XYZ>>();
            // Primero las curvas con etiquetas en caminos (tienen prioridad)
            foreach (var kv in per.OrderBy(q => q.Value.Min(c => c.Prio)))
            {
                var id = ids[kv.Key];
                var c = (Curve)_tr.GetObject(id, OpenMode.ForRead);
                double z = CadUtil.CurveZ(c, c.StartPoint);
                double sep = 3 * HalfWidth(Text(z));
                var accepted = new List<double>();
                int roadsHere = 0;
                foreach (var cand in kv.Value.OrderBy(q => q.Prio).ThenBy(q => q.D))
                {
                    double d = cand.D;
                    try
                    {
                        var on = c.GetClosestPointTo(new Point3d(cand.P.X, cand.P.Y, z), Vector3d.ZAxis, false);
                        d = c.GetDistAtPoint(on);
                    }
                    catch { }
                    // Dos recorridos que cortan la curva muy cerca (camino y columna): una sola etiqueta
                    if (accepted.Any(a => Math.Abs(a - d) < sep)) continue;
                    long vk = (long)Math.Round(z * 100);
                    if (!placedByValue.TryGetValue(vk, out var same)) placedByValue[vk] = same = new List<XYZ>();
                    if (same.Any(q => (q.X - cand.P.X) * (q.X - cand.P.X) + (q.Y - cand.P.Y) * (q.Y - cand.P.Y) < sameMin * sameMin)) { Repeated++; continue; }
                    same.Add(cand.P);
                    accepted.Add(d);
                    if (cand.Prio == 0) roadsHere++;
                }
                int before = Count;
                LabelAt(id, accepted);
                OnRoads += Math.Min(roadsHere, Count - before);
            }
        }

        /// <summary>Bordes de caminos: curvas de las capas dadas (y bordes de viales de ITCP) dentro de la zona.</summary>
        public static List<IList<XYZ>> EdgesOnLayers(Transaction tr, Database db, IEnumerable<string> layers, Bounds2 area)
        {
            var set = new HashSet<string>(layers, StringComparer.OrdinalIgnoreCase);
            var res = new List<IList<XYZ>>();
            var rx = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                if (!id.ObjectClass.IsDerivedFrom(rx)) continue;
                var c = (Curve)tr.GetObject(id, OpenMode.ForRead);
                if (!set.Contains(c.Layer) && CadUtil.XKind(c) != TrackService.KindEdge) continue;
                try
                {
                    var e = c.GeometricExtents;
                    if (e.MaxPoint.X < area.MinX || e.MinPoint.X > area.MaxX || e.MaxPoint.Y < area.MinY || e.MinPoint.Y > area.MaxY) continue;
                    res.Add(CadUtil.CurveVertices(c, 1));
                }
                catch { }
            }
            return res;
        }

        /// <summary>Extensión conjunta de las curvas.</summary>
        public static Bounds2 CurvesExtent(Transaction tr, IEnumerable<ObjectId> curves)
        {
            var b = Bounds2.Empty;
            foreach (var id in curves)
            {
                if (id.IsErased) continue;
                try
                {
                    var e = ((Entity)tr.GetObject(id, OpenMode.ForRead)).GeometricExtents;
                    b.Add(e.MinPoint.X, e.MinPoint.Y); b.Add(e.MaxPoint.X, e.MaxPoint.Y);
                }
                catch { }
            }
            return b;
        }

        /// <summary>
        /// Líneas de dirección automáticas para el modo alineado: paralelas, separadas <paramref name="spacing"/> m,
        /// cubriendo la extensión de las curvas. Dirección: la dada (grados) o, con 0, perpendicular a la dirección
        /// dominante de las curvas (media de las direcciones de sus tramos con ángulo doble, que no depende del sentido).
        /// </summary>
        public static List<Point3d[]> AlignedLines(Transaction tr, IEnumerable<ObjectId> curves, double spacing, double angleDeg)
        {
            double sc = 0, ss = 0, minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var id in curves)
            {
                if (id.IsErased) continue;
                var c = (Curve)tr.GetObject(id, OpenMode.ForRead);
                List<XYZ> v;
                try { v = CadUtil.CurveVertices(c, 5); } catch { continue; }
                for (int i = 0; i < v.Count; i++)
                {
                    minX = Math.Min(minX, v[i].X); maxX = Math.Max(maxX, v[i].X); minY = Math.Min(minY, v[i].Y); maxY = Math.Max(maxY, v[i].Y);
                    if (i == 0) continue;
                    double dx = v[i].X - v[i - 1].X, dy = v[i].Y - v[i - 1].Y, l = Math.Sqrt(dx * dx + dy * dy);
                    if (l < 1e-9) continue;
                    double a2 = 2 * Math.Atan2(dy, dx);
                    sc += l * Math.Cos(a2); ss += l * Math.Sin(a2);
                }
            }
            var res = new List<Point3d[]>();
            if (minX > maxX || spacing <= 0) return res;
            double ang = Math.Abs(angleDeg) > 1e-9 ? angleDeg * Math.PI / 180 : Math.Atan2(ss, sc) / 2 + Math.PI / 2;
            double ux = Math.Cos(ang), uy = Math.Sin(ang), nx = -uy, ny = ux;
            // Extensión en el sistema (u, n)
            double umin = double.MaxValue, umax = double.MinValue, nmin = double.MaxValue, nmax = double.MinValue;
            foreach (var p in new[] { new[] { minX, minY }, new[] { maxX, minY }, new[] { maxX, maxY }, new[] { minX, maxY } })
            {
                double u = p[0] * ux + p[1] * uy, n = p[0] * nx + p[1] * ny;
                umin = Math.Min(umin, u); umax = Math.Max(umax, u); nmin = Math.Min(nmin, n); nmax = Math.Max(nmax, n);
            }
            for (double n = nmin + spacing / 2; n <= nmax; n += spacing)
                res.Add(new[] { new Point3d(ux * umin + nx * n, uy * umin + ny * n, 0), new Point3d(ux * umax + nx * n, uy * umax + ny * n, 0) });
            return res;
        }

        /// <summary>Etiqueta las curvas que cortan el segmento p1-p2 (en planta).</summary>
        public void LabelAlongLine(IEnumerable<ObjectId> curves, Point3d p1, Point3d p2)
            => LabelAlongPath(curves, new List<XYZ> { new XYZ(p1.X, p1.Y, 0), new XYZ(p2.X, p2.Y, 0) });

        // Extensión de cada curva (se calcula una vez: con muchas líneas de dirección es lo que más cuesta)
        readonly Dictionary<ObjectId, Extents3d?> _ext = new Dictionary<ObjectId, Extents3d?>();

        Extents3d? Ext(ObjectId id, Curve c)
        {
            if (_ext.TryGetValue(id, out var e)) return e;
            try { e = c.GeometricExtents; } catch { e = null; }
            _ext[id] = e;
            return e;
        }

        /// <summary>Etiqueta las curvas que cortan el recorrido dado (recta o línea de máxima pendiente), en planta.</summary>
        public void LabelAlongPath(IEnumerable<ObjectId> curves, IList<XYZ> path)
        {
            if (path == null || path.Count < 2) return;
            using (var line = new Polyline(path.Count))
            {
                for (int i = 0; i < path.Count; i++) line.AddVertexAt(i, new Point2d(path[i].X, path[i].Y), 0, 0, 0);
                var plane = new Plane(Point3d.Origin, Vector3d.ZAxis);
                double minx = path.Min(p => p.X), maxx = path.Max(p => p.X), miny = path.Min(p => p.Y), maxy = path.Max(p => p.Y);
                foreach (var id in curves)
                {
                    if (id.IsErased) continue;
                    var c = (Curve)_tr.GetObject(id, OpenMode.ForRead);
                    var ext = Ext(id, c);
                    if (ext == null) continue;
                    var ev = ext.Value;
                    if (ev.MaxPoint.X < minx || ev.MinPoint.X > maxx || ev.MaxPoint.Y < miny || ev.MinPoint.Y > maxy) continue;
                    var pts = new Point3dCollection();
                    try { c.IntersectWith(line, Intersect.OnBothOperands, plane, pts, IntPtr.Zero, IntPtr.Zero); }
                    catch { continue; }
                    if (pts.Count == 0) continue;
                    var ds = new List<double>();
                    foreach (Point3d q in pts)
                    {
                        try
                        {
                            var on = c.GetClosestPointTo(new Point3d(q.X, q.Y, CadUtil.CurveZ(c, q)), Vector3d.ZAxis, false);
                            ds.Add(c.GetDistAtPoint(on));
                        }
                        catch { }
                    }
                    if (ds.Count > 0) LabelAt(id, ds);
                }
            }
        }

        /// <summary>Compatibilidad: borra en una capa (vacía = todas) lo creado con ITCP.</summary>
        public static int DeleteLabels(Transaction tr, Database db, string layer, bool foreign, bool labels, bool spots, out int spotCount)
            => DeleteLabels(tr, db, layer, null, labels, spots, foreign, out spotCount, out _);

        /// <summary>
        /// Borra etiquetas de curvas y/o cotas situadas entre <paramref name="only"/> (null = todo el espacio modelo),
        /// en la capa dada (vacía = todas). Las creadas con ITCP se reconocen por sus datos extendidos. Con
        /// <paramref name="foreign"/>, los textos numéricos de otros programas se clasifican por su posición:
        /// sobre una curva de nivel de su misma cota = etiqueta; si no = cota. Las cotas se borran con su marcador.
        /// </summary>
        public static int DeleteLabels(Transaction tr, Database db, string layer, ICollection<ObjectId> only, bool labels, bool spots, bool foreign,
            out int spotCount, out int foreignCount)
        {
            var found = FindTexts(tr, db, layer, only, labels, spots, foreign);
            foreach (var e in found.Entities)
            {
                e.UpgradeOpen();
                e.Erase();
            }
            SpotService.DeleteMarkers(tr, db, found.Spots);
            spotCount = found.Spots.Count;
            foreignCount = found.Foreign.Count;
            return found.Entities.Count;
        }

        /// <summary>Lo que borraría «DeleteLabels»: las etiquetas y cotas encontradas.</summary>
        public sealed class FoundTexts
        {
            public List<Entity> Entities = new List<Entity>();
            /// <summary>Puntos de las cotas encontradas, para borrar sus marcadores.</summary>
            public List<SpotService.SpotRef> Spots = new List<SpotService.SpotRef>();
            /// <summary>Cuáles de los textos son de otros programas.</summary>
            public HashSet<ObjectId> Foreign = new HashSet<ObjectId>();
        }

        /// <summary>Busca las etiquetas y cotas sin borrar nada (para contarlas antes de preguntar).</summary>
        public static FoundTexts FindTexts(Transaction tr, Database db, string layer, ICollection<ObjectId> only, bool labels, bool spots, bool foreign)
        {
            var res = new FoundTexts();
            CurveIndex curves = null;
            foreach (var t in Texts(tr, db, only))
            {
                if (!string.IsNullOrEmpty(layer) && !t.Ent.Layer.Equals(layer, StringComparison.OrdinalIgnoreCase)) continue;
                string kind = CadUtil.XKind(t.Ent);
                bool isLabel = kind == Kind, isSpot = kind == SpotService.Kind;
                if (!isLabel && !isSpot)
                {
                    if (!foreign || kind != null || !t.IsNumber) continue;
                    if (curves == null) curves = new CurveIndex(tr, db);
                    isLabel = curves.IsOnContour(t.X, t.Y, t.Value, t.Height);
                    isSpot = !isLabel;
                    if (isLabel ? labels : spots) res.Foreign.Add(t.Ent.ObjectId);
                }
                if (!(isLabel ? labels : spots)) continue;
                if (isSpot)
                    // Cota propia (MText de versiones anteriores o texto de una línea): su punto acotado; texto ajeno: su posición
                    res.Spots.Add(kind == SpotService.Kind ? SpotService.RefOf(t.Ent) : new SpotService.SpotRef { At = new Point3d(t.X, t.Y, 0), Tolerance = t.Height, Layer = t.Ent.Layer });
                res.Entities.Add(t.Ent);
            }
            return res;
        }

        /// <summary>Textos numéricos no creados con ITCP entre los designados (para preguntar si se incluyen).</summary>
        public static int CountForeignNumbers(Transaction tr, Database db, ICollection<ObjectId> only)
            => Texts(tr, db, only).Count(t => CadUtil.XKind(t.Ent) == null && t.IsNumber);

        /// <summary>Texto con sus datos calculados sólo cuando se piden (calcular el tamaño de un MText es lento).</summary>
        sealed class TextInfo
        {
            public Entity Ent;
            bool _loaded;
            double _x, _y, _h, _v;
            bool _num;

            void Load()
            {
                if (_loaded) return;
                _loaded = true;
                string text;
                if (Ent is MText m) { var c = SpotService.Box(m); _x = c.Cx; _y = c.Cy; _h = m.TextHeight; text = m.Text; }
                else { var d = (DBText)Ent; _x = d.Position.X; _y = d.Position.Y; _h = d.Height; text = d.TextString; }
                _num = double.TryParse((text ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _v);
            }

            public double X { get { Load(); return _x; } }
            public double Y { get { Load(); return _y; } }
            public double Height { get { Load(); return _h; } }
            public double Value { get { Load(); return _v; } }
            public bool IsNumber { get { Load(); return _num; } }
        }

        static IEnumerable<TextInfo> Texts(Transaction tr, Database db, ICollection<ObjectId> only)
        {
            IEnumerable<ObjectId> ids = only;
            if (ids == null)
            {
                var all = new List<ObjectId>();
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead)) all.Add(id);
                ids = all;
            }
            var rxM = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(MText));
            var rxT = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(DBText));
            foreach (var id in ids)
            {
                if (id.IsErased) continue;
                bool isM = id.ObjectClass.IsDerivedFrom(rxM);
                if (!isM && !id.ObjectClass.IsDerivedFrom(rxT)) continue;
                yield return new TextInfo { Ent = (Entity)tr.GetObject(id, OpenMode.ForRead) };
            }
        }

        /// <summary>Curvas del dibujo por celdas, para saber si un texto está sobre una curva de nivel de su cota.</summary>
        sealed class CurveIndex
        {
            const double Cell = 50;
            readonly Dictionary<long, List<Curve>> _cells = new Dictionary<long, List<Curve>>();

            public CurveIndex(Transaction tr, Database db)
            {
                var rx = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    if (!id.ObjectClass.IsDerivedFrom(rx)) continue;
                    var c = (Curve)tr.GetObject(id, OpenMode.ForRead);
                    if (c is Line || c is Circle || c is Arc) continue;
                    Extents3d ext;
                    try { ext = c.GeometricExtents; } catch { continue; }
                    for (long i = (long)Math.Floor(ext.MinPoint.X / Cell); i <= (long)Math.Floor(ext.MaxPoint.X / Cell); i++)
                        for (long j = (long)Math.Floor(ext.MinPoint.Y / Cell); j <= (long)Math.Floor(ext.MaxPoint.Y / Cell); j++)
                        {
                            long k = (i << 32) ^ (uint)j;
                            if (!_cells.TryGetValue(k, out var l)) _cells[k] = l = new List<Curve>();
                            l.Add(c);
                        }
                }
            }

            static double Elevation(Curve c) => c is Polyline p ? p.Elevation : c is Polyline2d p2 ? p2.Elevation : c.StartPoint.Z;

            public bool IsOnContour(double x, double y, double value, double h)
            {
                long k = ((long)Math.Floor(x / Cell) << 32) ^ (uint)(long)Math.Floor(y / Cell);
                if (!_cells.TryGetValue(k, out var l)) return false;
                foreach (var c in l)
                {
                    if (Math.Abs(Elevation(c) - value) > 0.51 && !(c is Polyline3d)) continue;
                    try
                    {
                        var q = c.GetClosestPointTo(new Point3d(x, y, Elevation(c)), Vector3d.ZAxis, false);
                        if (Math.Abs(q.X - x) < h && Math.Abs(q.Y - y) < h && (Math.Abs(q.Z - value) <= 0.51 || Math.Abs(Elevation(c) - value) <= 0.51)) return true;
                    }
                    catch { }
                }
                return false;
            }
        }
    }

    /// <summary>Situar cotas de terreno (puntos acotados).</summary>
    public static class SpotService
    {
        public const string Kind = "COTA_SITUADA";
        public const string KindMarker = "COTA_MARCADOR";

        /// <summary>Punto acotado de una cota borrada y tolerancia para encontrar su marcador.</summary>
        public sealed class SpotRef
        {
            public Point3d At;
            public double Tolerance;
            public string Layer;
        }

        /// <summary>
        /// Punto acotado de un texto de cota: el guardado en sus datos extendidos o, en cotas de versiones
        /// anteriores, la posición del texto menos el desplazamiento de las opciones actuales.
        /// </summary>
        public static SpotRef RefOf(Entity text)
        {
            var x = CadUtil.GetXData(text);
            if (x != null && x.Length >= 4 && x[3].Value is Point3d pt)
                return new SpotRef { At = pt, Tolerance = 1e-3, Layer = text.Layer };
            var o = AppSettings.Current.Spots;
            Point3d p; double h, a;
            if (text is MText mt) { p = mt.Location; h = mt.TextHeight; a = mt.Rotation; }
            else { var t = (DBText)text; p = t.Position; h = t.Height; a = t.Rotation; }
            double ox = o.OffsetX * h, oy = o.OffsetY * h;
            var at = new Point3d(p.X - (ox * Math.Cos(a) - oy * Math.Sin(a)), p.Y - (ox * Math.Sin(a) + oy * Math.Cos(a)), p.Z);
            return new SpotRef { At = at, Tolerance = Math.Max(h, o.MarkerSize), Layer = text.Layer };
        }

        /// <summary>
        /// Borra los marcadores (cruz, punto, círculo) de las cotas dadas: los marcados como tales en sus datos
        /// extendidos y, en dibujos anteriores, las líneas, puntos y círculos pequeños de la misma capa centrados en la cota.
        /// </summary>
        public static int DeleteMarkers(Transaction tr, Database db, List<SpotRef> spots)
        {
            if (spots.Count == 0) return 0;
            var layers = new HashSet<string>(spots.Select(r => r.Layer), StringComparer.OrdinalIgnoreCase);
            // Índice de las cotas por celdas de 10 m (miles de cotas contra miles de marcadores)
            const double cell = 10;
            var grid = new Dictionary<long, List<SpotRef>>();
            foreach (var r in spots)
            {
                long key = ((long)Math.Floor(r.At.X / cell) << 32) ^ (uint)(int)Math.Floor(r.At.Y / cell);
                if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<SpotRef>();
                l.Add(r);
            }
            IEnumerable<SpotRef> NearSpots(Point3d c)
            {
                int ci = (int)Math.Floor(c.X / cell), cj = (int)Math.Floor(c.Y / cell);
                for (int a = -1; a <= 1; a++)
                    for (int b = -1; b <= 1; b++)
                        if (grid.TryGetValue(((long)(ci + a) << 32) ^ (uint)(cj + b), out var l))
                            foreach (var r in l) yield return r;
            }
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            int n = 0;
            foreach (ObjectId id in ms)
            {
                var cls = id.ObjectClass.DxfName;
                if (cls != "LINE" && cls != "POINT" && cls != "CIRCLE") continue;
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (!layers.Contains(e.Layer)) continue;
                var x = CadUtil.GetXData(e);
                bool tagged = x != null && x.Length >= 3 && (x[1].Value as string) == KindMarker && x[2].Value is Point3d;
                Point3d c; double size;
                if (tagged) { c = (Point3d)x[2].Value; size = 0; }
                else if (x != null) continue; // entidad de otra función de ITCP
                else if (e is Line l) { c = l.StartPoint + (l.EndPoint - l.StartPoint) / 2; size = l.Length; }
                else if (e is Circle ci) { c = ci.Center; size = 2 * ci.Radius; }
                else if (e is DBPoint p) { c = p.Position; size = 0; }
                else continue;
                foreach (var r in NearSpots(c))
                {
                    if (!r.Layer.Equals(e.Layer, StringComparison.OrdinalIgnoreCase)) continue;
                    double d = Math.Sqrt((c.X - r.At.X) * (c.X - r.At.X) + (c.Y - r.At.Y) * (c.Y - r.At.Y));
                    // Sin marca: sólo objetos pequeños (del tamaño de un marcador) centrados en la cota
                    bool hit = tagged ? d < Math.Max(1e-3, r.Tolerance) : size <= 3 * r.Tolerance && d < Math.Max(0.05, r.Tolerance * 0.5);
                    if (!hit) continue;
                    e.UpgradeOpen();
                    e.Erase();
                    n++;
                    break;
                }
            }
            return n;
        }

        public static void Place(Transaction tr, Database db, Point3d p, double z, SpotOptions o)
        {
            string layer = CadUtil.CleanSymbolName(o.Layer);
            CadUtil.EnsureLayer(tr, db, layer, 7);
            CadUtil.EnsureRegApp(tr, db);
            var style = CadUtil.EnsureTextStyle(tr, db, o.TextStyle);
            var ms = CadUtil.ModelSpace(tr, db);
            var at = new Point3d(p.X, p.Y, z);
            double s = o.MarkerSize / 2;
            var marks = new List<Entity>();
            switch (o.Marker)
            {
                case Marcador.Cruz:
                    marks.Add(CadUtil.AddLine(tr, ms, layer, new Point3d(at.X - s, at.Y, z), new Point3d(at.X + s, at.Y, z)));
                    marks.Add(CadUtil.AddLine(tr, ms, layer, new Point3d(at.X, at.Y - s, z), new Point3d(at.X, at.Y + s, z)));
                    break;
                case Marcador.Punto:
                    var pt = new DBPoint(at) { Layer = layer };
                    CadUtil.Add(tr, ms, pt);
                    marks.Add(pt);
                    break;
                case Marcador.Circulo:
                    var ci = new Circle(at, Vector3d.ZAxis, s) { Layer = layer };
                    CadUtil.Add(tr, ms, ci);
                    marks.Add(ci);
                    break;
            }
            // El marcador lleva el punto acotado para borrarlo junto con su cota
            foreach (var m in marks) CadUtil.SetXData(m, KindMarker, new TypedValue((int)DxfCode.ExtendedDataXCoordinate, at));
            double ang = o.Angle * Math.PI / 180;
            double ox = o.OffsetX * o.TextHeight, oy = o.OffsetY * o.TextHeight;
            var tp = new Point3d(at.X + ox * Math.Cos(ang) - oy * Math.Sin(ang), at.Y + ox * Math.Sin(ang) + oy * Math.Cos(ang), z);
            // Texto de una línea: SELECTSIMILAR lo separa de las etiquetas de curvas (MText)
            // aunque compartan capa y estilo (spec 067). Alineado a la izquierda en la línea base, sin máscara.
            var t = new DBText
            {
                Position = tp,
                TextString = CadUtil.F(z, o.Decimals, o.DecimalComma),
                Height = o.TextHeight,
                Rotation = ang,
                Layer = layer,
                TextStyleId = style
            };
            CadUtil.Add(tr, ms, t);
            CadUtil.SetXData(t, Kind, new TypedValue((int)DxfCode.ExtendedDataReal, z),
                new TypedValue((int)DxfCode.ExtendedDataXCoordinate, at));
        }

        /// <summary>Resumen de los ajustes de la última colocación (cotas movidas u omitidas), para el mensaje del comando.</summary>
        public static string LastAdjust = "";

        /// <summary>
        /// Rectángulos de los textos (MText y textos) del espacio modelo dentro de la ventana dada: etiquetas de curvas,
        /// cotas, rótulos... para no colocar encima otras cotas o etiquetas.
        /// </summary>
        public static BoxIndex TextObstacles(Transaction tr, Database db, double minX, double minY, double maxX, double maxY, double cell)
        {
            var idx = new BoxIndex(cell);
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            var rxM = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(MText));
            var rxT = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(DBText));
            foreach (ObjectId id in ms)
            {
                bool isM = id.ObjectClass.IsDerivedFrom(rxM);
                if (!isM && !id.ObjectClass.IsDerivedFrom(rxT)) continue;
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                OBox b;
                try { b = isM ? Box((MText)e) : Box((DBText)e); }
                catch { continue; }
                if (b.Cx + b.Radius < minX || b.Cx - b.Radius > maxX || b.Cy + b.Radius < minY || b.Cy - b.Radius > maxY) continue;
                idx.Add(b);
            }
            return idx;
        }

        /// <summary>Rectángulo girado de un MText según su punto de inserción (justificación), ancho y alto reales.</summary>
        public static OBox Box(MText m)
        {
            double w, h;
            // Etiquetas y cotas propias (una línea de cifras): tamaño por el número de caracteres, sin maquetar
            string kind = CadUtil.XKind(m);
            if ((kind == ContourLabeler.Kind || kind == Kind) && m.Contents.IndexOf("\\P", StringComparison.Ordinal) < 0)
            {
                w = m.Contents.Length * 0.7 * m.TextHeight;
                h = m.TextHeight * 1.15;
            }
            else { w = m.ActualWidth; h = m.ActualHeight; }
            if (w <= 0 || h <= 0) { w = Math.Max(1, m.Contents.Length) * 0.62 * m.TextHeight; h = m.TextHeight; }
            string a = m.Attachment.ToString();
            double fx = a.EndsWith("Left") ? 0 : a.EndsWith("Right") ? 1 : 0.5;
            double fy = a.StartsWith("Top") ? 1 : a.StartsWith("Middle") ? 0.5 : 0;
            double dx = (0.5 - fx) * w, dy = (0.5 - fy) * h, c = Math.Cos(m.Rotation), s = Math.Sin(m.Rotation);
            if (m.BackgroundFill) { w += (m.BackgroundScaleFactor - 1) * m.TextHeight; h += (m.BackgroundScaleFactor - 1) * m.TextHeight; }
            return new OBox(m.Location.X + dx * c - dy * s, m.Location.Y + dx * s + dy * c, w / 2, h / 2, m.Rotation);
        }

        /// <summary>Rectángulo de un texto: sus extensiones giradas al ángulo del texto.</summary>
        public static OBox Box(DBText t)
        {
            var ext = t.GeometricExtents;
            double cx = (ext.MinPoint.X + ext.MaxPoint.X) / 2, cy = (ext.MinPoint.Y + ext.MaxPoint.Y) / 2;
            double w = Math.Max(t.TextString.Length * 0.62 * t.Height * t.WidthFactor, 0.1), h = t.Height;
            return new OBox(cx, cy, w / 2, h / 2, t.Rotation);
        }

        /// <summary>Colocador de cotas con las opciones del diálogo y los textos existentes en la zona como obstáculos.</summary>
        static SpotLayout Layout(Transaction tr, Database db, SpotOptions o, double minX, double minY, double maxX, double maxY)
        {
            double m = 5 * o.TextHeight + o.AdjustRadius;
            var lay = new SpotLayout
            {
                TextHeight = o.TextHeight, OffsetX = o.OffsetX, OffsetY = o.OffsetY, AngleRad = o.Angle * Math.PI / 180,
                MarkerSize = o.Marker == Marcador.Ninguno ? 0 : o.MarkerSize, Decimals = o.Decimals,
                AvoidExact = o.AvoidExact, AvoidOverlap = o.AvoidOverlap, SearchRadius = Math.Max(0, o.AdjustRadius),
                CharWidth = CadUtil.CharWidthFactor(tr, db, CadUtil.EnsureTextStyle(tr, db, o.TextStyle)),
                MaskGap = 0 // las cotas no llevan máscara (spec 067): queda el margen mínimo de 0,15 × altura
            };
            if (o.AvoidOverlap) lay.Obstacles = TextObstacles(tr, db, minX - m, minY - m, maxX + m, maxY + m, Math.Max(5, 8 * o.TextHeight));
            return lay;
        }

        static void Report(SpotLayout lay)
        {
            var parts = new List<string>();
            if (lay.Moved > 0) parts.Add(lay.Moved + " movidas para no quedar en cota exacta ni pisar textos");
            if (lay.Skipped > 0) parts.Add(lay.Skipped + " omitidas por no haber sitio libre de textos");
            if (lay.ExactKept > 0) parts.Add(lay.ExactKept + " exactas por ser el terreno plano a esa cota");
            LastAdjust = parts.Count > 0 ? " (" + string.Join("; ", parts) + ")" : "";
        }

        /// <summary>Posición de las cotas ya situadas con ITCOTAS en una capa.</summary>
        public static List<XYZ> Existing(Transaction tr, Database db, string layer)
        {
            var res = new List<XYZ>();
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            // Cotas en texto de una línea y en MText (versiones anteriores a la spec 067)
            var rxM = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(MText));
            var rxT = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(DBText));
            foreach (ObjectId id in ms)
            {
                bool isM = id.ObjectClass.IsDerivedFrom(rxM);
                if (!isM && !id.ObjectClass.IsDerivedFrom(rxT)) continue;
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (!e.Layer.Equals(layer, StringComparison.OrdinalIgnoreCase)) continue;
                var x = CadUtil.GetXData(e);
                if (x == null || x.Length < 2 || (x[1].Value as string) != Kind) continue;
                // Versiones anteriores no guardaban el punto: se usa la posición del texto
                var p = x.Length >= 4 && x[3].Value is Point3d pt ? pt : isM ? ((MText)e).Location : ((DBText)e).Position;
                res.Add(new XYZ(p.X, p.Y, p.Z));
            }
            return res;
        }

        /// <summary>
        /// Cotas automáticas en las zonas de menor pendiente (dentro de <paramref name="zone"/>, o en toda la superficie si es null).
        /// </summary>
        public static int PlaceAuto(Transaction tr, Database db, ISurface s, IList<XYZ> zone, SpotOptions o, out int existing)
        {
            var ex = o.AutoAvoidExisting ? Existing(tr, db, CadUtil.CleanSymbolName(o.Layer)) : new List<XYZ>();
            existing = ex.Count;
            var spots = SpotPlanner.Find(s, zone, new FlatSpotOptions
            {
                MaxSlopePercent = o.AutoMaxSlope,
                Spacing = o.AutoSpacing,
                FlatRadius = o.AutoFlatRadius,
                MaxCount = o.AutoMaxCount,
                IncludeRoads = o.AutoRoads,
                RoadMaxSlopePercent = o.AutoRoadMaxSlope,
                RoadWidth = o.AutoRoadWidth,
                RoadContrastPercent = o.AutoRoadContrast,
                RoadSpacing = o.AutoRoadSpacing
            }, ex);
            var b = zone != null && zone.Count >= 3 ? Bounds2.Of(zone) : s.Bounds;
            var lay = Layout(tr, db, o, b.MinX, b.MinY, b.MaxX, b.MaxY);
            int placed = 0, roads = 0;
            // Al mover una cota no puede acercarse a otra más que la separación mínima
            var near = new List<XYZ>(ex);
            foreach (var p in spots)
            {
                double x = p.X, y = p.Y;
                double sp = p.OnRoad && o.AutoRoadSpacing > 0 ? o.AutoRoadSpacing : o.AutoSpacing, sp2 = sp * sp;
                bool Allowed(double cx, double cy)
                {
                    if (zone != null && zone.Count >= 3 && !SpotPlanner.PointInPolygon(zone, cx, cy)) return false;
                    foreach (var q in near) if ((q.X - cx) * (q.X - cx) + (q.Y - cy) * (q.Y - cy) < sp2) return false;
                    return true;
                }
                if (!lay.TryPlace(s, ref x, ref y, out double z, Allowed)) continue;
                Place(tr, db, new Point3d(x, y, 0), z, o);
                near.Add(new XYZ(x, y, z));
                placed++;
                if (p.OnRoad) roads++;
            }
            Report(lay);
            LastRoadCount = roads;
            return placed;
        }

        /// <summary>Cotas en pistas de la última llamada a <see cref="PlaceAuto"/>.</summary>
        public static int LastRoadCount;

        /// <summary>Cotas a lo largo de ejes de pistas o caminos dibujados (polilíneas, líneas, arcos...).</summary>
        public static int PlaceAlong(Transaction tr, Database db, ISurface s, IEnumerable<ObjectId> curves, double interval, SpotOptions o)
        {
            var lines = new List<IList<XYZ>>();
            foreach (var id in curves)
                if (tr.GetObject(id, OpenMode.ForRead) is Curve c) lines.Add(CadUtil.CurveVertices(c, 1.0));
            var ex = o.AutoAvoidExisting ? Existing(tr, db, CadUtil.CleanSymbolName(o.Layer)) : new List<XYZ>();
            // Distancia mínima a otras cotas: media separación (evita duplicados en cruces y con las existentes)
            var spots = SpotPlanner.AlongLines(s, lines, interval, interval / 2, ex);
            if (spots.Count == 0) { LastAdjust = ""; return 0; }
            var lay = Layout(tr, db, o, spots.Min(p => p.X), spots.Min(p => p.Y), spots.Max(p => p.X), spots.Max(p => p.Y));
            // Sobre la pista: el ajuste no se aleja más de un par de metros del eje
            lay.SearchRadius = Math.Min(lay.SearchRadius, 2);
            int placed = 0;
            foreach (var p in spots)
            {
                double x = p.X, y = p.Y;
                if (!lay.TryPlace(s, ref x, ref y, out double z)) continue;
                Place(tr, db, new Point3d(x, y, 0), z, o);
                placed++;
            }
            Report(lay);
            return placed;
        }

        /// <summary>Cotas en una rejilla regular dentro de una ventana.</summary>
        public static int PlaceGrid(Transaction tr, Database db, ISurface s, Point3d a, Point3d b, SpotOptions o)
        {
            double sp = o.GridSpacing > 0 ? o.GridSpacing : 25;
            double x0 = Math.Ceiling(Math.Min(a.X, b.X) / sp) * sp, x1 = Math.Max(a.X, b.X);
            double y0 = Math.Ceiling(Math.Min(a.Y, b.Y) / sp) * sp, y1 = Math.Max(a.Y, b.Y);
            var lay = Layout(tr, db, o, x0, y0, x1, y1);
            var rnd = new Random(7);
            int n = 0;
            for (double gx = x0; gx <= x1; gx += sp)
                for (double gy = y0; gy <= y1; gy += sp)
                {
                    double x = gx, y = gy;
                    if (o.GridJitter > 0)
                    {
                        double r = o.GridJitter * Math.Sqrt(rnd.NextDouble()), ang = rnd.NextDouble() * 2 * Math.PI;
                        x += r * Math.Cos(ang); y += r * Math.Sin(ang);
                    }
                    if (!s.TryGetZ(x, y, out _)) continue;
                    if (!lay.TryPlace(s, ref x, ref y, out double z)) continue;
                    Place(tr, db, new Point3d(x, y, 0), z, o);
                    n++;
                }
            Report(lay);
            return n;
        }
    }
}
