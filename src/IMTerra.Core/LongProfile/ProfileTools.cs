using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Datos del cuadro «Propiedades» de un perfil (spec 064b, RF-2).</summary>
    public sealed class ProfileProperties
    {
        public double PkStart, PkEnd, Length, ZStart, ZEnd, ZMin, ZMax, ZMean;
    }

    /// <summary>Qué se rotula en cada punto proyectado sobre el perfil (cuadro «Proyectar Puntos sobre Longitudinal»).</summary>
    public sealed class ProfilePointsOptions
    {
        public bool Number = true, Offset = true, Elevation = true, Code;
    }

    /// <summary>Un punto proyectado sobre el perfil: PK y desplazamiento sobre el eje, cota, posición en el dibujo del perfil y texto de la marca.</summary>
    public sealed class ProfilePointMark
    {
        public string Name, Code, Text;
        public double Pk, Offset, Z, X, Y;
        /// <summary>Fuera del perfil en PK, en la prolongación del eje o por debajo del plano de comparación (P-5).</summary>
        public bool Exterior;
    }

    /// <summary>Un punto designado sobre el perfil, llevado a planta.</summary>
    public sealed class ProfilePlanPoint
    {
        public double Pk, Offset, X, Y, Z;
    }

    /// <summary>Cuadro «Rotular Puntos en Perfil».</summary>
    public sealed class ProfileLabelOptions
    {
        public bool Pk = true, Elevation = true, Prefix = true;
        public int Decimals = 2;
    }

    /// <summary>
    /// Cálculos de las órdenes sobre el perfil dibujado (spec 064b, RF-2 a RF-6; §85): propiedades, proyección de puntos y polilíneas al perfil, del perfil a
    /// planta, rótulos, bloques y textos. El perfil está en el dibujo con su <see cref="ProfileFrame"/> (x = origen + PK − PK₀, y = origen + (cota − plano)·exageración).
    /// </summary>
    public static class ProfileTools
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>PK, longitud y cotas inicial, final, mínima, máxima y media = (mín + máx)/2, como el programa de referencia.</summary>
        public static ProfileProperties Properties(IList<LonPoint> pts)
        {
            if (pts == null || pts.Count == 0) throw new ArgumentException("El perfil no tiene vértices.");
            var p = new ProfileProperties
            {
                PkStart = pts[0].Pk, PkEnd = pts[pts.Count - 1].Pk, ZStart = pts[0].Elevation, ZEnd = pts[pts.Count - 1].Elevation,
                ZMin = pts.Min(q => q.Elevation), ZMax = pts.Max(q => q.Elevation)
            };
            p.Length = p.PkEnd - p.PkStart;
            p.ZMean = (p.ZMin + p.ZMax) / 2;
            return p;
        }

        /// <summary>Filas del cuadro «Propiedades».</summary>
        public static List<string[]> PropertyRows(ProfileProperties p)
        {
            Func<double, string> F = v => v.ToString("0.000", Inv);
            return new List<string[]>
            {
                new[] { "P.K. inicial", F(p.PkStart) }, new[] { "P.K. final", F(p.PkEnd) }, new[] { "Longitud", F(p.Length) },
                new[] { "Cota inicial", F(p.ZStart) }, new[] { "Cota final", F(p.ZEnd) }, new[] { "Cota mínima", F(p.ZMin) },
                new[] { "Cota máxima", F(p.ZMax) }, new[] { "Cota media", F(p.ZMean) }
            };
        }

        /// <summary>
        /// Proyecta los puntos sobre el eje y los sitúa en el perfil: PK y desplazamiento (negativo a la izquierda), cota del punto, posición (x, y) en el
        /// dibujo y el texto de la marca: número, «D:» desplazamiento, código y «Z:» cota, en líneas (<c>\P</c>), según las opciones. Los puntos sin cota se omiten.
        /// </summary>
        public static List<ProfilePointMark> ProjectPoints(PlanAxis axis, ProfileFrame f, double pkEnd, IList<PointRecord> points, ProfilePointsOptions o)
        {
            var res = new List<ProfilePointMark>();
            foreach (var p in points ?? new List<PointRecord>())
            {
                if (!p.HasZ) continue;
                var ap = AxisQuery.Project(axis, p.X, p.Y);
                double x, y; f.ToDrawing(ap.Pk, p.Z, out x, out y);
                var m = new ProfilePointMark { Name = p.Name ?? "", Code = p.Code ?? "", Pk = ap.Pk, Offset = ap.Offset, Z = p.Z, X = x, Y = y };
                m.Exterior = ap.Excess != 0 || ap.Pk < f.Pk0 - 1e-9 || ap.Pk > pkEnd + 1e-9 || p.Z < f.Datum - 1e-9;
                var lines = new List<string>();
                if (o.Number) lines.Add(m.Name);
                if (o.Offset) lines.Add("D:" + m.Offset.ToString("0.000", Inv));
                if (o.Code) lines.Add(m.Code);
                if (o.Elevation) lines.Add("Z:" + m.Z.ToString("0.000", Inv));
                m.Text = string.Join("\\P", lines);
                res.Add(m);
            }
            return res;
        }

        /// <summary>Una polilínea 3D en el perfil: un vértice por vértice (PK proyectado y cota). Los que caen fuera del perfil o en la prolongación del eje se omiten.</summary>
        public static List<XYZ> ProjectPolyline(PlanAxis axis, ProfileFrame f, double pkEnd, IList<XYZ> vertices)
        {
            var res = new List<XYZ>();
            foreach (var v in vertices)
            {
                var ap = AxisQuery.Project(axis, v.X, v.Y);
                if (ap.Excess != 0 || ap.Pk < f.Pk0 - 1e-9 || ap.Pk > pkEnd + 1e-9) continue;
                double x, y; f.ToDrawing(ap.Pk, v.Z, out x, out y);
                res.Add(new XYZ(x, y, 0));
            }
            return res;
        }

        /// <summary>Un punto designado en el perfil, en planta: su PK y su cota, y X, Y del eje en ese PK (desplazamiento 0).</summary>
        public static ProfilePlanPoint PlanPoint(PlanAxis axis, ProfileFrame f, double x, double y)
        {
            double pk, z; f.FromDrawing(x, y, out pk, out z);
            var ap = AxisQuery.PointAt(axis, pk);
            return new ProfilePlanPoint { Pk = pk, Offset = 0, X = ap.X, Y = ap.Y, Z = z };
        }

        /// <summary>El listado «Puntos» de <i>Proyectar Puntos en Planta</i>: P.K., RET, Coord. X, Coord. Y y Coord. Z.</summary>
        public static ListingTable PlanTable(IList<ProfilePlanPoint> pts)
        {
            var t = new ListingTable("Puntos");
            foreach (string h in new[] { "P.K.", "RET", "Coord. X", "Coord. Y", "Coord. Z" }) t.Columns.Add(new ListingColumn(h, ListingAlign.Right, 3));
            foreach (var p in pts) t.AddRow(p.Pk, p.Offset, p.X, p.Y, p.Z);
            return t;
        }

        /// <summary><i>Proyectar Longitudinal en Planta</i>: un vértice por vértice del perfil, en X, Y del eje en su PK y con su cota.</summary>
        public static List<XYZ> PlanPolyline(PlanAxis axis, IList<LonPoint> pts)
        {
            return pts.Select(p => { var ap = AxisQuery.PointAt(axis, p.Pk); return new XYZ(ap.X, ap.Y, p.Elevation); }).ToList();
        }

        /// <summary>Textos de <i>Rotular P.K. y Cota</i> del punto designado (x, y del perfil): «PK 265.48» y «Cota 1235.70», con la cota del punto, como el programa de referencia.</summary>
        public static List<string> LabelTexts(ProfileFrame f, double x, double y, ProfileLabelOptions o)
        {
            double pk, z; f.FromDrawing(x, y, out pk, out z);
            string fmt = "0." + new string('0', Math.Max(0, Math.Min(6, o.Decimals)));
            if (o.Decimals <= 0) fmt = "0";
            var res = new List<string>();
            if (o.Pk) res.Add((o.Prefix ? "PK " : "") + pk.ToString(fmt, Inv));
            if (o.Elevation) res.Add((o.Prefix ? "Cota " : "") + z.ToString(fmt, Inv));
            return res;
        }

        /// <summary>
        /// <i>Insertar Bloques</i>: el bloque va en el PK designado (x), a la cota del terreno + <paramref name="height"/>; el texto, vertical, 5 alturas de texto
        /// por debajo del bloque (<paramref name="textAt"/>, punto de alineación centrado).
        /// </summary>
        public static XYZ BlockAt(ProfileFrame f, IList<LonPoint> terrain, double x, double height, double textHeight, out XYZ textAt)
        {
            double pk, z0; f.FromDrawing(x, f.OriginY, out pk, out z0);
            double zt = LonCompare.ElevationAt(terrain, pk);
            if (double.IsNaN(zt)) throw new ArgumentException("El punto está fuera del perfil.");
            double bx, by; f.ToDrawing(pk, zt + height, out bx, out by);
            textAt = new XYZ(bx, by - 5 * textHeight, 0);
            return new XYZ(bx, by, 0);
        }

        /// <summary><i>Insertar Textos</i>: punto medio entre los dos puntos y la distancia entre ellos (anchura del MText).</summary>
        public static XYZ TextBetween(XYZ a, XYZ b, out double width)
        {
            width = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            return new XYZ((a.X + b.X) / 2, (a.Y + b.Y) / 2, 0);
        }
    }
}
