using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;

namespace IMTerra.Cad
{
    /// <summary>
    /// Materializa en el CAD el dibujo de transversales de la spec 034b: escribe un <see cref="DrawPlan"/> del núcleo (capas, bloques, textos), vincula cada
    /// matriz con su <c>.TRA</c> (diccionario <c>ITCP_TRADIB</c> con un <c>Xrecord</c> por matriz y datos extendidos en la línea de eje de cada perfil) y
    /// la busca y borra por manejadores. Todo en la transacción que le pasa el comando (un solo <c>U</c>).
    /// </summary>
    public static class CrossDrawService
    {
        public const string DictName = "ITCP_TRADIB";
        public const string XKindProfile = "TRADIB";

        static short LayerColor(string layer)
        {
            string u = (layer ?? "").ToUpperInvariant();
            if (u.EndsWith("-TERRENO")) return 3;
            if (u.EndsWith("-EJE")) return 2;
            if (u.EndsWith("-TRANS")) return 6;
            if (u.StartsWith("CAJETIN")) return 8;
            return 7;
        }

        static TextHorizontalMode HMode(int j) { return j == 1 ? TextHorizontalMode.TextCenter : j == 2 ? TextHorizontalMode.TextRight : TextHorizontalMode.TextLeft; }

        static TextVerticalMode VMode(int j) { return j == 1 ? TextVerticalMode.TextBottom : j == 2 ? TextVerticalMode.TextVerticalMid : j == 3 ? TextVerticalMode.TextTop : TextVerticalMode.TextBase; }

        /// <summary>Crea la entidad de una primitiva en <paramref name="owner"/>; null si no se crea (texto vacío, bloque ausente).</summary>
        static Entity MakeEntity(Transaction tr, Database db, BlockTableRecord owner, DrawPrim p, ObjectId style, BlockTable bt, List<string> warnings, bool inBlock)
        {
            Entity e = null;
            switch (p.Kind)
            {
                case DrawKind.Line:
                    e = new Line(new Point3d(p.Points[0].X, p.Points[0].Y, 0), new Point3d(p.Points[1].X, p.Points[1].Y, 0));
                    break;
                case DrawKind.Polyline:
                    {
                        var pl = new Polyline(p.Points.Count);
                        for (int i = 0; i < p.Points.Count; i++) pl.AddVertexAt(i, new Point2d(p.Points[i].X, p.Points[i].Y), 0, 0, 0);
                        pl.Closed = p.Closed;
                        e = pl;
                        break;
                    }
                case DrawKind.Circle:
                    e = new Circle(new Point3d(p.Points[0].X, p.Points[0].Y, 0), Vector3d.ZAxis, p.Radius);
                    break;
                case DrawKind.Point:
                    e = new DBPoint(new Point3d(p.Points[0].X, p.Points[0].Y, 0));
                    break;
                case DrawKind.Insert:
                    {
                        if (!bt.Has(p.BlockName)) { warnings.Add("No existe el bloque «" + p.BlockName + "»: se omite."); return null; }
                        var br = new BlockReference(new Point3d(p.Points[0].X, p.Points[0].Y, 0), bt[p.BlockName]) { ScaleFactors = new Scale3d(p.ScaleX, p.ScaleY, 1), Rotation = p.Rotation };
                        e = br;
                        break;
                    }
                case DrawKind.Hatch:
                    {
                        // relleno sólido con transparencia entre dos perfiles (spec 042); contorno cerrado
                        if (p.Points.Count < 3) return null;
                        var h = new Hatch();
                        h.Layer = p.Layer;
                        if (p.Color != 256) h.ColorIndex = (short)p.Color;
                        owner.AppendEntity(h);
                        tr.AddNewlyCreatedDBObject(h, true);
                        h.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
                        var pts = new Point2dCollection(); var bul = new DoubleCollection();
                        foreach (var q in p.Points) { pts.Add(new Point2d(q.X, q.Y)); bul.Add(0); }
                        pts.Add(new Point2d(p.Points[0].X, p.Points[0].Y)); bul.Add(0);
                        h.AppendLoop(HatchLoopTypes.Default, pts, bul);
                        h.EvaluateHatch(true);
                        try { h.Transparency = new Autodesk.AutoCAD.Colors.Transparency(110); } catch { }
                        return h;
                    }
                case DrawKind.Text:
                    {
                        if (string.IsNullOrEmpty(p.Text)) return null;
                        var t = new DBText { TextString = p.Text, Height = p.Height, Rotation = p.Rotation, TextStyleId = style };
                        bool just = p.HJust != 0 || p.VJust != 0;
                        t.Layer = p.Layer;
                        if (!just) { t.Position = new Point3d(p.Points[0].X, p.Points[0].Y, 0); owner.AppendEntity(t); tr.AddNewlyCreatedDBObject(t, true); }
                        else
                        {
                            t.HorizontalMode = HMode(p.HJust); t.VerticalMode = VMode(p.VJust);
                            t.AlignmentPoint = new Point3d(p.Points[1].X, p.Points[1].Y, 0);
                            owner.AppendEntity(t); tr.AddNewlyCreatedDBObject(t, true);
                            var prev = HostApplicationServices.WorkingDatabase;
                            HostApplicationServices.WorkingDatabase = db;
                            try { t.AdjustAlignment(db); } finally { HostApplicationServices.WorkingDatabase = prev; }
                        }
                        if (p.Color != 256) t.ColorIndex = (short)p.Color;
                        return t;
                    }
            }
            if (e == null) return null;
            e.Layer = p.Layer;
            if (p.Color != 256) e.ColorIndex = (short)p.Color;
            owner.AppendEntity(e);
            tr.AddNewlyCreatedDBObject(e, true);
            return e;
        }

