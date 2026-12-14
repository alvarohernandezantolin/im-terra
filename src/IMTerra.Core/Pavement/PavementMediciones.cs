using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Medidas de una sección de firme en un P.K. (anchos en horizontal y superficie del firme), base de «Mediciones de Firmes».</summary>
    public sealed class MedicionesSection
    {
        public double Pk;
        /// <summary>Suma de los vectores de carril de los dos lados (con el sobreancho), m.</summary>
        public double CalzadaWidth;
        /// <summary>Ancho del arcén de cada lado, m.</summary>
        public double ShoulderLeft, ShoulderRight;
        /// <summary>Hay línea de separación calzada–arcén a cada lado (carril y arcén contiguos).</summary>
        public bool BandLeft, BandRight;
        /// <summary>Superficie de la sección del firme (suma de capas, o el firme completo si no hay capas), m².</summary>
        public double FirmArea;
    }

    /// <summary>Una fila de tramo (P.K. → P.K. siguiente) del listado y su acumulado. Las celdas vacías de el programa de referencia valen NaN en <see cref="Tramo"/>.</summary>
    public sealed class MedicionesRow
    {
        public double Pk, Distance;
        /// <summary>L.B.I.I., L.B.I.D., L.B.E.I., L.B.E.D., S.CALZADA, S.ARCÉN I., S.ARCÉN D., VOL.FIRME del tramo.</summary>
        public double[] Tramo = new double[8];
        /// <summary>Acumulado hasta el final de este tramo.</summary>
        public double[] Acc = new double[8];
    }

    public sealed class MedicionesResult
    {
        public readonly List<MedicionesRow> Rows = new List<MedicionesRow>();
        /// <summary>Totales (el acumulado del último tramo).</summary>
        public double[] Totals = new double[8];
    }

    /// <summary>
    /// «Mediciones de Firmes» (spec 032b2, RF-1 a RF-5; <c>Funciones_probadas.md</c> §50): por tramo, longitud de bandas, superficies de calzada y arcén y volumen de firme.
    /// Calzada = ancho horizontal de los carriles × distancia al P.K. siguiente; el último P.K. no tiene tramo y el último tramo deja vacías las celdas de superficie
    /// (el acumulado sí las cuenta), como el programa de referencia. El volumen de firme es la suma de las superficies de las capas × distancia (diferencia declarada con el programa de referencia, D-2).
    /// </summary>
    public static class PavementMediciones
    {
        public static readonly string[] ColumnNames = { "L.B.I.I.", "L.B.I.D.", "L.B.E.I.", "L.B.E.D.", "S.CALZADA", "S.ARCÉN I.", "S.ARCÉN D.", "VOL.FIRME" };

        /// <summary>Medidas de la sección de un P.K. (sin terreno).</summary>
        public static MedicionesSection Section(TypicalSection sec, double pk, double z0, double leftPercent, double rightPercent, double leftWidening, double rightWidening)
        {
            if (sec == null) throw new ArgumentException("falta la sección");
            var m = new MedicionesSection { Pk = pk };
            double total = 0;
            foreach (int s in new[] { -1, 1 })
            {
                var v = s < 0 ? sec.Left : sec.Right;
                double widening = s < 0 ? leftWidening : rightWidening;
                int lastLane = -1;
                for (int i = 0; i < v.Count; i++) if (v[i].Kind == PlatformKind.Lane) lastLane = i;
                double shoulder = 0; bool lane = false, shoulderThere = false;
                for (int i = 0; i < v.Count; i++)
                {
                    double dx = v[i].Dx + (i == lastLane ? widening : 0);
                    total += dx;
                    if (v[i].Kind == PlatformKind.Lane) { m.CalzadaWidth += dx; lane = true; }
                    else if (v[i].Kind == PlatformKind.Shoulder) { shoulder += dx; shoulderThere = true; }
                }
                if (s < 0) { m.ShoulderLeft = shoulder; m.BandLeft = lane && shoulderThere; }
                else { m.ShoulderRight = shoulder; m.BandRight = lane && shoulderThere; }
            }
            if (sec.Left.Concat(sec.Right).Any(x => x.Layers.Count > 0))
                m.FirmArea = PavementGeometry.Build(sec, pk, z0, leftPercent, rightPercent, leftWidening, rightWidening).Layers.Sum(l => l.Area);
            else
                m.FirmArea = sec.FirmThickness * (total + sec.FirmRatio * sec.FirmThickness); // trapecio del firme completo con el talud en los dos bordes
            return m;
        }

        /// <summary>Tabla de mediciones de una lista de P.K. (ordenados, ≥ 2): una fila por tramo, sin fila para el último P.K.</summary>
        public static MedicionesResult Build(IList<double> pks, Func<double, MedicionesSection> sectionAt, double volumeFactor = 1)
        {
            if (pks == null || pks.Count < 2) throw new ArgumentException("hacen falta al menos dos P.K.");
            if (sectionAt == null) throw new ArgumentException("falta la sección");
            if (!(volumeFactor >= 0) || double.IsInfinity(volumeFactor)) throw new ArgumentException("El factor de volumen no puede ser negativo.");
            var res = new MedicionesResult();
            var acc = new double[8];
            for (int i = 0; i + 1 < pks.Count; i++)
            {
                double d = Math.Round(pks[i + 1], 3) - Math.Round(pks[i], 3); // el programa de referencia calcula con los P.K. redondeados al milímetro (§50)
                var s = sectionAt(pks[i]);
                var t = new[]
                {
                    0.0, 0.0,                                  // sin mediana en el modelo (D-3)
                    s.BandLeft ? d : 0, s.BandRight ? d : 0,
                    s.CalzadaWidth * d, s.ShoulderLeft * d, s.ShoulderRight * d,
                    s.FirmArea * d * volumeFactor // factor de volumen (spec 032b2, D-5)
                };
                for (int c = 0; c < 8; c++) acc[c] += t[c];
                var row = new MedicionesRow { Pk = pks[i], Distance = d };
                for (int c = 0; c < 8; c++) { row.Tramo[c] = t[c]; row.Acc[c] = acc[c]; }
                if (i + 2 == pks.Count) for (int c = 0; c < 7; c++) row.Tramo[c] = double.NaN; // último tramo: celdas vacías salvo el volumen (§50)
                res.Rows.Add(row);
            }
            res.Totals = (double[])acc.Clone();
            return res;
        }
    }
}
