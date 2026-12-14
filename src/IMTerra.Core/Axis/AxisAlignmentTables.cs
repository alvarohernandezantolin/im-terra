using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>Cuadro de una unidad de curva (spec 061, RF-3): título y pares etiqueta/valor, como los atributos de <c>VERTICE3</c>/<c>VERTICE6</c> de el programa de referencia.</summary>
    public sealed class AlignmentTable
    {
        public AxisUnit Unit;
        public string Title;
        public readonly List<KeyValuePair<string, string>> Rows = new List<KeyValuePair<string, string>>();
        /// <summary>Nombre del bloque: «ITCP_VERTICE» + número de filas.</summary>
        public string BlockName { get { return AxisAlignmentTables.BlockName(Rows.Count); } }
        /// <summary>Posición de inserción (esquina superior izquierda) del cuadro.</summary>
        public double X, Y;
    }

    /// <summary>Un segmento del bloque del cuadro.</summary>
    public sealed class TableSegment { public double X1, Y1, X2, Y2; }

    /// <summary>Definición de un atributo del bloque: etiqueta, punto, alineación y texto por defecto.</summary>
    public sealed class TableAttribute
    {
        public string Tag;
        public double X, Y;
        /// <summary>0 izquierda, 1 centro, 2 derecha.</summary>
        public int HAlign;
    }

    /// <summary>
    /// Cuadros de «Rotular Alineaciones» estilo REF (spec 061, RF-3; §77.3): contenido de cada cuadro por tipo de unidad, geometría del bloque y
    /// colocación sobre el dibujo.
    /// </summary>
    public static class AxisAlignmentTables
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public const double Width = 20, TitleHeight = 2, RowHeight = 2, TextHeight = 1;

        public static string BlockName(int rows) { return "ITCP_VERTICE" + rows; }
        public static double BlockHeight(int rows) { return 1 + TitleHeight + RowHeight * rows; }

        static string F(double v) { return Math.Round(v, 3).ToString("0.000", Inv).Replace("-0.000", "0.000"); }

        /// <summary>Los cuadros del eje, uno por unidad de curva y en orden. <paramref name="pointX"/>/<paramref name="pointY"/> sitúan el primero.</summary>
        public static List<AlignmentTable> Of(PlanAxis axis, double pointX, double pointY)
        {
            var units = AxisUnits.Of(axis);
            var res = new List<AlignmentTable>();
            foreach (var u in units) res.Add(Table(u));
            Place(axis, res, pointX, pointY);
            return res;
        }

        public static AlignmentTable Table(AxisUnit u)
        {
            var t = new AlignmentTable { Unit = u };
            Action<string, double> add = (k, v) => t.Rows.Add(new KeyValuePair<string, string>(k, F(v)));
            double r = Math.Abs(u.Radius);
            switch (u.Kind)
            {
                case AxisUnitKind.Circular:
                    t.Title = "Curva Circular";
                    add("Radio=", r); add("Longitud=", u.ArcLength); add("Tangente=", u.ArcTangent);
                    break;
                case AxisUnitKind.CircularClothoid:
                    t.Title = "Circular-Clotoide";
                    add("Long.Total=", u.ArcLength + u.ExitLength); add("Radio=", r); add("Long.Cir.=", u.ArcLength); add("Tang.Cir=", u.ArcTangent);
                    add("Parametro=", u.Exit.ClothoidA); add("Long.Clot=", u.ExitLength);
                    break;
                case AxisUnitKind.ClothoidCircular:
                    t.Title = "Clotoide-Circular";
                    add("Long.Total=", u.EntryLength + u.ArcLength); add("Parametro=", u.Entry.ClothoidA); add("Long.Clot=", u.EntryLength);
                    add("Radio=", r); add("Long.Cir.=", u.ArcLength); add("Tang.Cir=", u.Turn < 0 ? -u.ArcTangent : u.ArcTangent);
                    break;
                case AxisUnitKind.ClothoidCircularClothoid:
                    // sin oráculo (D-2): los mismos pares con las dos clotoides
                    t.Title = u.Entry.ClothoidA == u.Exit.ClothoidA ? "Clotoide-Circular-Clotoide" : "Clotoide-Circular-Clotoide Asimetrica";
                    add("Long.Total=", u.EntryLength + u.ArcLength + u.ExitLength); add("Radio=", r); add("Long.Cir.=", u.ArcLength); add("Tang.Cir=", u.ArcTangent);
                    add("Parametro E=", u.Entry.ClothoidA); add("Long.Clot E=", u.EntryLength); add("Parametro S=", u.Exit.ClothoidA); add("Long.Clot S=", u.ExitLength);
                    break;
                default:
                    t.Title = "Clotoide";
                    add("Long.Total=", u.Length); add("Radio=", r);
                    break;
            }
            return t;
        }

        /// <summary>Geometría del bloque de un cuadro de <paramref name="rows"/> filas: rectángulo de 20 de ancho con una franja de título de 2 y filas de 2.</summary>
        public static List<TableSegment> BlockSegments(int rows)
        {
            double h = BlockHeight(rows);
            return new List<TableSegment>
            {
                new TableSegment { X1 = 0, Y1 = 0, X2 = Width, Y2 = 0 },
                new TableSegment { X1 = Width, Y1 = -TitleHeight, X2 = 0, Y2 = -TitleHeight },
                new TableSegment { X1 = 0, Y1 = -TitleHeight, X2 = 0, Y2 = 0 },
                new TableSegment { X1 = 0, Y1 = -TitleHeight, X2 = 0, Y2 = -h },
                new TableSegment { X1 = 0, Y1 = -h, X2 = Width, Y2 = -h },
                new TableSegment { X1 = Width, Y1 = 0, X2 = Width, Y2 = -h }
            };
        }

        /// <summary>Atributos del bloque: título centrado, y por fila la etiqueta a 0,25 del borde y el valor a 0,25 del borde derecho, alineado a la derecha.</summary>
        public static List<TableAttribute> BlockAttributes(int rows)
        {
            var res = new List<TableAttribute> { new TableAttribute { Tag = "T", X = Width / 2, Y = -1.5, HAlign = 1 } };
            for (int i = 1; i <= rows; i++)
            {
                double y = -(TitleHeight + RowHeight * i);
                res.Add(new TableAttribute { Tag = "C" + i, X = 0.25, Y = y, HAlign = 0 });
                res.Add(new TableAttribute { Tag = "V" + i, X = Width - 0.25, Y = y, HAlign = 2 });
            }
            return res;
        }

        /// <summary>
        /// Coloca los cuadros: el de la primera unidad en el punto indicado; los demás con su centro a la misma distancia del eje que el punto
        /// (separación), hacia el lado exterior de cada curva, desde el punto medio de su arco (§77.3).
        /// </summary>
        public static void Place(PlanAxis axis, List<AlignmentTable> tables, double pointX, double pointY)
        {
            if (tables.Count == 0) return;
            double d = Math.Abs(AxisQuery.Project(axis, pointX, pointY).Offset);
            for (int i = 0; i < tables.Count; i++)
            {
                var t = tables[i]; var u = t.Unit;
                if (i == 0) { t.X = pointX; t.Y = pointY; continue; }
                double th = AxisMath.GonToRad(u.MidAzimuth);
                // exterior de la curva: a la izquierda si gira a derechas y viceversa
                double nx = u.Turn > 0 ? -Math.Cos(th) : Math.Cos(th), ny = u.Turn > 0 ? Math.Sin(th) : -Math.Sin(th);
                double cx = u.MidX + nx * d, cy = u.MidY + ny * d;
                t.X = cx - Width / 2; t.Y = cy + BlockHeight(t.Rows.Count) / 2;
            }
        }
    }
}
