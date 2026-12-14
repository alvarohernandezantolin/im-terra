using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Opciones de «Replanteo de Puntos del Eje» [APP §57]: por defecto todo el eje cada 10 m, a la derecha y sin singulares.</summary>
    public sealed class StakeAxisOptions
    {
        /// <summary>PK inicial y final; NaN = el inicio y el final del eje.</summary>
        public double PkStart = double.NaN, PkEnd = double.NaN;
        public double Interval = 10;
        /// <summary>Desplazamiento en valor absoluto; el lado lo da <see cref="Side"/>.</summary>
        public double Offset;
        public StakeSide Side = StakeSide.Right;
        public bool Singular;
    }

    /// <summary>Petición de una base sobre un eje: PK, desplazamiento con signo y cota («Crear a partir de Eje»).</summary>
    public sealed class StakeBaseRequest
    {
        public double Pk, Offset, Z;
    }

    /// <summary>Resultado de unir bases nuevas a las existentes: las añadidas y las omitidas por duplicadas (mismo nombre o mismas X, Y).</summary>
    public sealed class StakeMergeResult
    {
        public readonly List<StakeBase> Added = new List<StakeBase>();
        public readonly List<string> Skipped = new List<string>();
    }

    /// <summary>Orquesta los replanteos y las bases (spec 027a, RF-5 a RF-9, RF-10): une eje, bases, método y opciones y devuelve el listado.</summary>
    public static class StakeOut
    {
        public const string NothingToStake = "No existen elementos a replantear.";

        /// <summary>«Replanteo de Puntos del Eje»: los PK de <see cref="StakeAxis.Pks"/> con cada desplazamiento de <see cref="StakeAxis.Offsets"/>.</summary>
        public static StakeTable AxisPoints(PlanAxis axis, StakeAxisOptions o, StakeFrame frame)
        {
            if (axis == null || axis.Elements.Count == 0) throw new ArgumentException("El eje no tiene elementos.");
            o = o ?? new StakeAxisOptions();
            double p0 = double.IsNaN(o.PkStart) ? axis.StartPk : o.PkStart, p1 = double.IsNaN(o.PkEnd) ? axis.EndPk : o.PkEnd;
            var pks = StakeAxis.Pks(axis, p0, p1, o.Interval, o.Singular);
            var pts = StakeAxis.PointsAtOffsets(axis, pks, StakeAxis.Offsets(o.Offset, o.Side));
            if (pts.Count == 0) throw new InvalidOperationException(NothingToStake);
            return StakeTable.FromPoints(StakeTableKind.AxisPoints, frame, pts);
        }

        /// <summary>«Calcular Puntos por PK y Desplazamiento»: sin bases; los PK fuera del eje se omiten con aviso.</summary>
        public static StakeTable PkOffsets(PlanAxis axis, IEnumerable<StakePkOffset> pairs)
        {
            var w = new List<string>();
            var pts = StakeAxis.PointsAt(axis, pairs, w);
            var t = StakeTable.FromPoints(StakeTableKind.PkOffset, null, pts);
            t.Warnings.AddRange(w);
            if (t.Rows.Count == 0) throw new InvalidOperationException(NothingToStake + (w.Count > 0 ? " " + w[0] : ""));
            return t;
        }

        /// <summary>«Replanteo de Puntos»: los puntos dados, con las lecturas de las bases si se indican.</summary>
        public static StakeTable Points(IEnumerable<PointRecord> points, StakeFrame frame)
        {
            var pts = points.Select(p => new StakePoint { Name = p.Name ?? "", X = p.X, Y = p.Y, Z = p.Z, Code = p.Code ?? "" }).ToList();
            if (pts.Count == 0) throw new InvalidOperationException(NothingToStake);
            return StakeTable.FromPoints(StakeTableKind.Points, frame, pts);
        }

        /// <summary>«Replanteo de Puntos con Respecto a Eje»: PK y desplazamiento de cada punto (ordenados por PK) y, con bases, azimut y distancia; los que no proyectan se omiten con aviso.</summary>
        public static StakeTable PointsOnAxis(PlanAxis axis, IEnumerable<PointRecord> points, StakeFrame frame)
        {
            var w = new List<string>();
            var pts = StakeAxis.ProjectPoints(axis, points, w);
            var t = StakeTable.FromPoints(StakeTableKind.PointsOnAxis, frame, pts);
            t.Warnings.AddRange(w);
            if (t.Rows.Count == 0) throw new InvalidOperationException(NothingToStake + (w.Count > 0 ? " " + w[0] : ""));
            return t;
        }

        // ---------- bases ----------

        /// <summary>
        /// «Crear bases a partir de eje»: una base por petición, llamada <c>BR&lt;n&gt;</c> desde <paramref name="firstNumber"/>, con el código <c>PK&lt;pk&gt;,&lt;desp&gt;</c>.
        /// Un PK que no pertenece al eje se omite con el aviso «El P.K. no pertenece al eje» [REF cap. 15 p. 487, APP §57]; la numeración no se salta.
        /// </summary>
        public static List<StakeBase> BasesFromAxis(PlanAxis axis, int firstNumber, IEnumerable<StakeBaseRequest> requests, List<string> warnings)
        {
            var res = new List<StakeBase>();
            int n = firstNumber;
            foreach (var q in requests)
            {
                var w = new List<string>();
                var pt = StakeAxis.PointsAt(axis, new[] { new StakePkOffset { Pk = q.Pk, Offset = q.Offset } }, w);
                if (pt.Count == 0) { if (warnings != null) warnings.Add("El P.K. " + q.Pk.ToString("0.000", CultureInfo.InvariantCulture) + " no pertenece al eje."); continue; }
                var b = new StakeBase { Name = "BR" + n.ToString(CultureInfo.InvariantCulture), X = pt[0].X, Y = pt[0].Y, Z = q.Z, Code = pt[0].Code };
                string err = b.Validate();
                if (err != null) throw new InvalidOperationException(err);
                res.Add(b);
                n++;
            }
            return res;
        }

        /// <summary>
        /// «Crear bases a partir de puntos»: una base <c>P&lt;nombre del punto&gt;</c> por punto, con su cota y su código; los puntos cuya base repetiría un nombre o una posición
        /// de <paramref name="existing"/> o de las ya creadas se omiten y se cuentan en <paramref name="skipped"/> [REF cap. 15 p. 487; MSG bases.msg 1,21-1,25].
        /// </summary>
        public static StakeMergeResult BasesFromPoints(IEnumerable<PointRecord> points, IList<StakeBase> existing)
        {
            var res = new StakeMergeResult();
            var all = new List<StakeBase>(existing ?? new List<StakeBase>());
            foreach (var p in points)
            {
                string name = "P" + (p.Name ?? "");
                var b = new StakeBase { Name = name, X = p.X, Y = p.Y, Z = double.IsNaN(p.Z) ? 0 : p.Z, Code = Trim(p.Code, StakeBase.MaxCode) };
                if (b.Validate() != null) { res.Skipped.Add("El punto «" + p.Name + "» no da un nombre de base válido (" + name + ")."); continue; }
                var dup = StakeBase.FindDuplicate(all, b);
                if (dup != null) { res.Skipped.Add("El punto «" + p.Name + "» repite la base «" + dup.Name + "»."); continue; }
                all.Add(b); res.Added.Add(b);
            }
            return res;
        }

        /// <summary>«Crear Puntos a partir de Bases»: un punto por base con su nombre, cota y código; se descartan las bases donde ya hay un punto (misma X, Y) [REF cap. 15 p. 487].</summary>
        public static List<PointRecord> PointsFromBases(IEnumerable<StakeBase> bases, IEnumerable<PointRecord> existing, out int skipped)
        {
            var res = new List<PointRecord>();
            var have = (existing ?? new PointRecord[0]).ToList();
            skipped = 0;
            foreach (var b in bases)
            {
                bool dup = have.Any(p => Math.Abs(p.X - b.X) <= 0.0005 && Math.Abs(p.Y - b.Y) <= 0.0005) || res.Any(p => Math.Abs(p.X - b.X) <= 0.0005 && Math.Abs(p.Y - b.Y) <= 0.0005);
                if (dup) { skipped++; continue; }
                res.Add(new PointRecord { Name = b.Name, X = b.X, Y = b.Y, Z = b.Z, Code = b.Code });
            }
            return res;
        }

        /// <summary>«Importar bases»: añade las de <paramref name="incoming"/> que no repiten nombre ni posición de <paramref name="existing"/> (ni de las ya añadidas).</summary>
        public static StakeMergeResult Merge(IList<StakeBase> existing, IEnumerable<StakeBase> incoming)
        {
            var res = new StakeMergeResult();
            var all = new List<StakeBase>(existing ?? new List<StakeBase>());
            foreach (var b in incoming)
            {
                var dup = StakeBase.FindDuplicate(all, b);
                if (dup != null) { res.Skipped.Add("La base «" + b.Name + "» ya existe (" + dup.Name + ")."); continue; }
                all.Add(b); res.Added.Add(b);
            }
            return res;
        }

        /// <summary>Bases en orden natural de nombre (BR2 antes que BR10), sin distinguir mayúsculas.</summary>
        public static List<StakeBase> OrderByName(IEnumerable<StakeBase> bases)
        {
            var l = new List<StakeBase>(bases);
            l.Sort((a, b) => NaturalCompare(a.Name ?? "", b.Name ?? ""));
            return l;
        }

        internal static int NaturalCompare(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int si = i, sj = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    string x = a.Substring(si, i - si).TrimStart('0'), y = b.Substring(sj, j - sj).TrimStart('0');
                    if (x.Length != y.Length) return x.Length < y.Length ? -1 : 1;
                    int c = string.CompareOrdinal(x, y);
                    if (c != 0) return c;
                }
                else
                {
                    int c = char.ToUpperInvariant(a[i]).CompareTo(char.ToUpperInvariant(b[j]));
                    if (c != 0) return c;
                    i++; j++;
                }
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }

        static string Trim(string s, int max) { s = s ?? ""; return s.Length > max ? s.Substring(0, max) : s; }
    }
}
