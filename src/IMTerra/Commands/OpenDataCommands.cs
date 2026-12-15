using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.OpenDataCommands))]

namespace IMTerra.Commands
{
    /// <summary>Infraestructuras desde datos abiertos: edificios y parcelas del Catastro, viales del IGN.</summary>
    public class OpenDataCommands
    {
        public const string KindBuilding = "CATASTRO_EDIFICIO";
        public const string KindParcel = "CATASTRO_PARCELA";
        public const string KindRoad = "IGN_VIAL";

        [CommandMethod("ITCP", "ITDATOSABIERTOS", CommandFlags.Modal)]
        public void Import()
        {
            var doc = CadUtil.Doc;
            var db = doc.Database;
            try
            {
                var o = AppSettings.Current.OpenData;
                if (!OptionsForm.Edit("Infraestructuras de datos abiertos", ref o,
                    "Descarga de los servicios oficiales (WFS INSPIRE) las huellas de los edificios y las parcelas del Catastro y los ejes de carreteras y caminos del IGN en la zona que indique. Necesita conexión a Internet; las coordenadas del dibujo deben ser ETRS89 / UTM.")) return;
                AppSettings.Current.OpenData = o;
                AppSettings.Save();
                if (!o.Buildings && !o.Parcels && !o.Roads) { CadUtil.Msg("No hay nada marcado para importar."); return; }

                var zone = Prompts.PickZone(doc.Editor, db);
                if (zone == null) return;
                var b = Bounds2.Of(zone);
                double area = b.Width * b.Height / 1e6;
                if (area > 4 && !Prompts.YesNo(string.Format("La zona tiene {0:F1} km²; la descarga del Catastro puede tardar varios minutos. ¿Continuar?", area), false)) return;

                int epsg = (int)o.Epsg;
                var results = new List<Tuple<string, List<OpenFeature>>>();
                if (o.Buildings) results.Add(Fetch("edificios del Catastro", KindBuilding, () => OpenData.Buildings(b, epsg)));
                if (o.Parcels) results.Add(Fetch("parcelas del Catastro", KindParcel, () => OpenData.Parcels(b, epsg)));
                if (o.Roads) results.Add(Fetch("ejes de viales del IGN", KindRoad, () => OpenData.Roads(b, epsg)));

                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var existing = o.SkipExisting ? ExistingIds(tr, db) : new HashSet<string>();
                    var report = new List<string>();
                    var roadIds = new List<ObjectId>();
                    foreach (var r in results)
                    {
                        if (r.Item2 == null) continue;
                        string kind = r.Item1;
                        string layer = kind == KindBuilding ? o.LayerBuildings : kind == KindParcel ? o.LayerParcels : o.LayerRoads;
                        short color = kind == KindBuilding ? o.ColorBuildings : kind == KindParcel ? o.ColorParcels : o.ColorRoads;
                        int added = 0, skipped = 0;
                        foreach (var f in r.Item2)
                        {
                            if (existing.Contains(kind + "|" + f.Id)) { skipped++; continue; }
                            var ids = Draw(tr, db, f, kind, layer, color, zone, kind == KindParcel && o.LabelParcels);
                            if (ids.Count == 0) continue;
                            added++;
                            if (kind == KindRoad) roadIds.AddRange(ids);
                        }
                        report.Add(string.Format("{0} {1}{2}", added, kind == KindBuilding ? "edificios" : kind == KindParcel ? "parcelas" : "ejes de viales",
                            skipped > 0 ? " (" + skipped + " ya estaban)" : ""));
                    }
                    tr.Commit();
                    CadUtil.Msg("Importados: " + string.Join(", ", report) + ".");
                    CadUtil.Msg("Fuentes: Dirección General del Catastro; © Instituto Geográfico Nacional (CC BY 4.0).");
                    if (roadIds.Count > 0)
                        CadUtil.Msg("Los ejes del IGN están generalizados (desfases de 5 a 15 m): use «Bordes de eje» (ITPISTABORDES) para delinear sus bordes sobre el modelo del terreno y la ortofoto.");
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        static Tuple<string, List<OpenFeature>> Fetch(string what, string kind, Func<List<OpenFeature>> get)
        {
            CadUtil.Msg("Descargando " + what + "...");
            System.Windows.Forms.Application.DoEvents();
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var l = get();
                CadUtil.Msg(string.Format("  {0} elementos en {1:F0} s.", l.Count, sw.Elapsed.TotalSeconds));
                return Tuple.Create(kind, l);
            }
            catch (System.Exception ex)
            {
                CadUtil.Msg("  No se pudieron descargar los " + what + ": " + ex.Message);
                return Tuple.Create(kind, (List<OpenFeature>)null);
            }
        }

        /// <summary>Identificadores ya importados (tipo|id) para no duplicar.</summary>
        internal static HashSet<string> ExistingIds(Transaction tr, Database db)
        {
            var res = new HashSet<string>();
            foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
            {
                if (!id.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(Curve)))) continue;
                var x = CadUtil.GetXData(tr.GetObject(id, OpenMode.ForRead));
                if (x == null || x.Length < 3) continue;
                string kind = x[1].Value as string;
                if (kind == KindBuilding || kind == KindParcel || kind == KindRoad) res.Add(kind + "|" + (x[2].Value as string));
            }
            return res;
        }