        /// <summary>Define en el dibujo los bloques del plan que aún no existen (rejilla, regla).</summary>
        static void EnsureBlocks(Transaction tr, Database db, DrawPlan plan, ObjectId style, List<string> warnings)
        {
            foreach (var kv in plan.Blocks)
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                if (bt.Has(kv.Key)) continue;
                bt.UpgradeOpen();
                var def = new BlockTableRecord { Name = CadUtil.CleanSymbolName(kv.Key), Origin = Point3d.Origin };
                bt.Add(def);
                tr.AddNewlyCreatedDBObject(def, true);
                foreach (var p in kv.Value)
                {
                    CadUtil.EnsureLayer(tr, db, p.Layer, LayerColor(p.Layer));
                    MakeEntity(tr, db, def, p, style, bt, warnings, true);
                }
            }
        }

        /// <summary>
        /// Escribe el plan en el espacio modelo y devuelve los manejadores (hexadecimal) por número de perfil (0 = general). Las líneas de eje se marcan con
        /// datos extendidos (título, número y P.K.) para reconocer los perfiles al designarlos.
        /// </summary>
        public static Dictionary<int, List<string>> Write(Transaction tr, Database db, DrawPlan plan, string title, IDictionary<int, double> pkOfProfile, out List<string> warnings, string textStyle = "Standard")
        {
            warnings = new List<string>();
            var res = new Dictionary<int, List<string>>();
            var ms = CadUtil.ModelSpace(tr, db);
            var style = CadUtil.EnsureTextStyle(tr, db, textStyle);
            if (!string.IsNullOrWhiteSpace(textStyle) && style.IsNull) style = db.Textstyle;
            CadUtil.EnsureRegApp(tr, db);
            foreach (string layer in plan.Items.Select(p => p.Layer).Distinct(StringComparer.OrdinalIgnoreCase)) CadUtil.EnsureLayer(tr, db, layer, LayerColor(layer));
            EnsureBlocks(tr, db, plan, style, warnings);
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (var p in plan.Items)
            {
                var e = MakeEntity(tr, db, ms, p, style, bt, warnings, false);
                if (e == null) continue;
                List<string> hs;
                if (!res.TryGetValue(p.ProfileNumber, out hs)) res[p.ProfileNumber] = hs = new List<string>();
                hs.Add(e.Handle.ToString());
                if (p.Kind == DrawKind.Line && p.ProfileNumber > 0 && p.Layer.EndsWith("-EJE", StringComparison.OrdinalIgnoreCase))
                {
                    double pk; pkOfProfile.TryGetValue(p.ProfileNumber, out pk);
                    CadUtil.SetXData(e, XKindProfile, new TypedValue((int)DxfCode.ExtendedDataAsciiString, title ?? ""), new TypedValue((int)DxfCode.ExtendedDataInteger32, p.ProfileNumber),
                        new TypedValue((int)DxfCode.ExtendedDataReal, pk));
                }
            }
            return res;
        }

        // ------------------------------------------------------------------ Vínculo (Xrecord)

