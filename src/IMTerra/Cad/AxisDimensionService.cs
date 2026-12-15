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
    /// Acotación de ejes, cuadros de alineaciones y diagrama de curvatura en el dibujo (spec 061, RF-6; §77). La geometría sale del núcleo
    /// (<see cref="AxisDimensioning"/>, <see cref="AxisAlignmentTables"/>, <see cref="CurvatureDiagram"/>); aquí solo se dibuja. Las entidades de la
    /// acotación llevan datos extendidos <c>INGEMISUR_TCP</c> «ACOTACION» con el manejador del eje (D-8), con los que se borran y se sustituyen.
    /// </summary>
    public static class AxisDimensionService
    {
        public const string Kind = "ACOTACION";

        static string HandleOf(ObjectId id) { return id.Handle.Value.ToString("X"); }

        // ------------------------------------------------------------- acotar y borrar

        /// <summary>Borra las entidades de la acotación de un eje (las que apuntan a su manejador) y devuelve cuántas.</summary>
        public static int Clear(Transaction tr, Database db, ObjectId axisId)
        {
            string h = HandleOf(axisId); int n = 0;
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForRead);
            var doomed = new List<ObjectId>();
            foreach (ObjectId id in ms)
            {
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null || e.XData == null) continue;
                var xd = CadUtil.GetXData(e);
                if (xd == null || xd.Length < 3 || !(xd[1].Value is string) || (string)xd[1].Value != Kind || !(xd[2].Value is string) || (string)xd[2].Value != h) continue;
                doomed.Add(id);
            }
            foreach (var id in doomed) { var e = (Entity)tr.GetObject(id, OpenMode.ForWrite); e.Erase(); n++; }
            return n;
        }

        /// <summary>Acota el eje: borra la acotación anterior y dibuja la nueva. Devuelve el número de entidades creadas.</summary>
        public static int Dimension(Transaction tr, Database db, ObjectId axisId, PlanAxis axis, AxisDimOptions o)
        {
            Clear(tr, db, axisId);
            var res = AxisDimensioning.Build(axis, o);
            CadUtil.EnsureRegApp(tr, db);
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
            string layer = CadUtil.CleanSymbolName(o.Layer);
            CadUtil.EnsureLayer(tr, db, layer, 7);
            var style = CadUtil.EnsureTextStyle(tr, db, o.Style);
            string h = HandleOf(axisId); int n = 0;
            foreach (var l in res.Lines)
            {
                var ln = new Line(new Point3d(l.X1, l.Y1, 0), new Point3d(l.X2, l.Y2, 0)) { Layer = CadUtil.CleanSymbolName(l.Layer ?? layer) };
                if (!string.IsNullOrEmpty(l.LineType)) ln.Linetype = l.LineType;
                CadUtil.SetXData(ln, Kind, new TypedValue((int)DxfCode.ExtendedDataAsciiString, h));
                CadUtil.Add(tr, ms, ln); n++;
            }
            foreach (var t in res.Texts)
            {
                string tl = CadUtil.CleanSymbolName(t.Layer ?? layer);
                if (!string.Equals(tl, layer, StringComparison.OrdinalIgnoreCase)) CadUtil.EnsureLayer(tr, db, tl, 7);
                var dt = MakeText(db, t, style, tl);
                CadUtil.SetXData(dt, Kind, new TypedValue((int)DxfCode.ExtendedDataAsciiString, h));
                CadUtil.Add(tr, ms, dt); n++;
            }
            return n;
        }

        static DBText MakeText(Database db, DimText t, ObjectId style, string layer, short? color = null)
        {
            var dt = new DBText { TextString = t.Text, Height = t.Height, Rotation = t.Rotation, TextStyleId = style, Layer = layer, Position = new Point3d(t.X, t.Y, 0) };
            if (color.HasValue) dt.ColorIndex = color.Value;
            if (t.HAlign != 0 || t.VAlign != 0)
            {
                dt.HorizontalMode = (TextHorizontalMode)t.HAlign; dt.VerticalMode = (TextVerticalMode)t.VAlign;
                dt.AlignmentPoint = new Point3d(t.X, t.Y, 0);
                dt.AdjustAlignment(db);
            }
            return dt;
        }

        /// <summary>
        /// Carga el tipo de línea de las tangentes de los PI antes de abrir la transacción (D-4). Prueba el pedido, el mismo con el prefijo
        /// <c>ACAD_</c> (así se llaman los ISO en el <c>acad.lin</c> de AutoCAD) y un trazo y punto de reserva con su nombre en inglés y en
        /// castellano (<c>DASHDOT</c>, <c>TRAZO_Y_PUNTO</c>); si no hay ninguno, continuo con aviso.
        /// </summary>
        public static void PrepareLinetype(Database db, AxisDimOptions o, List<string> warnings)
        {
            if (!o.Intersections || string.IsNullOrEmpty(o.IntersectionLineType)) return;
            string wanted = o.IntersectionLineType;
            var candidates = new List<string> { wanted };
            if (!wanted.StartsWith("ACAD_", StringComparison.OrdinalIgnoreCase)) candidates.Add("ACAD_" + wanted);
            candidates.Add("DASHDOT");
            candidates.Add("TRAZO_Y_PUNTO");
            foreach (string name in candidates)
                if (CodeDrawService.ResolveLinetypes(db, new[] { name }, new List<string>())[name] == name) { o.IntersectionLineType = name; return; }
            o.IntersectionLineType = CodeDrawService.ResolveLinetypes(db, new[] { wanted }, warnings)[wanted];
        }

        /// <summary>Rutina del comando y de la sonda: acota un eje del dibujo. Devuelve el mensaje.</summary>
        public static string RunDimension(Database db, ObjectId axisId, AxisDimOptions o)
        {
            var warnings = new List<string>();
            PrepareLinetype(db, o, warnings);
            int n;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                if (!AxisService.IsAxis(tr, axisId)) throw new InvalidOperationException("La entidad no es un eje");
                string warn; var axis = AxisService.Load(tr, axisId, out warn);
                n = Dimension(tr, db, axisId, axis, o);
                tr.Commit();
                if (warn != null) warnings.Add(warn);
                var sb = new StringBuilder("Eje «" + axis.Name + "» acotado: " + n + " entidades en la capa " + o.Layer + ".");
                foreach (var w in warnings) sb.Append("\n** ").Append(w);
                return sb.ToString();
            }
        }

        /// <summary>Rutina del comando y de la sonda: borra la acotación de un eje. Devuelve el mensaje; <paramref name="count"/> es 0 si no estaba acotado.</summary>
        public static string RunClear(Database db, ObjectId axisId, out int count)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                count = Clear(tr, db, axisId);
                tr.Commit();
            }
            return count == 0 ? "El eje no esta acotado" : "Acotación borrada: " + count + " entidades.";
        }

        // ------------------------------------------------------------- Rotular Alineaciones

        /// <summary>Crea (si falta) la definición del bloque del cuadro de <paramref name="rows"/> filas y devuelve su identificador.</summary>
        public static ObjectId EnsureTableBlock(Transaction tr, Database db, int rows)
        {
            string name = AxisAlignmentTables.BlockName(rows);
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (bt.Has(name)) return bt[name];
            bt.UpgradeOpen();
            var btr = new BlockTableRecord { Name = name };
            var id = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);
            foreach (var s in AxisAlignmentTables.BlockSegments(rows))
            {
                var ln = new Line(new Point3d(s.X1, s.Y1, 0), new Point3d(s.X2, s.Y2, 0));
                btr.AppendEntity(ln); tr.AddNewlyCreatedDBObject(ln, true);
            }
            foreach (var a in AxisAlignmentTables.BlockAttributes(rows))
            {
                var ad = new AttributeDefinition { Tag = a.Tag, Prompt = a.Tag, TextString = "", Height = AxisAlignmentTables.TextHeight, Position = new Point3d(a.X, a.Y, 0) };
                if (a.HAlign != 0)
                {
                    ad.HorizontalMode = (TextHorizontalMode)a.HAlign; ad.VerticalMode = TextVerticalMode.TextBase;
                    ad.AlignmentPoint = new Point3d(a.X, a.Y, 0);
                }
                btr.AppendEntity(ad); tr.AddNewlyCreatedDBObject(ad, true);
            }
            return id;
        }

        /// <summary>Inserta los cuadros de las unidades de curva del eje (estilo habitual) en la capa actual; el primero en el punto dado. Devuelve cuántos.</summary>
        public static int DrawTables(Transaction tr, Database db, PlanAxis axis, double x, double y, double scale)
        {
            if (!(scale > 0)) scale = 1;
            var tables = AxisAlignmentTables.Of(axis, x, y);
            var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
            int n = 0;
            foreach (var t in tables)
            {
                var btrId = EnsureTableBlock(tr, db, t.Rows.Count);
                var br = new BlockReference(new Point3d(t.X, t.Y, 0), btrId) { ScaleFactors = new Scale3d(scale) };
                CadUtil.Add(tr, ms, br);
                var btr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForRead);
                foreach (ObjectId aid in btr)
                {
                    var ad = tr.GetObject(aid, OpenMode.ForRead) as AttributeDefinition;
                    if (ad == null || ad.Constant) continue;
                    var ar = new AttributeReference();
                    ar.SetAttributeFromBlock(ad, br.BlockTransform);
                    ar.TextString = TableValue(t, ad.Tag);
                    br.AttributeCollection.AppendAttribute(ar);
                    tr.AddNewlyCreatedDBObject(ar, true);
                }
                n++;
            }
            return n;
        }

        static string TableValue(AlignmentTable t, string tag)
        {
            if (tag == "T") return t.Title;
            if (tag.Length < 2) return "";
            int k;
            if (!int.TryParse(tag.Substring(1), out k) || k < 1 || k > t.Rows.Count) return "";
            return tag[0] == 'C' ? t.Rows[k - 1].Key : tag[0] == 'V' ? t.Rows[k - 1].Value : "";
        }

        public static string RunTables(Database db, ObjectId axisId, double x, double y, double scale)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                if (!AxisService.IsAxis(tr, axisId)) throw new InvalidOperationException("La entidad no es un eje");
                string warn; var axis = AxisService.Load(tr, axisId, out warn);
                int n = DrawTables(tr, db, axis, x, y, scale);
                tr.Commit();
                return n == 0 ? "El eje no tiene curvas que rotular." : "Rotuladas " + n + " alineaciones.";
            }
        }

        // ------------------------------------------------------------- Dibujar Diagrama Curvatura

        public static string RunCurvature(Database db, ObjectId axisId, double pkStart, double pkEnd, double factor, double textHeight, double x, double y)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                if (!AxisService.IsAxis(tr, axisId)) throw new InvalidOperationException("La entidad no es un eje");
                string warn; var axis = AxisService.Load(tr, axisId, out warn);
                var dg = CurvatureDiagram.Build(axis, pkStart, pkEnd, factor, textHeight, x, y, axis.Name);
                var ms = CadUtil.ModelSpace(tr, db, OpenMode.ForWrite);
                CadUtil.EnsureLayer(tr, db, CurvatureDiagram.LineLayer, 42);
                CadUtil.EnsureLayer(tr, db, CurvatureDiagram.TextLayer, 42);
                var style = db.Textstyle;
                CadUtil.Add(tr, ms, new Line(new Point3d(dg.BaseX1, dg.BaseY1, 0), new Point3d(dg.BaseX2, dg.BaseY2, 0)) { Layer = CurvatureDiagram.LineLayer });
                var pl = new Polyline { Layer = CurvatureDiagram.LineLayer };
                for (int i = 0; i < dg.Polyline.Count; i++) pl.AddVertexAt(i, new Point2d(dg.Polyline[i][0], dg.Polyline[i][1]), 0, 0, 0);
                CadUtil.Add(tr, ms, pl);
                foreach (var t in dg.Texts) CadUtil.Add(tr, ms, MakeText(db, t, style, CurvatureDiagram.TextLayer, 7));
                if (dg.Name != null) CadUtil.Add(tr, ms, MakeText(db, dg.Name, style, db.Clayer == ObjectId.Null ? "0" : ((LayerTableRecord)tr.GetObject(db.Clayer, OpenMode.ForRead)).Name));
                tr.Commit();
                return "Diagrama de curvatura del eje «" + axis.Name + "» dibujado (PK " + F(pkStart) + " a " + F(pkEnd) + ").";
            }
        }

        static string F(double v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }

        /// <summary>Distancia (m) del punto al eje: la separación que usa <i>Rotular Alineaciones</i>.</summary>
        public static double DistanceToAxis(Database db, ObjectId axisId, Point3d p)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                string warn; var axis = AxisService.Load(tr, axisId, out warn);
                tr.Commit();
                return Math.Abs(AxisQuery.Project(axis, p.X, p.Y).Offset);
            }
        }
    }
}
