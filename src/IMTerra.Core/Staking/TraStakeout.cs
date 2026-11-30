using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones del replanteo de transversales (spec 027b, RF-8).</summary>
    public sealed class TraStakeoutOptions
    {
        /// <summary>P.K. inicial y final; un final igual o menor que el inicial es el último del fichero.</summary>
        public double PkStart, PkEnd;
        /// <summary>Códigos de los vértices que se replantean (el que trae el <c>.TRA</c>); vacío = todos.</summary>
        public List<string> Codes = new List<string>();
        public StakeSide Side = StakeSide.Both;
    }

    /// <summary>
    /// «Replanteo de Transversales» (spec 027b, RF-8) [APP §61]: de cada P.K. del <c>.TRA</c>, los vértices con los códigos elegidos y del lado pedido, con X e Y
    /// sobre el eje y la cota del vértice. No necesita segmento.
    /// </summary>
    public static class TraStakeout
    {
        /// <summary>Códigos presentes en el fichero, en orden de aparición.</summary>
        public static List<string> Codes(TraDocument tra)
        {
            var res = new List<string>();
            foreach (var pr in tra.Profiles)
                foreach (var p in pr.Points)
                {
                    string c = p.Layer ?? "";
                    if (!res.Contains(c)) res.Add(c);
                }
            return res;
        }

        public static StakeTable Build(PlanAxis axis, TraDocument tra, TraStakeoutOptions o, StakeFrame frame = null)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            if (tra == null || tra.Profiles.Count == 0) throw new ArgumentException("El fichero de transversales no tiene perfiles.");
            o = o ?? new TraStakeoutOptions();
            var codes = new HashSet<string>(o.Codes ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            double p1 = o.PkEnd > o.PkStart ? o.PkEnd : double.MaxValue;
            var t = new StakeTable { Kind = StakeTableKind.SegmentLines, Frame = frame };
            int outside = 0, inRange = 0;
            foreach (var pr in tra.Profiles.OrderBy(x => x.Pk))
            {
                if (pr.Pk < o.PkStart - 0.0005 || pr.Pk > p1 + 0.0005) continue;
                inRange++;
                if (pr.Pk < axis.StartPk - 0.001 || pr.Pk > axis.EndPk + 0.001) { outside++; continue; }
                var pts = pr.Points.Where(p => (codes.Count == 0 || codes.Contains(p.Layer ?? "")) && (o.Side == StakeSide.Both || (o.Side == StakeSide.Left ? p.Offset <= 1e-9 : p.Offset >= -1e-9)))
                    .OrderBy(p => p.Offset).ToList();
                if (pts.Count == 0) continue;
                var on = StakeAxis.PointsAtOffsets(axis, new[] { new StakePk { Pk = pr.Pk } }, pts.Select(p => p.Offset).ToList());
                for (int i = 0; i < on.Count && i < pts.Count; i++)
                {
                    var row = new StakeRow { Pk = pr.Pk, Offset = pts[i].Offset, X = on[i].X, Y = on[i].Y, Z = pts[i].Elevation, Code = pts[i].Layer ?? "" };
                    if (frame != null) row.Reading = frame.Read(row.X, row.Y);
                    t.Rows.Add(row);
                }
            }
            if (inRange == 0) t.Warnings.Add("No hay perfiles en el rango de P.K.");
            if (outside > 0) t.Warnings.Add(outside + " P.K. del .TRA quedan fuera del eje: se omiten.");
            if (inRange > outside && t.Rows.Count == 0) t.Warnings.Add("No hay vértices con los códigos y el lado elegidos.");
            return t;
        }
    }
}
