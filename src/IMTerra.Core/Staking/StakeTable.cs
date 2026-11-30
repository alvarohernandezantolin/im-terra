using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Qué listado de replanteo es (el texto y las columnas cambian) [APP §57].</summary>
    public enum StakeTableKind
    {
        /// <summary>Puntos de un eje a un intervalo, con los singulares marcados con <c>*</c> (Replanteo de Puntos del Eje).</summary>
        AxisPoints,
        /// <summary>Puntos calculados a partir de parejas PK-desplazamiento: azimut de la perpendicular al eje y radio (Calcular Puntos por PK y Desplazamiento).</summary>
        PkOffset,
        /// <summary>Puntos cualquiera sin eje; el código es «nombre,código» (Replanteo de Puntos).</summary>
        Points,
        /// <summary>Puntos con su PK y desplazamiento respecto a un eje; el código es el nombre (Replanteo de Puntos con Respecto a Eje).</summary>
        PointsOnAxis,
        /// <summary>Líneas de la sección de un segmento, capas y transversales: como el de puntos del eje, pero el texto lleva siempre azimut y distancia (0 sin bases) [APP §61].</summary>
        SegmentLines,
        /// <summary>Vértices de plataforma, cunetas y taludes: cota de rasante, del terreno, cota roja y pendiente [APP §57, §61].</summary>
        SegmentPlatform
    }

    /// <summary>Fila de un listado de replanteo.</summary>
    public sealed class StakeRow
    {
        public string Name = "";
        public double Pk, Offset, X, Y;
        /// <summary>NaN si no hay cota (el texto escribe 0.000, como el programa de referencia).</summary>
        public double Z = double.NaN;
        /// <summary>Azimut de la perpendicular al eje y radio del eje (solo <see cref="StakeTableKind.PkOffset"/>).</summary>
        public double Azimuth, Radius;
        public string Code = "";
        public bool Singular;
        /// <summary>Cota del terreno (NaN si no la hay) y pendiente en % del tramo hacia el eje, positiva si cae hacia fuera (solo <see cref="StakeTableKind.SegmentPlatform"/>).</summary>
        public double GroundZ = double.NaN, Slope;
        /// <summary>Azimut y distancia desde las bases; null si el listado no lleva bases.</summary>
        public StakeReading Reading;
    }

    /// <summary>Listado de replanteo: filas, bases con las que se calcularon y avisos (spec 027a, RF-9).</summary>
    public sealed class StakeTable
    {
        public StakeTableKind Kind;
        /// <summary>Estación, referencia y método; null si el listado va solo con coordenadas.</summary>
        public StakeFrame Frame;
        public AngleUnit Unit = AngleUnit.Gon;
        public readonly List<StakeRow> Rows = new List<StakeRow>();
        public readonly List<string> Warnings = new List<string>();

        public bool HasFrame { get { return Frame != null; } }

        /// <summary>Tabla de los puntos dados con las lecturas de <paramref name="frame"/> (null: solo coordenadas).</summary>
        public static StakeTable FromPoints(StakeTableKind kind, StakeFrame frame, IEnumerable<StakePoint> pts)
        {
            var t = new StakeTable { Kind = kind, Frame = frame };
            foreach (var p in pts)
            {
                var r = new StakeRow { Name = p.Name ?? "", Pk = p.Pk, Offset = p.Offset, X = p.X, Y = p.Y, Z = p.Z, Azimuth = p.Azimuth, Radius = p.Radius, Singular = p.Singular };
                switch (kind)
                {
                    case StakeTableKind.Points:
                        r.Pk = 0; r.Offset = 0;
                        r.Code = string.IsNullOrEmpty(p.Code) ? r.Name : r.Name + "," + p.Code;
                        break;
                    case StakeTableKind.PointsOnAxis: r.Code = r.Name; break;
                    default: r.Code = p.Singular && kind == StakeTableKind.AxisPoints ? "*" : (kind == StakeTableKind.PkOffset ? p.Code : ""); break;
                }
                if (frame != null) r.Reading = frame.Read(p.X, p.Y);
                t.Rows.Add(r);
            }
            return t;
        }
    }
}
