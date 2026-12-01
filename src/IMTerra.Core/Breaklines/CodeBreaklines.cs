using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Una línea de rotura de un código.</summary>
    public sealed class CodeBreakline
    {
        public List<PointRecord> Points = new List<PointRecord>();
        public bool Closed;
    }

    /// <summary>Las líneas de un código y lo que hay que contar al usuario.</summary>
    public sealed class CodeBreaklineResult
    {
        public List<CodeBreakline> Lines = new List<CodeBreakline>();
        /// <summary>Puntos que tienen el código.</summary>
        public int Matched;
        /// <summary>Líneas de un solo punto, que no se dibujan.</summary>
        public int Singles;
        /// <summary>Puntos con marca de arco, que se unen con rectas (decisión D-7).</summary>
        public int ArcMarks;
    }

    /// <summary>
    /// «Crear líneas de rotura por código» (spec 050, RF-5). Une en orden de número los puntos que tienen el código; las marcas mandan (D-1): <c>I</c>
    /// empieza una línea, <c>F</c> la termina y <c>C</c> la cierra. Una línea se abre también con el primer punto sin marca, así que un código sin marcas
    /// se une entero. No usa la base de códigos: para bloques, capas y arcos está «Dibujar por códigos».
    /// </summary>
    public static class CodeBreaklines
    {
        /// <summary>Los códigos que hay en los puntos: separados los compuestos, sin marcas, sin repetir y en orden alfabético.</summary>
        public static List<string> CodesIn(IEnumerable<PointRecord> points)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var res = new List<string>();
            var suffixes = new CodeSuffixes();
            foreach (var p in points)
                foreach (var part in CodeMatcher.Resolve(p.Code, null, suffixes, false))
                    if (seen.Add(part.Code)) res.Add(part.Code);
            res.Sort(StringComparer.OrdinalIgnoreCase);
            return res;
        }

        public static CodeBreaklineResult Build(IEnumerable<PointRecord> points, string code, bool consecutiveOnly)
        {
            var res = new CodeBreaklineResult();
            string wanted = (code ?? "").Trim();
            if (wanted.Length == 0) return res;
            var suffixes = new CodeSuffixes();
            CodeBreakline open = null;

            foreach (var p in InNumberOrder(points))
            {
                var part = CodeMatcher.Resolve(p.Code, null, suffixes, false).FirstOrDefault(x => string.Equals(x.Code, wanted, StringComparison.OrdinalIgnoreCase));
                if (part == null) continue;
                res.Matched++;
                var mark = part.Suffix;
                if (mark == SuffixKind.ArcStart || mark == SuffixKind.ArcMid || mark == SuffixKind.ArcEnd || mark == SuffixKind.ArcClose) res.ArcMarks++;

                if (open != null && (mark == SuffixKind.Start || (consecutiveOnly && !IsNext(open.Points[open.Points.Count - 1].Name, p.Name)))) Finish(res, ref open);
                if (open == null) open = new CodeBreakline();
                open.Points.Add(p);

                if (mark == SuffixKind.End) Finish(res, ref open);
                else if (mark == SuffixKind.Close || mark == SuffixKind.ArcClose) { open.Closed = true; Finish(res, ref open); }
            }
            Finish(res, ref open);
            return res;
        }

        static void Finish(CodeBreaklineResult res, ref CodeBreakline line)
        {
            if (line == null) return;
            if (line.Points.Count < 2) res.Singles++;
            else
            {
                if (line.Points.Count < 3) line.Closed = false;
                res.Lines.Add(line);
            }
            line = null;
        }

        /// <summary>Por el texto de delante y, dentro de él, por número; a igualdad, como venían.</summary>
        static IEnumerable<PointRecord> InNumberOrder(IEnumerable<PointRecord> points)
        {
            return points.Select((p, i) =>
                {
                    string prefix, digits;
                    long n = -1;
                    if (PointSequence.Split(p.Name, out prefix, out digits)) long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out n);
                    return new { p, i, prefix, n };
                })
                .OrderBy(x => x.prefix, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.n).ThenBy(x => x.i)
                .Select(x => x.p);
        }

        static bool IsNext(string previous, string next)
        {
            string p0, d0, p1, d1;
            long a, b;
            return PointSequence.Split(previous, out p0, out d0) && PointSequence.Split(next, out p1, out d1)
                   && string.Equals(p0, p1, StringComparison.OrdinalIgnoreCase)
                   && long.TryParse(d0, NumberStyles.None, CultureInfo.InvariantCulture, out a)
                   && long.TryParse(d1, NumberStyles.None, CultureInfo.InvariantCulture, out b)
                   && b == a + 1;
        }
    }
}