        internal static List<ObjectId> Draw(Transaction tr, Database db, OpenFeature f, string kind, string layer, short color, IList<XYZ> zone, bool label)
        {
            var ids = new List<ObjectId>();
            var ms = CadUtil.ModelSpace(tr, db);
            CadUtil.EnsureRegApp(tr, db);
            layer = CadUtil.CleanSymbolName(layer);
            CadUtil.EnsureLayer(tr, db, layer, color);
            bool closed = f.Closed;
            // Polígonos: dentro de la zona si su centro lo está; líneas: sólo los trozos dentro de la zona
            var parts = new List<List<XYZ>>();
            if (closed)
            {
                var c = Centroid(f.Parts[0]);
                if (!SpotPlanner.PointInPolygon(zone, c.X, c.Y)) return ids;
                parts = f.Parts;
            }
            else
                foreach (var l in f.Parts) parts.AddRange(Clip(l, zone));
            string use = f.Attributes.TryGetValue("currentUse", out var u) ? u : "";
            string reference = f.Attributes.TryGetValue("localId", out var r) ? r : f.Attributes.TryGetValue("nationalCadastralReference", out var r2) ? r2 : "";
            foreach (var part in parts)
            {
                var pts = part;
                if (closed && pts.Count > 2 && Same(pts[0], pts[pts.Count - 1])) pts = pts.Take(pts.Count - 1).ToList();
                if (pts.Count < 2) continue;
                var pl = new Polyline(pts.Count);
                for (int i = 0; i < pts.Count; i++) pl.AddVertexAt(i, new Point2d(pts[i].X, pts[i].Y), 0, 0, 0);
                pl.Closed = closed && pts.Count >= 3;
                pl.Layer = layer;
                ids.Add(CadUtil.Add(tr, ms, pl));
                CadUtil.SetXData(pl, kind,
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, f.Id),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, reference),
                    new TypedValue((int)DxfCode.ExtendedDataAsciiString, use));
            }
            if (label && reference.Length > 0 && ids.Count > 0)
            {
                var c = Centroid(f.Parts[0]);
                var style = CadUtil.EnsureTextStyle(tr, db, "ARIAL");
                var mt = new MText { Location = new Point3d(c.X, c.Y, 0), Contents = reference, TextHeight = 1.5, Attachment = AttachmentPoint.MiddleCenter, Layer = layer, TextStyleId = style };
                CadUtil.Add(tr, ms, mt);
            }
            return ids;
        }

        static bool Same(XYZ a, XYZ b) => Math.Abs(a.X - b.X) < 1e-6 && Math.Abs(a.Y - b.Y) < 1e-6;

        static XYZ Centroid(IList<XYZ> ring)
        {
            double a = 0, cx = 0, cy = 0;
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            {
                double cr = ring[j].X * ring[i].Y - ring[i].X * ring[j].Y;
                a += cr; cx += (ring[j].X + ring[i].X) * cr; cy += (ring[j].Y + ring[i].Y) * cr;
            }
            if (Math.Abs(a) < 1e-9) return new XYZ(ring.Average(p => p.X), ring.Average(p => p.Y), 0);
            return new XYZ(cx / (3 * a), cy / (3 * a), 0);
        }

        /// <summary>Trozos de la línea que quedan dentro del polígono (cortando por los vértices densificados).</summary>
        static List<List<XYZ>> Clip(IList<XYZ> line, IList<XYZ> zone)
        {
            var res = new List<List<XYZ>>();
            List<XYZ> cur = null;
            foreach (var p in RasterOps.Resample(line, 2))
            {
                if (SpotPlanner.PointInPolygon(zone, p.X, p.Y))
                {
                    if (cur == null) { cur = new List<XYZ>(); res.Add(cur); }
                    cur.Add(p);
                }
                else cur = null;
            }
            return res.Where(l => l.Count >= 2).Select(l => RasterOps.Simplify(l, 0.05)).ToList();
        }
    }
}
