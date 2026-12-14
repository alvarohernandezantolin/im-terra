using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Método de cálculo del volumen entre dos PK (spec 039, RF-2).</summary>
    public enum SegmentVolumeMethod { AverageAreas, Prismatoid }

    /// <summary>Opciones de la cubicación de un segmento (spec 039): método, volúmenes de partida y opciones de las áreas (factores y superficie mínima).</summary>
    public sealed class CubicationOptions
    {
        public SegmentVolumeMethod Method = SegmentVolumeMethod.AverageAreas;
        /// <summary>Volúmenes acumulados de partida de desmonte, terraplén y tierra vegetal en el primer PK (m³); se suman al resultado.</summary>
        public double InitialCut, InitialFill, InitialTopsoil;
        public AreaOptions Area = new AreaOptions();
    }

    /// <summary>Una columna de la cubicación en sus tres formas: a la izquierda del eje, a la derecha y total.</summary>
    public sealed class SidedValue
    {
        public double Left, Right, Total;
        public void Add(SidedValue o) { Left += o.Left; Right += o.Right; Total += o.Total; }
        public void SetSum(double left, double right) { Left = left; Right = right; Total = left + right; }
    }

    /// <summary>Fila de la cubicación de un PK: superficies del PK, volumen del tramo que acaba en él y volumen acumulado hasta él (spec 039, RF-2 a RF-5).</summary>
    public sealed class CubicationRow
    {
        public double Pk, Distance;
        /// <summary>Superficies del PK (m²): desmonte, terraplén y tierra vegetal; esta última también bajo el desmonte y bajo el terraplén.</summary>
        public SidedValue SupCut = new SidedValue(), SupFill = new SidedValue(), SupVeg = new SidedValue(), SupVegCut = new SidedValue(), SupVegFill = new SidedValue();
        /// <summary>Volumen del tramo anterior (m³) y volumen acumulado hasta el PK, incluidos los de partida en el total.</summary>
        public SidedValue VolCut = new SidedValue(), VolFill = new SidedValue(), VolVeg = new SidedValue(), VolVegCut = new SidedValue(), VolVegFill = new SidedValue();
        public SidedValue AccCut = new SidedValue(), AccFill = new SidedValue(), AccVeg = new SidedValue();
        /// <summary>Superficie de desbroce del tramo anterior (m²) y su parte bajo el desmonte y bajo el terraplén.</summary>
        public double Clearing, ClearingCut, ClearingFill, ClearingLeft, ClearingRight;
    }

    /// <summary>Resultado de la cubicación de un segmento: filas por PK y totales (spec 039).</summary>
    public sealed class CubicationResult
    {
        public readonly List<CubicationRow> Rows = new List<CubicationRow>();
        public SidedValue TotalCut = new SidedValue(), TotalFill = new SidedValue(), TotalVeg = new SidedValue();
        public double TotalVegCut, TotalVegFill;
        public double Clearing, ClearingCut, ClearingFill, ClearingLeft, ClearingRight;
        public double Net { get { return TotalCut.Total - TotalFill.Total; } }
        public double NetLeft { get { return TotalCut.Left - TotalFill.Left; } }
        public double NetRight { get { return TotalCut.Right - TotalFill.Right; } }
    }

    /// <summary>Cubicación de un segmento a partir de las áreas por PK (spec 039, RF-1 a RF-5).</summary>
    public static class CubicationCalc
    {
        /// <summary>Volumen entre dos PK separados L con superficies s1 y s2: áreas medias <c>L·(s1+s2)/2</c> o prismatoide <c>L/3·(s1+s2+√(s1·s2))</c> [APP §54].</summary>
        public static double Volume(double length, double s1, double s2, SegmentVolumeMethod method)
        {
            if (method == SegmentVolumeMethod.Prismatoid) return length / 3 * (s1 + s2 + Math.Sqrt(Math.Max(0, s1 * s2)));
            return length * (s1 + s2) / 2;
        }

        static double Dist(double a, double b) { return Math.Round(b, 3) - Math.Round(a, 3); }

        /// <summary>Cubicación desde los perfiles de proyecto de cada PK (uno por PK).</summary>
        public static CubicationResult Build(IList<double> pks, IList<ProjectProfile> profiles, CubicationOptions o, double earth, double transit, double topsoil)
        {
            if (pks == null || pks.Count < 2) throw new ArgumentException("Hacen falta al menos dos P.K.");
            if (profiles == null || profiles.Count != pks.Count) throw new ArgumentException("Debe haber un perfil de proyecto por P.K.");
            o = o ?? new CubicationOptions();
            var areas = profiles.Select(p => AreaMeasure.Measure(p, o.Area, earth, transit, topsoil)).ToList();
            return Build(pks, areas, o, topsoil);
        }

        /// <summary>Cubicación desde las áreas ya medidas de cada PK; <paramref name="topsoil"/> es el espesor de tierra vegetal (m).</summary>
        public static CubicationResult Build(IList<double> pks, IList<ProfileAreas> areas, CubicationOptions o, double topsoil)
        {
            if (pks == null || pks.Count < 2) throw new ArgumentException("Hacen falta al menos dos P.K.");
            if (areas == null || areas.Count != pks.Count) throw new ArgumentException("Debe haber unas áreas por P.K.");
            if (!(topsoil >= 0)) throw new ArgumentException("El espesor de tierra vegetal no puede ser negativo.");
            o = o ?? new CubicationOptions();
            var res = new CubicationResult();
            var acc = new CubicationRow(); // acumulados sin los volúmenes de partida
            for (int i = 0; i < pks.Count; i++)
            {
                var a = areas[i];
                var row = new CubicationRow { Pk = pks[i] };
                row.SupCut.SetSum(a.CutLeft, a.CutRight);
                row.SupFill.SetSum(a.FillLeft, a.FillRight);
                row.SupVeg.SetSum(topsoil * a.PlanLeft, topsoil * a.PlanRight);
                row.SupVegFill.SetSum(topsoil * a.FillBaseLeft, topsoil * a.FillBaseRight);
                row.SupVegCut.SetSum(topsoil * (a.PlanLeft - a.FillBaseLeft), topsoil * (a.PlanRight - a.FillBaseRight));
                if (i > 0)
                {
                    var p = areas[i - 1]; var q = res.Rows[i - 1];
                    double d = Dist(pks[i - 1], pks[i]);
                    row.Distance = d;
                    Tramo(row.VolCut, q.SupCut, row.SupCut, d, o.Method);
                    Tramo(row.VolFill, q.SupFill, row.SupFill, d, o.Method);
                    Tramo(row.VolVeg, q.SupVeg, row.SupVeg, d, o.Method);
                    Tramo(row.VolVegCut, q.SupVegCut, row.SupVegCut, d, o.Method);
                    Tramo(row.VolVegFill, q.SupVegFill, row.SupVegFill, d, o.Method);
                    if (topsoil > 0)
                    {
                        row.Clearing = (p.PlanWidth + a.PlanWidth) / 2 * d;
                        row.ClearingFill = (p.FillBaseWidth + a.FillBaseWidth) / 2 * d;
                        row.ClearingCut = row.Clearing - row.ClearingFill;
                        row.ClearingLeft = (p.PlanLeft + a.PlanLeft) / 2 * d; row.ClearingRight = (p.PlanRight + a.PlanRight) / 2 * d;
                    }
                    acc.AccCut.Add(row.VolCut); acc.AccFill.Add(row.VolFill); acc.AccVeg.Add(row.VolVeg);
                    res.TotalVegCut += row.VolVegCut.Total; res.TotalVegFill += row.VolVegFill.Total;
                    res.Clearing += row.Clearing; res.ClearingCut += row.ClearingCut; res.ClearingFill += row.ClearingFill; res.ClearingLeft += row.ClearingLeft; res.ClearingRight += row.ClearingRight;
                }
                row.AccCut = Copy(acc.AccCut);
                row.AccFill = Copy(acc.AccFill);
                row.AccVeg = Copy(acc.AccVeg);
                res.Rows.Add(row);
            }
            // los volúmenes de partida se suman al total (no a los lados) y a los acumulados totales de cada fila
            foreach (var r in res.Rows) { AddInitial(r.AccCut, o.InitialCut); AddInitial(r.AccFill, o.InitialFill); AddInitial(r.AccVeg, o.InitialTopsoil); }
            var last = res.Rows[res.Rows.Count - 1];
            res.TotalCut = Copy(last.AccCut); res.TotalFill = Copy(last.AccFill); res.TotalVeg = Copy(last.AccVeg);
            return res;
        }

        // los volúmenes de partida se suman solo al total, no a los lados
        static void AddInitial(SidedValue v, double initial) { v.Total += initial; }
        static SidedValue Copy(SidedValue v) { return new SidedValue { Left = v.Left, Right = v.Right, Total = v.Total }; }

        static void Tramo(SidedValue dst, SidedValue s1, SidedValue s2, double d, SegmentVolumeMethod m)
        {
            dst.Left = Volume(d, s1.Left, s2.Left, m);
            dst.Right = Volume(d, s1.Right, s2.Right, m);
            dst.Total = Volume(d, s1.Total, s2.Total, m); // el prismatoide no es aditivo: el total sale de las superficies totales
        }
    }
}