        static DBDictionary GetDict(Transaction tr, Database db, bool create)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (nod.Contains(DictName)) return (DBDictionary)tr.GetObject(nod.GetAt(DictName), create ? OpenMode.ForWrite : OpenMode.ForRead);
            if (!create) return null;
            nod.UpgradeOpen();
            var d = new DBDictionary();
            nod.SetAt(DictName, d);
            tr.AddNewlyCreatedDBObject(d, true);
            return d;
        }

        static ResultBuffer ToBuffer(string text)
        {
            var rb = new ResultBuffer();
            for (int i = 0; i < text.Length; i += 250) rb.Add(new TypedValue((int)DxfCode.Text, text.Substring(i, Math.Min(250, text.Length - i))));
            return rb;
        }

        /// <summary>Guarda el vínculo; con el mismo título se añade «_2», «_3»… Devuelve la clave del diccionario.</summary>
        public static string SaveLink(Transaction tr, Database db, CrossLink link)
        {
            var d = GetDict(tr, db, true);
            string key = CadUtil.CleanSymbolName(string.IsNullOrWhiteSpace(link.Title) ? "Perfiles" : link.Title);
            string k = key; int n = 2;
            while (d.Contains(k)) k = key + "_" + n++;
            var xr = new Xrecord { Data = ToBuffer(link.ToText()) };
            d.SetAt(k, xr);
            tr.AddNewlyCreatedDBObject(xr, true);
            return k;
        }

        /// <summary>Reescribe el vínculo guardado con la clave dada.</summary>
        public static void UpdateLink(Transaction tr, Database db, string key, CrossLink link)
        {
            var d = GetDict(tr, db, true);
            if (d.Contains(key)) { var xr = (Xrecord)tr.GetObject(d.GetAt(key), OpenMode.ForWrite); xr.Data = ToBuffer(link.ToText()); }
            else { var xr = new Xrecord { Data = ToBuffer(link.ToText()) }; d.SetAt(key, xr); tr.AddNewlyCreatedDBObject(xr, true); }
        }

        public static void DeleteLink(Transaction tr, Database db, string key)
        {
            var d = GetDict(tr, db, false);
            if (d == null || !d.Contains(key)) return;
            d.UpgradeOpen();
            var xr = tr.GetObject(d.GetAt(key), OpenMode.ForWrite);
            xr.Erase();
            d.Remove(key);
        }

        /// <summary>Todas las matrices vinculadas del dibujo, por clave del diccionario.</summary>
        public static Dictionary<string, CrossLink> LoadLinks(Transaction tr, Database db)
        {
            var res = new Dictionary<string, CrossLink>(StringComparer.OrdinalIgnoreCase);
            var d = GetDict(tr, db, false);
            if (d == null) return res;
            foreach (DBDictionaryEntry en in d)
            {
                var xr = tr.GetObject(en.Value, OpenMode.ForRead) as Xrecord;
                if (xr == null || xr.Data == null) continue;
                var sb = new StringBuilder();
                foreach (TypedValue v in xr.Data.AsArray()) sb.Append(v.Value as string);
                try { res[en.Key] = CrossLink.Parse(sb.ToString()); } catch (FormatException) { }
            }
            return res;
        }

        /// <summary>Matriz y perfil de una línea de eje dibujada (por sus datos extendidos); null si no es de ninguna.</summary>
        public static CrossLink LinkOfProfile(Transaction tr, Database db, ObjectId lineId, out string key, out int number)
        {
            key = null; number = 0;
            var e = tr.GetObject(lineId, OpenMode.ForRead) as Entity;
            if (e == null || CadUtil.XKind(e) != XKindProfile) return null;
            var x = CadUtil.GetXData(e);
            if (x == null || x.Length < 4) return null;
            string title = x[2].Value as string;
            number = Convert.ToInt32(x[3].Value, CultureInfo.InvariantCulture);
            int num = number;
            string h = e.Handle.ToString();
            foreach (var kv in LoadLinks(tr, db))
                if (kv.Value.Profiles.Any(p => p.Number == num && p.Handles.Contains(h))) { key = kv.Key; return kv.Value; }
            foreach (var kv in LoadLinks(tr, db))
                if (string.Equals(kv.Value.Title, title, StringComparison.OrdinalIgnoreCase) && kv.Value.Profiles.Any(p => p.Number == num)) { key = kv.Key; return kv.Value; }
            return null;
        }

        /// <summary>Borra las entidades con esos manejadores; devuelve cuántas.</summary>
        public static int EraseHandles(Transaction tr, Database db, IEnumerable<string> handles)
        {
            int n = 0;
            foreach (string h in handles)
            {
                long v;
                if (!long.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) continue;
                ObjectId id;
                if (!db.TryGetObjectId(new Handle(v), out id) || id.IsNull || id.IsErased) continue;
                var o = tr.GetObject(id, OpenMode.ForWrite);
                o.Erase();
                n++;
            }
            return n;
        }

        /// <summary>Rectángulo (esquinas) que ocupan las entidades vinculadas de los perfiles dados; null si no hay.</summary>
        public static bool Extents(Transaction tr, Database db, IEnumerable<string> handles, out Point3d min, out Point3d max)
        {
            min = max = Point3d.Origin; bool any = false;
            foreach (string h in handles)
            {
                long v; ObjectId id;
                if (!long.TryParse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) || !db.TryGetObjectId(new Handle(v), out id) || id.IsNull || id.IsErased) continue;
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null) continue;
                Extents3d x;
                try { x = e.GeometricExtents; } catch { continue; }
                if (!any) { min = x.MinPoint; max = x.MaxPoint; any = true; }
                else { min = new Point3d(Math.Min(min.X, x.MinPoint.X), Math.Min(min.Y, x.MinPoint.Y), 0); max = new Point3d(Math.Max(max.X, x.MaxPoint.X), Math.Max(max.Y, x.MaxPoint.Y), 0); }
            }
            return any;
        }
    }
}
