using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>Resultado de dibujar un plan de códigos en el dibujo.</summary>
    public class CodeDrawResult
    {
        public int Lines, Symbols, Erased;
        public List<string> Warnings = new List<string>();
        public List<ObjectId> Created = new List<ObjectId>();
    }

    /// <summary>
    /// Dibuja en el dibujo lo que preparó <see cref="CodePlanner"/> (spec 010): capas con el color de la BDC, tipos de línea, polilíneas
    /// (con elevación si la Z es constante, 3D si no, con curvatura en los arcos), bloques y borrado previo. Solo la API común de
    /// AutoCAD y BricsCAD (medida en BricsCAD V25, T0.3): no hay código por plataforma.
    /// </summary>
    public static class CodeDrawService
    {
        /// <summary>Ficheros de tipos de línea que se prueban, por orden: los de AutoCAD y los de BricsCAD (<c>default.lin</c>, <c>iso.lin</c>).</summary>
        static readonly string[] LinetypeFiles = { "acad.lin", "acadiso.lin", "default.lin", "iso.lin" };
        const string Continuous = "Continuous";

        /// <summary>
        /// Garantiza los tipos de línea que piden las líneas del plan (los carga de los ficheros .lin si faltan) y devuelve, por nombre,
        /// el que se usará: el mismo si existe o «Continuous» con un aviso «Tipo de línea '%s' no cargado». Va <b>antes</b> de la transacción de dibujo.
        /// </summary>
        public static Dictionary<string, string> ResolveLinetypes(Database db, IEnumerable<string> names, List<string> warnings)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in names.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string n = string.IsNullOrWhiteSpace(raw) ? Continuous : raw.Trim();
                if (map.ContainsKey(n)) continue;
                if (n.Equals(Continuous, StringComparison.OrdinalIgnoreCase) || n.Equals("ByLayer", StringComparison.OrdinalIgnoreCase) || n.Equals("ByBlock", StringComparison.OrdinalIgnoreCase)) { map[n] = n; continue; }
                if (!HasLinetype(db, n))
                {
                    foreach (string file in LinetypeFiles)
                    {
                        try { db.LoadLineTypeFile(n, file); } catch (System.Exception) { /* fichero inexistente o tipo ya cargado: se comprueba la tabla */ }
                        if (HasLinetype(db, n)) break;
                    }
                }
                if (HasLinetype(db, n)) map[n] = n;
                else
                {
                    map[n] = Continuous;
                    warnings.Add("Tipo de línea '" + n + "' no cargado: se usa Continuous.");
                }
            }
            return map;
        }

        static bool HasLinetype(Database db, string name)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                bool h = ((LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead)).Has(name);
                tr.Commit();
                return h;
            }
        }

        /// <summary>
        /// Garantiza las definiciones de bloque que piden los símbolos y devuelve, por nombre de bloque, su definición: la del dibujo si ya existe o la
        /// que se inserta desde <c>&lt;nombre&gt;.dwg</c> buscado en <paramref name="blockFolders"/> (<see cref="BlockLocator"/>). Si no se encuentra o no se puede
        /// cargar se avisa «Bloque '%s' no encontrado (código '%s')» y el símbolo no se dibuja. Va <b>antes</b> de la transacción de dibujo.
        /// </summary>
        public static Dictionary<string, ObjectId> ResolveBlocks(Database db, IEnumerable<CodeSymbol> symbols, IList<string> blockFolders, List<string> warnings)
        {
            var map = new Dictionary<string, ObjectId>(StringComparer.OrdinalIgnoreCase);
            var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in symbols)
            {
                string name = CadUtil.CleanSymbolName(s.Entry.Element);
                if (map.ContainsKey(name) || missing.Contains(name)) continue;
                ObjectId id = FindBlock(db, name);
                if (id.IsNull)
                {
                    string path = BlockLocator.FindDwg(name, blockFolders);
                    if (path == null)
                    {
                        warnings.Add("Bloque '" + name + "' no encontrado (código '" + s.Code + "').");
                        missing.Add(name);
                        continue;
                    }
                    try
                    {
                        using (var src = new Database(false, true))
                        {
                            src.ReadDwgFile(path, FileOpenMode.OpenForReadAndAllShare, true, "");
                            id = db.Insert(name, src, false);
                        }
                    }
                    catch (System.Exception ex)
                    {
                        warnings.Add("No se pudo cargar el bloque '" + name + "' de " + path + ": " + ex.Message);
                        missing.Add(name);
                        continue;
                    }
                }
                map[name] = id;
            }
            return map;
        }

        static ObjectId FindBlock(Database db, string name)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                ObjectId id = bt.Has(name) ? bt[name] : ObjectId.Null;
                tr.Commit();
                return id;
            }
        }

        /// <summary>
        /// Inserta los bloques: en el punto (con su cota), giro 0, en la capa de la BDC (con su color) y con la escala del símbolo. Los símbolos cuyo bloque
        /// no se resolvió (<see cref="ResolveBlocks"/>) no se dibujan.
        /// </summary>
        public static int DrawSymbols(Transaction tr, Database db, IEnumerable<CodeSymbol> symbols, IDictionary<string, ObjectId> blocks, CodeDrawResult result)
        {
            var ms = CadUtil.ModelSpace(tr, db);
            int n = 0;
            foreach (var s in symbols)
            {
                string name = CadUtil.CleanSymbolName(s.Entry.Element);
                if (blocks == null || !blocks.TryGetValue(name, out ObjectId def)) continue;
                string layer = CadUtil.CleanSymbolName(s.Entry.Layer);
                CadUtil.EnsureLayer(tr, db, layer, (short)Math.Max(1, Math.Min(255, s.Entry.Color)));
                double z = double.IsNaN(s.Point.Z) ? 0 : s.Point.Z;
                var br = new BlockReference(new Point3d(s.Point.X, s.Point.Y, z), def)
                {
                    Layer = layer, ScaleFactors = new Scale3d(s.Scale), Rotation = 0
                };
                result.Created.Add(CadUtil.Add(tr, ms, br));
                n++;
            }
            result.Symbols += n;
            return n;
        }

        /// <summary>
        /// «Borrar capas»: borra, en las capas indicadas, las polilíneas (2D, 3D y ligeras) y las inserciones de bloque que no sean puntos de IM-Terra,
        /// incluidas las dibujadas a mano; no toca líneas, círculos, textos ni puntos (como el programa de referencia, T0.2). Las entidades de capas bloqueadas no se
        /// pueden borrar: se avisa una vez.
        /// </summary>
        public static int EraseLayers(Transaction tr, Database db, IEnumerable<string> layers, CodeDrawResult result)
        {
            var wanted = new HashSet<string>(layers.Select(CadUtil.CleanSymbolName), StringComparer.OrdinalIgnoreCase);
            if (wanted.Count == 0) return 0;
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            int n = 0, locked = 0;
            foreach (ObjectId id in ms)
            {
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (!wanted.Contains(e.Layer)) continue;
                bool ok = e is Polyline || e is Polyline2d || e is Polyline3d || (e is BlockReference br && !PointService.IsPoint(tr, br));
                if (!ok) continue;
                try { e.UpgradeOpen(); e.Erase(); n++; }
                catch (System.Exception) { locked++; }
            }
            if (locked > 0) result.Warnings.Add(locked + " entidades de capas bloqueadas no se pudieron borrar.");
            result.Erased += n;
            return n;
        }

        /// <summary>
        /// Dibuja las líneas: una <c>Polyline</c> con elevación si todos los vértices tienen la misma Z (con <c>bulge</c> en los arcos) o una
        /// <c>Polyline3d</c> si no (sin arcos: se dibujan rectos y se avisa una vez); capa con el color de la BDC; tipo de línea de la BDC;
        /// color por capa. Las líneas de un solo tramo no cerrado con vértices repetidos se dibujan tal cual.
        /// </summary>
        public static int DrawLines(Transaction tr, Database db, IEnumerable<CodeLine> lines, IDictionary<string, string> linetypes, CodeDrawResult result)
        {
            var ms = CadUtil.ModelSpace(tr, db);
            int n = 0;
            bool warned3dArc = false;
            foreach (var line in lines)
            {
                if (line.Vertices.Count < 2) continue;
                string layer = CadUtil.CleanSymbolName(line.Entry.Layer);
                CadUtil.EnsureLayer(tr, db, layer, (short)Math.Max(1, Math.Min(255, line.Entry.Color)));
                string lt = Continuous;
                string want = string.IsNullOrWhiteSpace(line.Entry.Element) ? Continuous : line.Entry.Element.Trim();
                if (linetypes == null || !linetypes.TryGetValue(want, out lt)) lt = Continuous;

                Entity e;
                if (line.ConstantZ)
                {
                    var pl = new Polyline(line.Vertices.Count);
                    for (int i = 0; i < line.Vertices.Count; i++)
                        pl.AddVertexAt(i, new Point2d(line.Vertices[i].X, line.Vertices[i].Y), line.Vertices[i].Bulge, 0, 0);
                    pl.Elevation = line.Vertices[0].Z;
                    pl.Closed = line.Closed;
                    e = pl;
                }
                else
                {
                    var pts = new Point3dCollection();
                    foreach (var v in line.Vertices) pts.Add(new Point3d(v.X, v.Y, v.Z));
                    e = new Polyline3d(Poly3dType.SimplePoly, pts, line.Closed);
                    if (line.ArcSegments > 0 && !warned3dArc)
                    {
                        warned3dArc = true;
                        result.Warnings.Add("Las líneas 3D no admiten arcos: se dibujan con tramos rectos.");
                    }
                }
                e.Layer = layer;
                e.Linetype = lt;
                result.Created.Add(CadUtil.Add(tr, ms, e));
                n++;
            }
            result.Lines += n;
            return n;
        }
    }
}
