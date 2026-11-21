using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Una cara de un mapa: tres o cuatro vértices y su color (<c>R + 256·G + 65536·B</c>).</summary>
    public sealed class MapFace
    {
        public double[] X, Y, Z;
        public int Color;
    }

    /// <summary>
    /// Mapas del terreno en el CAD (spec 023, RF-12 a RF-16): dibuja en una sola transacción (un paso de deshacer) las caras 3D de cada mapa con su leyenda,
    /// inserta las imágenes y dibuja las flechas, los contornos de zonas y la línea de visibilidad. Todo el cálculo está en <c>IMTerra.Core</c>.
    /// </summary>
    public static class TerrainMapService
    {
        public const string ArrowBlock = "ITCP_FLECHA";

        // ------------------------------------------------------------------ entradas

        /// <summary>La malla de la superficie: una malla se usa tal cual; una triangulación se rasteriza con <paramref name="pixel"/> m (y se avisa si hay que agrandar el píxel).</summary>
        public static GridDem NeedGrid(ISurface s, double pixel, out double used)
        {
            used = pixel;
            if (s is GridDem g) { used = Math.Abs(g.Dx); return g; }
            if (s is Tin t)
            {
                var r = TinRaster.Build(t, pixel, TinRaster.DefaultMaxPixels, out used);
                if (used > pixel + 1e-12) CadUtil.Msg("Aviso: el ráster saldría de más de " + TinRaster.DefaultMaxPixels + " píxeles; se usa un píxel de " + used.ToString("0.###", CultureInfo.InvariantCulture) + " m.");
                CadUtil.Msg("La triangulación se convierte en una malla de " + r.Cols + " × " + r.Rows + " nodos de " + used.ToString("0.###", CultureInfo.InvariantCulture) + " m.");
                return r;
            }
            throw new InvalidOperationException("Este tipo de superficie no se puede convertir en malla.");
        }

        public static Palette LoadPalette(string file)
        {
            if (string.IsNullOrWhiteSpace(file)) return null;
            if (!File.Exists(file)) throw new InvalidOperationException("No existe el fichero de paleta " + file + ".");
            return PaletteIO.ReadPlm(file);
        }

        /// <summary>Ruta de una imagen de resultado: junto al dibujo (o en la carpeta temporal si no está guardado), con el nombre de la superficie y un sufijo; sin pisar ficheros anteriores.</summary>
        public static string OutputPath(Database db, ISurface s, string suffix)
        {
            string dir = null;
            try { if (!string.IsNullOrEmpty(db.Filename) && File.Exists(db.Filename)) dir = Path.GetDirectoryName(db.Filename); } catch { }
            if (string.IsNullOrEmpty(dir)) { dir = Path.Combine(Path.GetTempPath(), "IMTerra"); Directory.CreateDirectory(dir); }
            string baseName = !string.IsNullOrEmpty(s.SourcePath) ? Path.GetFileNameWithoutExtension(s.SourcePath) : (string.IsNullOrWhiteSpace(s.Name) ? "mapa" : CadUtil.CleanSymbolName(s.Name));
            string path = Path.Combine(dir, baseName + "_" + suffix + ".tif");
            for (int i = 2; File.Exists(path); i++) path = Path.Combine(dir, baseName + "_" + suffix + "_" + i + ".tif");
            return path;
        }

        static Autodesk.AutoCAD.Colors.Color Rgb(int c)
        {
            return Autodesk.AutoCAD.Colors.Color.FromRgb((byte)(c & 255), (byte)((c >> 8) & 255), (byte)((c >> 16) & 255));
        }

        public static int AciToColor(int aci)
        {
            var c = CadUtil.AciColor((short)Math.Max(1, Math.Min(255, aci)));
            return Palette.Rgb(c.R, c.G, c.B);
        }

        // ------------------------------------------------------------------ caras 3D y leyenda

        /// <summary>Dibuja las caras 3D en la capa del mapa (una transacción); con <paramref name="legendAt"/> añade la leyenda de la paleta.</summary>
        public static int DrawFaces(Database db, IList<MapFace> faces, MapOptionsBase o, Palette legend, string legendTitle, Point3d? legendAt)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                string layer = CadUtil.CleanSymbolName(o.Layer);
                CadUtil.EnsureLayer(tr, db, layer, 7);
                if (o.CleanLayer) CadUtil.EraseOnLayer(tr, db, layer);
                double k = o.ZExaggeration > 0 ? o.ZExaggeration : 1;
                foreach (var f in faces)
                {
                    var p = new Point3d[4];
                    for (int i = 0; i < 4; i++)
                    {
                        int j = Math.Min(i, f.X.Length - 1);
                        p[i] = new Point3d(f.X[j], f.Y[j], f.Z[j] * k);
                    }
                    var face = new Face(p[0], p[1], p[2], p[3], true, true, true, true) { Layer = layer, Color = Rgb(f.Color) };
                    CadUtil.Add(tr, ms, face);
                    n++;
                }
                if (legendAt.HasValue && legend != null && o.DrawLegend) DrawLegend(tr, db, ms, legendAt.Value, legend, legendTitle, layer, o.LegendHeight);
                if (o.IsolateLayer) Isolate(tr, db, layer);
                tr.Commit();
            }
            return n;
        }

        /// <summary>Apaga el resto de capas (menos la actual) para ver solo el mapa.</summary>
        static void Isolate(Transaction tr, Database db, string keep)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            foreach (ObjectId id in lt)
            {
                var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (string.Equals(l.Name, keep, StringComparison.OrdinalIgnoreCase) || id == db.Clayer || l.IsOff) continue;
                l.UpgradeOpen();
                l.IsOff = true;
            }
        }

        /// <summary>Leyenda: título y una fila por intervalo (cuadrado de color y rango o leyenda del intervalo).</summary>
        static void DrawLegend(Transaction tr, Database db, BlockTableRecord ms, Point3d at, Palette pal, string title, string layer, double height)
        {
            var style = CadUtil.EnsureTextStyle(tr, db, "Standard");
            double h = Math.Max(0.001, height / 10.0), x0 = at.X, y0 = at.Y;
            CadUtil.AddText(tr, db, ms, layer, style, title, new Point3d(x0, y0, 0), h, 0);
            int m = Math.Min(pal.Count, 60);
            for (int i = 0; i < m; i++)
            {
                var iv = pal.Intervals[i];
                double y = y0 - (1.6 + 1.5 * i) * h;
                var sq = new Face(new Point3d(x0, y, 0), new Point3d(x0, y + h, 0), new Point3d(x0 + h, y + h, 0), new Point3d(x0 + h, y, 0), true, true, true, true) { Layer = layer, Color = Rgb(iv.Color < 0 ? 0 : iv.Color) };
                CadUtil.Add(tr, ms, sq);
                string label = !string.IsNullOrWhiteSpace(iv.Label) ? iv.Label.Trim() : iv.Min.ToString("0.###", CultureInfo.InvariantCulture) + " - " + iv.Max.ToString("0.###", CultureInfo.InvariantCulture);
                CadUtil.AddText(tr, db, ms, layer, style, label, new Point3d(x0 + 2 * h, y, 0), h, 0);
            }
        }

        // ------------------------------------------------------------------ imagen

        /// <summary>Inserta una imagen georreferenciada (ya escrita en disco) en la capa del mapa.</summary>
        public static void InsertImage(Database db, string path, WorldFile world, int width, int height, string layer, bool clean, double transparency)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                layer = CadUtil.CleanSymbolName(layer);
                CadUtil.EnsureLayer(tr, db, layer, 7);
                if (clean) CadUtil.EraseOnLayer(tr, db, layer);
                world.ToImageFrame(width, height, out XYZ o, out XYZ u, out XYZ v);
                var opts = new ImageOptions { LayerFromFile = false, Layer = layer, SendToBack = false };
                var img = ImageService.Insert(tr, db, path, CadUtil.P(o), new Vector3d(u.X, u.Y, u.Z), new Vector3d(v.X, v.Y, v.Z), opts);
                if (transparency > 0) img.Fade = (byte)Math.Round(Math.Min(90, transparency));
                tr.Commit();
            }
        }

        // ------------------------------------------------------------------ flechas

        static ObjectId EnsureArrowBlock(Transaction tr, Database db)
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (bt.Has(ArrowBlock)) return bt[ArrowBlock];
            bt.UpgradeOpen();
            var btr = new BlockTableRecord { Name = ArrowBlock, Origin = Point3d.Origin };
            var id = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);
            // flecha de tamaño unidad que apunta hacia +Y (giro 0): el giro de el programa de referencia es el ángulo del descenso menos 90°
            Action<Point3d, Point3d> line = (a, b) => { var l = new Line(a, b) { Layer = "0", ColorIndex = 0 }; btr.AppendEntity(l); tr.AddNewlyCreatedDBObject(l, true); };
            line(new Point3d(0, 0, 0), new Point3d(0, 1, 0));
            line(new Point3d(0, 1, 0), new Point3d(-0.18, 0.72, 0));
            line(new Point3d(0, 1, 0), new Point3d(0.18, 0.72, 0));
            return id;
        }

        /// <summary>Una inserción del bloque <c>ITCP_FLECHA</c> y, si se pide, su rótulo, por flecha. Devuelve el número de flechas.</summary>
        public static int DrawArrows(Database db, IList<SlopeArrow> arrows, MapArrowOptions o)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                string layer = CadUtil.CleanSymbolName(o.Layer);
                CadUtil.EnsureLayer(tr, db, layer, 7);
                if (o.CleanLayer) CadUtil.EraseOnLayer(tr, db, layer);
                var blk = EnsureArrowBlock(tr, db);
                var style = CadUtil.EnsureTextStyle(tr, db, "Standard");
                foreach (var a in arrows)
                {
                    var br = new BlockReference(new Point3d(a.X, a.Y, 0), blk)
                    {
                        Layer = layer, Rotation = a.Rotation, ScaleFactors = new Scale3d(a.Scale, a.Scale, a.Scale)
                    };
                    CadUtil.Add(tr, ms, br);
                    if (o.ShowText) CadUtil.AddText(tr, db, ms, layer, style, a.Text, new Point3d(a.TextX, a.TextY, a.TextZ), o.TextHeight, 0);
                    n++;
                }
                tr.Commit();
            }
            return n;
        }

        // ------------------------------------------------------------------ zonas

        /// <summary>Contornos de zonas: una polilínea cerrada por contorno, en una capa por clase con el rango en el nombre.</summary>
        public static int DrawZones(Database db, IList<MapZone> zones, Func<int, PaletteInterval> intervalOf, string baseLayer, bool clean)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var z in zones)
                {
                    var iv = intervalOf(z.Class);
                    string label = !string.IsNullOrWhiteSpace(iv.Label) ? iv.Label.Trim() : iv.Min.ToString("0.###", CultureInfo.InvariantCulture) + " - " + iv.Max.ToString("0.###", CultureInfo.InvariantCulture);
                    string layer = CadUtil.CleanSymbolName(baseLayer + "-" + label);
                    var aci = CadUtil.EnsureLayer(tr, db, layer, 7);
                    if (clean && seen.Add(layer)) CadUtil.EraseOnLayer(tr, db, layer);
                    foreach (var loop in z.Loops)
                    {
                        var pts = loop.Select(p => new Point2d(p.X, p.Y)).ToList();
                        var pl = CadUtil.AddPolyline(tr, ms, layer, pts, true);
                        pl.Color = Rgb(iv.Color < 0 ? 0 : iv.Color);
                        n++;
                    }
                }
                tr.Commit();
            }
            return n;
        }

        // ------------------------------------------------------------------ línea de visibilidad

        /// <summary>Una polilínea 3D por tramo, con el color de visible o de no visible. Devuelve el número de tramos.</summary>
        public static int DrawSightLine(Database db, IList<SightRun> runs, MapSightLineOptions o)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                string layer = CadUtil.CleanSymbolName(o.Layer);
                CadUtil.EnsureLayer(tr, db, layer, 7);
                if (o.CleanLayer) CadUtil.EraseOnLayer(tr, db, layer);
                foreach (var r in runs)
                {
                    if (r.Points.Count < 2) continue;
                    var pl = new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(r.Points.Select(CadUtil.P).ToArray()), false)
                    {
                        Layer = layer, ColorIndex = (short)(r.Visible ? o.VisibleColor : o.HiddenColor)
                    };
                    CadUtil.Add(tr, ms, pl);
                    n++;
                }
                tr.Commit();
            }
            return n;
        }

        // ------------------------------------------------------------------ constructores de caras desde el núcleo

        /// <summary>Caras de las celdas de un mapa de alturas (cuatro vértices con las cotas de los nodos; vértice 1 = suroeste).</summary>
        public static List<MapFace> HeightFaces(GridDem g, HeightCells hc, Palette pal)
        {
            var l = new List<MapFace>(hc.Cols * hc.Rows - hc.Incomplete);
            for (int r = 0; r < hc.Rows; r++)
                for (int c = 0; c < hc.Cols; c++)
                {
                    int k = hc.Class[r * hc.Cols + c];
                    if (k == -2) continue;
                    int color = k >= 0 ? pal.Intervals[k].Color : -1;
                    if (color < 0) continue;       // sin color: no se dibuja
                    float nw = g.Data[r * g.Cols + c], ne = g.Data[r * g.Cols + c + 1], se = g.Data[(r + 1) * g.Cols + c + 1], sw = g.Data[(r + 1) * g.Cols + c];
                    double xw = g.CellX(c), xe = g.CellX(c + 1), yn = g.CellY(r), ys = g.CellY(r + 1);
                    l.Add(new MapFace { X = new[] { xw, xe, xe, xw }, Y = new[] { ys, ys, yn, yn }, Z = new double[] { sw, se, ne, nw }, Color = color });
                }
            return l;
        }

        /// <summary>Caras de los triángulos con color (los sin color no se dibujan).</summary>
        public static List<MapFace> TriangleFaces(TerrainTriangles t, int[] colors)
        {
            var l = new List<MapFace>(t.Count);
            for (int i = 0; i < t.Count; i++)
            {
                if (colors[i] < 0) continue;
                l.Add(new MapFace { X = new[] { t.X[3 * i], t.X[3 * i + 1], t.X[3 * i + 2] }, Y = new[] { t.Y[3 * i], t.Y[3 * i + 1], t.Y[3 * i + 2] }, Z = new[] { t.Z[3 * i], t.Z[3 * i + 1], t.Z[3 * i + 2] }, Color = colors[i] });
            }
            return l;
        }
    }
}
