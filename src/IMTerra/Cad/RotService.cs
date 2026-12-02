using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Las líneas leídas del dibujo, con su entidad, y por qué se saltó el resto.</summary>
    public sealed class RotRead
    {
        public List<RotLine> Lines = new List<RotLine>();
        public List<ObjectId> Ids = new List<ObjectId>();
        public List<string> Skipped = new List<string>();
    }

    /// <summary>Servicios CAD de verificar e intercambiar líneas de rotura (spec 051).</summary>
    public static class RotService
    {
        /// <summary>Color de las capas de error (amarillo, como las de el programa de referencia).</summary>
        public const short ErrorColor = 2;

        // ------------------------------------------------------------------ leer

        static int ColorOf(Entity e)
        {
            var c = e.Color;
            int i = c.ColorMethod == ColorMethod.ByAci ? c.ColorIndex : 256;
            return i < 1 || i > 256 ? 256 : i;
        }

        /// <summary>
        /// Las líneas y polilíneas de espacio modelo de esas capas, en vértices universales. Las ajustadas con PEDIT y las de menos de dos vértices se saltan
        /// (con el motivo); las de capas bloqueadas se leen, porque aquí solo se miran.
        /// </summary>
        public static RotRead ReadLines(Transaction tr, Database db, IList<string> layers)
        {
            var wanted = new HashSet<string>(layers, StringComparer.OrdinalIgnoreCase);
            var res = new RotRead();
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null || !wanted.Contains(e.Layer)) continue;
                RotLine line = null;
                string why = null;
                if (e is Line ln)
                {
                    line = new RotLine { Layer = ln.Layer, Is3D = true };
                    line.Add(new XYZ(ln.StartPoint.X, ln.StartPoint.Y, ln.StartPoint.Z));
                    line.Add(new XYZ(ln.EndPoint.X, ln.EndPoint.Y, ln.EndPoint.Z));
                }
                else if (e is Polyline || e is Polyline2d || e is Polyline3d)
                {
                    var s = BreaklineService.Read(tr, id, out why, true);
                    if (s != null)
                    {
                        line = new RotLine { Layer = e.Layer, Closed = s.Closed, Is3D = s.Is3D };
                        for (int i = 0; i < s.Pts.Count; i++) line.Add(s.Pts[i], i < s.Bulges.Count ? s.Bulges[i] : 0);
                    }
                }
                else continue;
                if (line == null) { res.Skipped.Add(why); continue; }
                line.Color = ColorOf(e);
                res.Lines.Add(line);
                res.Ids.Add(id);
            }
            return res;
        }

        /// <summary>El color y el tipo de línea de esas capas, con el nombre tal como está en el dibujo.</summary>
        public static List<RotLayer> LayerInfos(Transaction tr, Database db, IEnumerable<string> names)
        {
            var res = new List<RotLayer>();
            var table = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            foreach (string name in names.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!table.Has(name)) continue;
                var layer = (LayerTableRecord)tr.GetObject(table[name], OpenMode.ForRead);
                int color = layer.Color.ColorMethod == ColorMethod.ByAci ? layer.Color.ColorIndex : 7;
                string type = "Continuous";
                try { type = ((LinetypeTableRecord)tr.GetObject(layer.LinetypeObjectId, OpenMode.ForRead)).Name; } catch { }
                res.Add(new RotLayer { Name = layer.Name, Color = color < 0 || color > 256 ? 7 : color, Linetype = type });
            }
            return res;
        }

        /// <summary>Las capas de roturas de la configuración que existen en el dibujo, separadas por comas: la propuesta cuando no se ha elegido ninguna.</summary>
        public static string DefaultLayers(Database db)
        {
            var s = AppSettings.Current.LineasRotura;
            var wanted = new List<string> { s.Lines.Layer, s.Parallel.Layer, s.Codes.Layer, Commands.BreaklineCommands.ContourLayer, Commands.BreaklineCommands.IslandLayer };
            var existing = new HashSet<string>(CadUtil.LayerNames(), StringComparer.OrdinalIgnoreCase);
            return string.Join(",", wanted.Where(n => !string.IsNullOrWhiteSpace(n) && existing.Contains(CadUtil.CleanSymbolName(n))).Select(CadUtil.CleanSymbolName).Distinct(StringComparer.OrdinalIgnoreCase));
        }

        // ------------------------------------------------------------------ marcas de error

        /// <summary>Pinta las marcas: un círculo por error en la capa de su clase (que se crea amarilla si falta). Los segmentos llevan su propio radio.</summary>
        public static int DrawMarks(Transaction tr, Database db, IEnumerable<RotMark> marks, double radius)
        {
            var ms = CadUtil.ModelSpace(tr, db);
            int n = 0;
            foreach (var m in marks)
            {
                string layer = RotMarks.LayerOf(m.Kind);
                CadUtil.EnsureLayer(tr, db, layer, ErrorColor);
                double r = m.Radius > 0 ? m.Radius : radius;
                CadUtil.Add(tr, ms, new Circle(new Point3d(m.X, m.Y, m.Z), Vector3d.ZAxis, r) { Layer = layer });
                n++;
            }
            return n;
        }

        /// <summary>Las marcas del dibujo: los círculos de las capas de error, con su clase y su orden de creación (el <i>handle</i>).</summary>
        public static List<RotMarkRef> ListMarks(Transaction tr, Database db)
        {
            var res = new List<RotMarkRef>();
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var c = tr.GetObject(id, OpenMode.ForRead) as Circle;
                RotErrorKind kind;
                if (c == null || !RotMarks.TryKind(c.Layer, out kind)) continue;
                res.Add(new RotMarkRef { Kind = kind, X = c.Center.X, Y = c.Center.Y, Z = c.Center.Z, Order = id.Handle.Value });
            }
            return res;
        }

        /// <summary>Borra los círculos de las capas de error (no las capas ni lo que haya más). Devuelve cuántos y cuántos se saltaron por capa bloqueada.</summary>
        public static int ClearMarks(Transaction tr, Database db, out int locked)
        {
            int n = 0;
            locked = 0;
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var c = tr.GetObject(id, OpenMode.ForRead) as Circle;
                RotErrorKind kind;
                if (c == null || !RotMarks.TryKind(c.Layer, out kind)) continue;
                if (ContourEditService.IsLocked(tr, c)) { locked++; continue; }
                c.UpgradeOpen();
                c.Erase();
                n++;
            }
            return n;
        }

        // ------------------------------------------------------------------ importar

        static Point3dCollection Collection(IEnumerable<XYZ> pts)
        {
            var res = new Point3dCollection();
            foreach (var p in pts) res.Add(new Point3d(p.X, p.Y, p.Z));
            return res;
        }

        static void SetColor(Entity e, int color)
        {
            e.Color = color >= 1 && color <= 255 ? Color.FromColorIndex(ColorMethod.ByAci, (short)color) : Color.FromColorIndex(ColorMethod.ByLayer, 256);
        }

        /// <summary>
        /// Dibuja una polilínea importada: 3D con las cotas (los arcos, divididos en tramos rectos) o 2D a cota 0 con sus arcos. Con color 256 queda
        /// «PorCapa». Devuelve si tenía arcos que se dividieron.
        /// </summary>
        public static bool AddImported(Transaction tr, Database db, RotLine line, string layer)
        {
            var ms = CadUtil.ModelSpace(tr, db);
            bool split = false;
            if (line.Is3D)
            {
                var pts = line.Pts;
                if (line.HasArcs) { pts = ThreePointArc.Flatten(line.Pts, line.Bulges, line.Closed, BreaklineService.ArcSag); split = true; }
                var e = new Polyline3d(Poly3dType.SimplePoly, Collection(pts), line.Closed) { Layer = layer };
                SetColor(e, line.Color);
                CadUtil.Add(tr, ms, e);
            }
            else
            {
                var pl = new Polyline();
                for (int i = 0; i < line.Pts.Count; i++) pl.AddVertexAt(i, new Point2d(line.Pts[i].X, line.Pts[i].Y), line.BulgeAt(i), 0, 0);
                pl.Closed = line.Closed;
                pl.Elevation = 0;
                pl.Layer = layer;
                SetColor(pl, line.Color);
                CadUtil.Add(tr, ms, pl);
            }
            return split;
        }

        /// <summary>Cuántas líneas y polilíneas hay en esas capas, y en qué capas.</summary>
        public static int CountOnLayers(Transaction tr, Database db, IEnumerable<string> layers, out List<string> layersWithLines)
        {
            var wanted = new HashSet<string>(layers, StringComparer.OrdinalIgnoreCase);
            var withLines = new List<string>();
            int n = 0;
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (!IsLine(e) || !wanted.Contains(e.Layer)) continue;
                n++;
                if (!withLines.Contains(e.Layer, StringComparer.OrdinalIgnoreCase)) withLines.Add(e.Layer);
            }
            layersWithLines = withLines;
            return n;
        }

        static bool IsLine(Entity e) { return e is Polyline || e is Polyline2d || e is Polyline3d || e is Line; }

        /// <summary>Borra las líneas y polilíneas de esas capas, menos las de capas bloqueadas, que se cuentan aparte.</summary>
        public static int EraseOnLayers(Transaction tr, Database db, IEnumerable<string> layers, out int locked)
        {
            var wanted = new HashSet<string>(layers, StringComparer.OrdinalIgnoreCase);
            int n = 0;
            locked = 0;
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (!IsLine(e) || !wanted.Contains(e.Layer)) continue;
                if (ContourEditService.IsLocked(tr, e)) { locked++; continue; }
                e.UpgradeOpen();
                e.Erase();
                n++;
            }
            return n;
        }
    }
}
