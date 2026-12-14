using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>Lo dibujado por una orden de Crear Puntos (spec 053).</summary>
    public class PointCreateReport
    {
        public int Points, Profiles, Contours, SimplePoints, Texts, Erased;
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// Crear Puntos (spec 053) en el dibujo: los puntos del núcleo (<see cref="PointConvert"/>, <see cref="PointEntryTable"/>) con el estilo y la capa de
    /// puntos de la configuración, las polilíneas de los perfiles y el contorno, y la conversión de atributos a texto. Todo en <b>una transacción</b>
    /// (un solo paso de deshacer) y sin cambiar la capa actual.
    /// </summary>
    public static class PointCreateService
    {
        public const string ProfileLayer = "PERTRAN-TRANS";
        public const string ContourLayer = "ROT-CONTORNO";

        /// <summary>Los puntos de IM-Terra del dibujo (para numerar y no repetir).</summary>
        public static List<EditPoint> Existing(Database db)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var l = PointService.AllEditPoints(tr, db);
                tr.Commit();
                return l;
            }
        }

        /// <summary>Dibuja los puntos nuevos y, si los hay, los perfiles en planta y el contorno.</summary>
        public static PointCreateReport Draw(Database db, EditResult points, IList<List<XYZ>> profiles, IList<XYZ> contour)
        {
            var rep = new PointCreateReport();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                if (points != null && points.Added.Count > 0)
                {
                    var ar = PointEditService.Apply(tr, db, points, AppSettings.Current.Points);
                    rep.Points = ar.Added;
                    rep.Warnings.AddRange(ar.Warnings);
                }
                var ms = CadUtil.ModelSpace(tr, db);
                if (profiles != null && profiles.Count > 0)
                {
                    CadUtil.EnsureLayer(tr, db, ProfileLayer, 7);
                    foreach (var p in profiles) { EarthworksService.AddPoly3d(tr, ms, ProfileLayer, p, false); rep.Profiles++; }
                }
                if (contour != null && contour.Count >= 3)
                {
                    CadUtil.EnsureLayer(tr, db, ContourLayer, 7);
                    EarthworksService.AddPoly3d(tr, ms, ContourLayer, contour, true);
                    rep.Contours++;
                }
                tr.Commit();
            }
            return rep;
        }

        /// <summary>Opciones del núcleo a partir de las del cuadro.</summary>
        public static AttributeTextOptions Options(AttrTextSettings s)
        {
            return new AttributeTextOptions
            {
                PointLayer = CadUtil.CleanSymbolName(s.PointLayer), NameLayer = CadUtil.CleanSymbolName(s.NameLayer),
                ZLayer = CadUtil.CleanSymbolName(s.ZLayer), CodeLayer = CadUtil.CleanSymbolName(s.CodeLayer), ErasePoints = s.ErasePoints
            };
        }

        /// <summary>
        /// Convierte los puntos dados en un punto simple (en su posición, con su cota) y un texto por atributo visible, con su posición, altura,
        /// giro, estilo, anchura, oblicuidad y alineación (D-4); si se pide, borra los puntos.
        /// </summary>
        public static PointCreateReport AttributesToText(Database db, IEnumerable<ObjectId> ids, AttributeTextOptions o)
        {
            var rep = new PointCreateReport();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, db);
                var made = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                Func<string, string> layer = name =>
                {
                    if (made.Add(name)) CadUtil.EnsureLayer(tr, db, name, AttributeText.LayerColor(o, name));
                    return CadUtil.CleanSymbolName(name);
                };
                foreach (var id in ids)
                {
                    var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (br == null || br.IsErased || !PointService.IsPoint(tr, br)) continue;
                    var dp = new DBPoint(br.Position) { Layer = layer(o.PointLayer) };
                    CadUtil.Add(tr, ms, dp);
                    rep.SimplePoints++;
                    foreach (ObjectId aid in br.AttributeCollection)
                    {
                        var at = tr.GetObject(aid, OpenMode.ForRead) as AttributeReference;
                        if (at == null || !AttributeText.MakesText(at.TextString, at.Invisible)) continue;
                        var t = new DBText
                        {
                            TextString = at.TextString,
                            Height = at.Height,
                            Rotation = at.Rotation,
                            WidthFactor = at.WidthFactor,
                            Oblique = at.Oblique,
                            TextStyleId = at.TextStyleId,
                            Normal = at.Normal,
                            Layer = layer(AttributeText.LayerFor(o, at.Tag))
                        };
                        bool left = at.HorizontalMode == TextHorizontalMode.TextLeft && at.VerticalMode == TextVerticalMode.TextBase;
                        if (left)
                        {
                            t.Position = at.Position;
                            CadUtil.Add(tr, ms, t);
                        }
                        else
                        {
                            t.HorizontalMode = at.HorizontalMode;
                            t.VerticalMode = at.VerticalMode;
                            t.Position = at.Position;
                            t.AlignmentPoint = at.AlignmentPoint;
                            CadUtil.Add(tr, ms, t);
                            var prev = HostApplicationServices.WorkingDatabase;
                            HostApplicationServices.WorkingDatabase = db;
                            try { t.AdjustAlignment(db); } finally { HostApplicationServices.WorkingDatabase = prev; }
                        }
                        rep.Texts++;
                    }
                    if (o.ErasePoints)
                    {
                        br.UpgradeOpen();
                        br.Erase();
                        rep.Erased++;
                    }
                }
                tr.Commit();
            }
            return rep;
        }
    }
}
