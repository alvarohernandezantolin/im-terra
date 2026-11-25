using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>
    /// Partir el dibujo por los bordes de las hojas y guardar cada hoja en un .dwg (spec 029a, RF-4 y RF-8). A diferencia de el programa de referencia (que solo parte líneas y
    /// polilíneas), aquí se parten también arcos y círculos (D-E); los textos, bloques y demás entidades van a la hoja de su centro.
    /// </summary>
    internal static class SheetSaver
    {
        static double Norm(double a)
        {
            a %= 2 * Math.PI;
            return a < 0 ? a + 2 * Math.PI : a;
        }

        /// <summary>Parte las entidades que cruzan algún borde de la matriz de hojas del esquema; devuelve cuántas se han partido y cuántos trozos han salido.</summary>
        public static int Split(Transaction tr, Database db, SheetGrid grid, out int pieces)
        {
            pieces = 0;
            int parted = 0;
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
            foreach (var it in SheetService.Items(tr, db, null).Where(i => i.Splittable).ToList())
            {
                var news = new List<Entity>();
                var orig = (Entity)tr.GetObject(it.Id, OpenMode.ForRead);
                switch (it.Kind)
                {
                    case SheetItem.Kinds.Poly:
                    {
                        var ps = SheetSplit.SplitPolyline(grid, it.Poly, it.Closed);
                        if (ps.Count <= 1) continue;
                        var ln = orig as Line;
                        foreach (var p in ps)
                        {
                            if (ln != null)
                            {
                                var c = (Line)ln.Clone();
                                double len = Math.Sqrt(Math.Pow(ln.EndPoint.X - ln.StartPoint.X, 2) + Math.Pow(ln.EndPoint.Y - ln.StartPoint.Y, 2));
                                Func<PolyVertex, double> z = v => len < 1e-12 ? ln.StartPoint.Z : ln.StartPoint.Z + (ln.EndPoint.Z - ln.StartPoint.Z) * Math.Sqrt(Math.Pow(v.X - ln.StartPoint.X, 2) + Math.Pow(v.Y - ln.StartPoint.Y, 2)) / len;
                                c.StartPoint = new Point3d(p.Vertices[0].X, p.Vertices[0].Y, z(p.Vertices[0]));
                                c.EndPoint = new Point3d(p.Vertices[1].X, p.Vertices[1].Y, z(p.Vertices[1]));
                                news.Add(c);
                            }
                            else
                            {
                                // polilínea nueva con las propiedades de la original (BricsCAD no deja quitar todos los vértices de un clon)
                                var src = (Polyline)orig;
                                var c = new Polyline();
                                c.SetPropertiesFrom(src);
                                for (int i = 0; i < p.Vertices.Count; i++) c.AddVertexAt(i, new Point2d(p.Vertices[i].X, p.Vertices[i].Y), p.Vertices[i].Bulge, 0, 0);
                                c.Closed = p.Closed;
                                c.Elevation = src.Elevation;
                                c.Normal = src.Normal;
                                c.Thickness = src.Thickness;
                                c.Plinegen = src.Plinegen;
                                if (src.ConstantWidth > 0) c.ConstantWidth = src.ConstantWidth;
                                news.Add(c);
                            }
                        }
                        break;
                    }
                    case SheetItem.Kinds.Arc:
                    {
                        var ps = SheetSplit.SplitArc(grid, it.CX, it.CY, it.R, it.A0, it.A1);
                        if (ps.Count <= 1) continue;
                        foreach (var p in ps)
                        {
                            var c = (Arc)orig.Clone();
                            c.StartAngle = Norm(p.A0);
                            c.EndAngle = Norm(p.A1);
                            news.Add(c);
                        }
                        break;
                    }
                    case SheetItem.Kinds.Circle:
                    {
                        var ps = SheetSplit.SplitCircle(grid, it.CX, it.CY, it.R);
                        if (ps.Count <= 1) continue;
                        var ci = (Circle)orig;
                        foreach (var p in ps)
                        {
                            var a = new Arc(ci.Center, p.R, Norm(p.A0), Norm(p.A1));
                            a.SetPropertiesFrom(ci);
                            a.Thickness = ci.Thickness;
                            news.Add(a);
                        }
                        break;
                    }
                    default: continue;
                }
                foreach (var e in news) CadUtil.Add(tr, ms, e);
                orig.UpgradeOpen();
                orig.Erase();
                parted++;
                pieces += news.Count;
            }
            return parted;
        }

        /// <summary>Índice de celda donde cae una entidad ya partida (la de su primer trozo; para las no partibles, la de su centro).</summary>
        static int CellOf(SheetGrid grid, SheetItem it)
        {
            switch (it.Kind)
            {
                case SheetItem.Kinds.Poly: { var ps = SheetSplit.SplitPolyline(grid, it.Poly, it.Closed); return ps.Count > 0 ? ps[0].Sheet : -1; }
                case SheetItem.Kinds.Arc: { var ps = SheetSplit.SplitArc(grid, it.CX, it.CY, it.R, it.A0, it.A1); return ps.Count > 0 ? ps[0].Sheet : -1; }
                case SheetItem.Kinds.Circle: { var ps = SheetSplit.SplitCircle(grid, it.CX, it.CY, it.R); return ps.Count > 0 ? ps[0].Sheet : -1; }
                default: return SheetSplit.SheetIndexAt(grid, it.X, it.Y);
            }
        }

        /// <summary>Parte el dibujo en los bordes de las hojas del esquema; devuelve el mensaje final.</summary>
        public static string SplitDrawing(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var recs = SheetService.Read(tr, db);
                if (recs.Count == 0) throw new InvalidOperationException("No hay hojas dibujadas.");
                Dictionary<int, int> present;
                var grid = SheetGrid.FromFrames(recs.Select(r => r.Sheet).ToList(), out present);
                int pieces;
                int n = Split(tr, db, grid, out pieces);
                tr.Commit();
                return n + " entidades partidas en " + pieces + " trozos.";
            }
        }

        /// <summary>
        /// Guarda cada hoja del esquema en un .dwg llamado «nombre elegido + texto de la hoja» (en la carpeta de <paramref name="basePath"/>), tras partir el dibujo;
        /// las entidades guardadas (y el marco de cada hoja) se quitan del dibujo. Devuelve el mensaje final.
        /// </summary>
        public static string Save(Database db, string basePath, bool overwrite, IList<string> warnings)
        {
            if (string.IsNullOrWhiteSpace(basePath)) throw new FormatException("Indique el nombre de los ficheros de las hojas.");
            string dir = Path.GetDirectoryName(basePath.Trim());
            if (string.IsNullOrEmpty(dir)) dir = Directory.GetCurrentDirectory();
            if (!Directory.Exists(dir)) throw new IOException("No existe la carpeta " + dir + ".");
            string chosen = Path.GetFileNameWithoutExtension(basePath.Trim());
            if (!SheetNames.ValidPrefix(chosen)) throw new ArgumentException("El nombre no puede contener «:» ni «\\».");

            string splitMsg = SplitDrawing(db);
            List<SheetRec> recs;
            var byRec = new Dictionary<int, List<ObjectId>>();
            int orphans = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                recs = SheetService.Read(tr, db);
                Dictionary<int, int> present;
                var grid = SheetGrid.FromFrames(recs.Select(r => r.Sheet).ToList(), out present);
                foreach (var it in SheetService.Items(tr, db, null))
                {
                    int cell = CellOf(grid, it);
                    int rec;
                    if (cell >= 0 && present.TryGetValue(cell, out rec))
                    {
                        List<ObjectId> l;
                        if (!byRec.TryGetValue(rec, out l)) byRec[rec] = l = new List<ObjectId>();
                        l.Add(it.Id);
                    }
                    else orphans++;
                }
                tr.Commit();
            }
            var labels = SheetNames.Unique(recs.Select(r => r.Label));
            var erase = new List<ObjectId>();
            int saved = 0;
            for (int i = 0; i < recs.Count; i++)
            {
                List<ObjectId> ids;
                if (!byRec.TryGetValue(i, out ids)) ids = new List<ObjectId>();
                string path = Path.Combine(dir, SheetNames.FileName(chosen, labels[i]));
                if (File.Exists(path) && !overwrite) { warnings.Add("Ya existe " + Path.GetFileName(path) + ": no se sobrescribe y esa hoja no se guarda."); continue; }
                var coll = new ObjectIdCollection();
                foreach (var id in ids) coll.Add(id);
                coll.Add(recs[i].Frame);
                using (var wb = db.Wblock(coll, Point3d.Origin))
                    wb.SaveAs(path, DwgVersion.Current);
                erase.AddRange(ids);
                erase.Add(recs[i].Frame);
                saved++;
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in erase)
                {
                    var o = tr.GetObject(id, OpenMode.ForWrite);
                    if (!o.IsErased) o.Erase();
                }
                tr.Commit();
            }
            string msg = splitMsg + " " + saved + " hojas guardadas en " + dir + ".";
            if (orphans > 0) msg += " " + orphans + " entidades no han entrado en ninguna hoja y siguen en el dibujo.";
            return msg;
        }
    }
}
