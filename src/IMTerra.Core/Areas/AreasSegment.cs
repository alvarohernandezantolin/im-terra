using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones de las mediciones de áreas de un segmento (spec 038, RF-12).</summary>
    public sealed class AreasSegmentOptions
    {
        /// <summary>P.K. inicial y final (0 o menor en el final = el final del eje), intervalo (m) y puntos singulares, como en las mediciones de firmes.</summary>
        public double PkStart, PkEnd;
        public double Interval = 5;
        public bool Singular = true;
        /// <summary>Factores de desmonte y terraplén y superficie mínima de las áreas.</summary>
        public AreaOptions Area = new AreaOptions();
        /// <summary>Mide Transversales con la subrasante en vez de la rasante.</summary>
        public bool Subgrade;
    }

    /// <summary>PK y perfiles de proyecto de un segmento, con los avisos del cálculo.</summary>
    public sealed class AreasProfiles
    {
        public List<double> Pks = new List<double>();
        public List<ProjectProfile> Profiles = new List<ProjectProfile>();
        public readonly List<string> Warnings = new List<string>();
        public TypicalSection Section;
    }

    /// <summary>Mediciones de áreas de un segmento propio: eje, rasante, sección tipo (<c>.ITSEC</c>) y transversales del terreno (<c>.TRA</c>) (spec 038, RF-1 y RF-12).</summary>
    public static class AreasSegment
    {
        public const string NoTerrain = "El segmento no tiene transversales del terreno (.TRA); genérelas antes con ITTRAGENERAR.";
        const int MaxWarnings = 200;

        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        /// <summary>Terreno de un PK: el perfil del .TRA en ese PK o, si no lo hay, la interpolación entre los dos vecinos (con aviso).</summary>
        public static List<TraPoint> TerrainAt(TraDocument tra, double pk, List<string> warnings)
        {
            if (tra == null || tra.Profiles.Count == 0) throw new InvalidOperationException(NoTerrain);
            var ps = tra.Profiles.OrderBy(p => p.Pk).ToList();
            var exact = ps.FirstOrDefault(p => Math.Abs(p.Pk - pk) < 1e-3);
            if (exact != null) return exact.Points.ToList();
            int hi = ps.FindIndex(p => p.Pk > pk);
            if (hi <= 0) throw new InvalidOperationException("Las transversales del terreno no cubren el P.K. " + F(pk) + " (van de " + F(ps[0].Pk) + " a " + F(ps[ps.Count - 1].Pk) + ").");
            var a = ps[hi - 1]; var b = ps[hi];
            double t = (pk - a.Pk) / (b.Pk - a.Pk);
            var offsets = a.Points.Select(p => p.Offset).Concat(b.Points.Select(p => p.Offset)).Distinct().OrderBy(x => x).ToList();
            var la = a.Points.Select(p => new[] { p.Offset, p.Elevation }).OrderBy(p => p[0]).ToList();
            var lb = b.Points.Select(p => new[] { p.Offset, p.Elevation }).OrderBy(p => p[0]).ToList();
            if (warnings != null && warnings.Count < MaxWarnings) warnings.Add("PK " + F(pk) + ": no hay transversal del terreno; se interpola entre el " + F(a.Pk) + " y el " + F(b.Pk));
            return offsets.Select(o => new TraPoint { Offset = o, Elevation = AreaMeasure.ZAt(la, o) + (AreaMeasure.ZAt(lb, o) - AreaMeasure.ZAt(la, o)) * t }).ToList();
        }

        /// <summary>Lista de PK y perfil de proyecto de cada uno. Sin terreno (<paramref name="needTerrain"/> falso) los perfiles solo llevan la plataforma.</summary>
        public static AreasProfiles Build(SegmentData d, AreasSegmentOptions o, bool needTerrain)
        {
            o = o ?? new AreasSegmentOptions();
            if (d == null) throw new ArgumentException("Falta el segmento.");
            if (d.Axis == null) throw new InvalidOperationException(SegmentReport.NoAxis);
            if (d.Grade == null) throw new InvalidOperationException("El segmento no tiene rasante.");
            if (d.Section == null) throw new InvalidOperationException("El segmento no tiene sección tipo (.ITSEC).");
            if (needTerrain && (d.Tra == null || d.Tra.Profiles.Count == 0)) throw new InvalidOperationException(NoTerrain);
            return At(d, PavementSegment.Pks(d, new PavementSegmentOptions { PkStart = o.PkStart, PkEnd = o.PkEnd, Interval = o.Interval, Singular = o.Singular }), needTerrain);
        }

        /// <summary>Los perfiles de proyecto del segmento en unos P.K. dados (los listados de replanteo de la spec 027b eligen los suyos).</summary>
        public static AreasProfiles At(SegmentData d, List<double> pks, bool needTerrain)
        {
            if (d == null) throw new ArgumentException("Falta el segmento.");
            if (d.Axis == null) throw new InvalidOperationException(SegmentReport.NoAxis);
            if (d.Grade == null) throw new InvalidOperationException("El segmento no tiene rasante.");
            if (d.Section == null) throw new InvalidOperationException("El segmento no tiene sección tipo (.ITSEC).");
            if (needTerrain && (d.Tra == null || d.Tra.Profiles.Count == 0)) throw new InvalidOperationException(NoTerrain);
            var res = new AreasProfiles { Section = d.Section };
            res.Pks = pks;
            var sp = new SectionParameters { Per = d.Per, Sob = d.Sob };
            foreach (double pk in res.Pks)
            {
                double z = GradeQuery.ElevationAt(d.Grade, pk);
                if (double.IsNaN(z)) throw new InvalidOperationException("La rasante no cubre el P.K. " + F(pk) + ".");
                List<TraPoint> terrain = needTerrain ? TerrainAt(d.Tra, pk, res.Warnings) : new List<TraPoint>();
                var p = ProjectProfile.FromSection(d.Section, pk, z, sp.LeftPercent(pk), sp.RightPercent(pk), sp.LeftWidening(pk), sp.RightWidening(pk), terrain);
                res.Profiles.Add(p);
            }
            return res;
        }

        /// <summary>Listado de Áreas del segmento.</summary>
        public static AreasResult Areas(SegmentData d, AreasSegmentOptions o, out AreasProfiles info)
        {
            o = o ?? new AreasSegmentOptions();
            info = Build(d, o, true);
            var s = d.Section;
            return AreasTables.Areas(info.Pks, info.Profiles, o.Area, s.EarthThickness, s.TransitThickness, s.TopsoilThickness);
        }

        /// <summary>Mediciones de Plataforma del segmento; <paramref name="include"/> elige los vectores por nombre (null = todos).</summary>
        public static TramoTable Platform(SegmentData d, AreasSegmentOptions o, bool developed, Func<string, bool> include, out AreasProfiles info)
        {
            o = o ?? new AreasSegmentOptions();
            info = Build(d, o, false);
            return AreasTables.Platform(info.Pks, info.Profiles, developed, include);
        }

        /// <summary>Mediciones de Transversales del segmento.</summary>
        public static TramoTable Transversals(SegmentData d, AreasSegmentOptions o, AreaCalc calc, out AreasProfiles info)
        {
            o = o ?? new AreasSegmentOptions();
            info = Build(d, o, true);
            return AreasTables.Transversals(info.Pks, info.Profiles, calc, !o.Subgrade);
        }

        /// <summary>Mediciones de Taludes del segmento.</summary>
        public static TramoTable Slopes(SegmentData d, AreasSegmentOptions o, AreaCalc calc, out AreasProfiles info)
        {
            o = o ?? new AreasSegmentOptions();
            info = Build(d, o, true);
            return AreasTables.Slopes(info.Pks, info.Profiles, calc, d.Section.EarthThickness, d.Section.TransitThickness);
        }

        /// <summary>Nombres de los vectores de la plataforma de la sección tipo (para elegir cuáles medir).</summary>
        public static List<string> VectorNames(TypicalSection s)
        {
            var names = new List<string>();
            foreach (int side in new[] { -1, 1 })
            {
                var vs = side < 0 ? s.Left : s.Right;
                foreach (PlatformKind kind in new[] { PlatformKind.Lane, PlatformKind.Shoulder, PlatformKind.Verge })
                {
                    int n = vs.Count(v => v.Kind == kind);
                    for (int j = 1; j <= n; j++) names.Add(PlatformMeasure.KindName(kind) + (side < 0 ? " izq. " : " der. ") + j);
                }
            }
            names.Sort(StringComparer.Ordinal);
            return names;
        }
    }
}
