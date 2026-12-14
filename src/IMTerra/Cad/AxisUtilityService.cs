using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>
    /// Utilidades de ejes sobre el dibujo (spec 062): <i>Convertir Eje a Polilínea</i> y el dibujo de las intersecciones. Los rótulos de las intersecciones
    /// llevan datos extendidos <c>INGEMISUR_TCP</c> «INTERSECCION» (P-5) con los que se borran los anteriores.
    /// </summary>
    public static class AxisUtilityService
    {
        public const string KindIntersection = "INTERSECCION";

        /// <summary>
        /// Convertir Eje a Polilínea (§78.3): borra el eje y su acotación y crea una polilínea con arcos (bulge) y clotoides discretizadas en la capa 0, sin
        /// datos extendidos. Devuelve el mensaje; <paramref name="vertices"/> es el número de vértices y <paramref name="erased"/> las entidades de la acotación borradas.
        /// </summary>
        public static string RunToPolyline(Database db, ObjectId axisId, double interval, out int vertices, out int erased, out ObjectId created)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                if (!AxisService.IsAxis(tr, axisId)) throw new InvalidOperationException("La entidad no es un eje");
                string warn; var axis = AxisService.Load(tr, axisId, out warn);
                var verts = AxisToPolyline.Build(axis, interval);
                double elevation = 0;
                var obj = tr.GetObject(axisId, OpenMode.ForRead);
                var pl0 = obj as Polyline; var p2d = obj as Polyline2d;
                if (pl0 != null) elevation = pl0.Elevation; else if (p2d != null) elevation = p2d.Elevation;
                erased = AxisDimensionService.Clear(tr, db, axisId);
                ((Entity)tr.GetObject(axisId, OpenMode.ForWrite)).Erase();
                var pl = new Polyline { Elevation = elevation, Layer = "0" };
                for (int i = 0; i < verts.Count; i++) pl.AddVertexAt(i, new Point2d(verts[i].X, verts[i].Y), verts[i].Bulge, 0, 0);
                created = CadUtil.Add(tr, CadUtil.ModelSpace(tr, db, OpenMode.ForWrite), pl);
                tr.Commit();
                vertices = verts.Count;
                var sb = new StringBuilder("Eje «" + axis.Name + "» convertido a polilínea: " + vertices + " vértices (intervalo de clotoides " + interval.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " m).");
                if (erased > 0) sb.Append(" Acotación borrada: " + erased + " entidades.");
                if (warn != null) sb.Append("\n** ").Append(warn);
                return sb.ToString();
            }
        }

        /// <summary>Borra los rótulos de intersecciones dibujados antes (los de IM-Terra, por sus datos extendidos) y devuelve cuántos.</summary>
        public static int ClearIntersections(Transaction tr, Database db)
        {
            var doomed = new List<ObjectId>();
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as MText;
                if (e == null || e.XData == null) continue;
                if (CadUtil.XKind(e) == KindIntersection) doomed.Add(id);
            }
            foreach (var id in doomed) ((Entity)tr.GetObject(id, OpenMode.ForWrite)).Erase();
            return doomed.Count;
        }

        /// <summary>Dibuja los rótulos (<c>MTEXT</c> arriba-izquierda) en la capa dada; con <paramref name="eraseOld"/> borra antes los anteriores. Devuelve cuántos crea.</summary>
        public static int DrawIntersections(Database db, IList<AxisLabel> labels, string layer, bool eraseOld, out int erased)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                erased = eraseOld ? ClearIntersections(tr, db) : 0;
                CadUtil.EnsureRegApp(tr, db);
                string ln = CadUtil.CleanSymbolName(layer);
                CadUtil.EnsureLayer(tr, db, ln, 7);
                var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
                foreach (var l in labels)
                {
                    var mt = new MText { Contents = l.Text, Location = new Point3d(l.X, l.Y, 0), TextHeight = l.Height, Attachment = AttachmentPoint.TopLeft, Layer = ln };
                    CadUtil.SetXData(mt, KindIntersection, new TypedValue((int)DxfCode.ExtendedDataAsciiString, "INTERSECCION"));
                    CadUtil.Add(tr, ms, mt);
                }
                tr.Commit();
                return labels.Count;
            }
        }

        /// <summary>Los nombres de capa del dibujo (para el cuadro de dibujo de intersecciones).</summary>
        public static List<string> LayerNames(Database db)
        {
            var res = new List<string>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId id in lt) res.Add(((LayerTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name);
                tr.Commit();
            }
            res.Sort(StringComparer.OrdinalIgnoreCase);
            return res;
        }
    }
}
