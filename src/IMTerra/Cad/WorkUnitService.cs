using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>
    /// Unidades de obra de las entidades del dibujo (spec 032c, RF-5): la asignación se guarda como texto en los datos extendidos de la aplicación <c>IMTERRA_UO</c>
    /// de líneas, polilíneas, polilíneas 3D y bloques; la medición es la longitud (3D) o una unidad por bloque.
    /// </summary>
    public static class WorkUnitService
    {
        public const string App = "IMTERRA_UO";

        static void EnsureRegApp(Transaction tr, Database db)
        {
            var rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (rat.Has(App)) return;
            rat.UpgradeOpen();
            var r = new RegAppTableRecord { Name = App };
            rat.Add(r);
            tr.AddNewlyCreatedDBObject(r, true);
        }

        /// <summary>Tipos de entidad que admiten unidades de obra.</summary>
        public static bool Supports(DBObject o) { return o is Curve || o is BlockReference; }

        /// <summary>Asignación de una entidad; null si no tiene o está mal formada.</summary>
        public static WorkUnitAssignment Get(DBObject o)
        {
            var rb = o.GetXDataForApplication(App);
            if (rb == null) return null;
            var v = rb.AsArray();
            if (v.Length < 2) return null;
            try { return WorkUnitAssignment.Parse(v[1].Value as string); }
            catch (FormatException) { return null; }
        }

        /// <summary>Escribe (o quita, con null o vacía) la asignación de una entidad abierta para escritura. Valida antes de escribir.</summary>
        public static void Set(Transaction tr, Database db, DBObject o, WorkUnitAssignment a)
        {
            EnsureRegApp(tr, db);
            if (a == null || a.IsEmpty) { o.XData = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, App)); return; }
            string text = a.ToText(); // valida
            o.XData = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, App), new TypedValue((int)DxfCode.ExtendedDataAsciiString, text));
        }

        /// <summary>Asigna (o quita) a varias entidades en una transacción; devuelve las que se han cambiado.</summary>
        public static int Apply(Database db, IEnumerable<ObjectId> ids, WorkUnitAssignment a)
        {
            int n = 0;
            using (CadUtil.Doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    var o = tr.GetObject(id, OpenMode.ForWrite);
                    if (!Supports(o)) continue;
                    Set(tr, db, o, a);
                    n++;
                }
                tr.Commit();
            }
            return n;
        }

        /// <summary>Asignación de la primera entidad que la tenga (para mostrarla en el cuadro).</summary>
        public static WorkUnitAssignment First(Database db, IEnumerable<ObjectId> ids)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var id in ids)
                {
                    var a = Get(tr.GetObject(id, OpenMode.ForRead));
                    if (a != null) { tr.Commit(); return a; }
                }
                tr.Commit();
            }
            return null;
        }

        /// <summary>Elementos medidos de todas las entidades del espacio modelo con unidades de obra asignadas.</summary>
        public static List<WorkUnitElement> Elements(Database db, double arcStep = 0.5)
        {
            var list = new List<WorkUnitElement>();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var o = tr.GetObject(id, OpenMode.ForRead);
                    if (o.IsErased || !Supports(o)) continue;
                    var a = Get(o);
                    if (a == null || a.IsEmpty) continue;
                    var ent = (Entity)o;
                    var blk = o as BlockReference;
                    if (blk != null)
                    {
                        string name;
                        var btr = tr.GetObject(blk.DynamicBlockTableRecord, OpenMode.ForRead) as BlockTableRecord;
                        name = (btr == null ? "Bloque" : btr.Name) + " " + id.Handle;
                        list.Add(WorkUnitMeasures.Block(name, a));
                        continue;
                    }
                    var c = (Curve)o;
                    var verts = CadUtil.CurveVertices(c, arcStep).Select(p => new[] { p.X, p.Y, p.Z }).ToList();
                    if (verts.Count < 2) continue;
                    list.Add(WorkUnitMeasures.Polyline(ent.GetType().Name + " " + id.Handle + " (" + ent.Layer + ")", a, verts, c.Closed));
                }
                tr.Commit();
            }
            return list;
        }
    }
}
