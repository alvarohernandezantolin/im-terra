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
