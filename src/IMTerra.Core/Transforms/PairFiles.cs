using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Ficheros de puntos de las transformaciones (spec 024, RF-7): casar origen y destino por identificador y transformar un fichero.</summary>
    public static class PairFiles
    {
        /// <summary>Lee un fichero «N X Y [Z]» con separador espacio, coma o tabulador (Z opcional; «#» comenta). Los puntos con el mismo identificador se reemplazan.</summary>
        public static List<PointRecord> ReadPoints(string path, List<string> errors)
        {
            var res = new List<PointRecord>();
            var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int ln = 0;
            foreach (var raw in File.ReadAllLines(path))
            {
                ln++;
                string l = raw.Trim();
                if (l.Length == 0 || l.StartsWith("#")) continue;
                var f = l.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
                bool ok = f.Length >= 3 && Num(f[1], out double x) && Num(f[2], out double y);
                if (!ok) { errors?.Add("Línea " + ln + ": no es «número X Y [Z]»."); continue; }
                Num(f[1], out x); Num(f[2], out y);
                double z = double.NaN;
                if (f.Length >= 4 && Num(f[3], out double zz)) z = zz;
                var rec = new PointRecord { Name = f[0], X = x, Y = y, Z = z };
                if (index.TryGetValue(f[0], out int i)) res[i] = rec; else { index[f[0]] = res.Count; res.Add(rec); }
            }
            return res;
        }

        static bool Num(string s, out double v) { return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v); }

        /// <summary>Casa los puntos de origen y destino por identificador. El par es 3D si ambos tienen cota y solo horizontal en otro caso.</summary>
        public static List<ControlPair> Match(IList<PointRecord> source, IList<PointRecord> target, List<string> warnings)
        {
            var dst = target.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
            var pairs = new List<ControlPair>();
            foreach (var s in source)
            {
                if (!dst.TryGetValue(s.Name, out var d)) { warnings?.Add("El punto " + s.Name + " no está en el fichero destino."); continue; }
                bool z = s.HasZ && d.HasZ;
                pairs.Add(new ControlPair(s.Name, new XYZ(s.X, s.Y, z ? s.Z : double.NaN), new XYZ(d.X, d.Y, z ? d.Z : double.NaN), z ? ControlUse.Full : ControlUse.Horizontal));
            }
            foreach (var d in target)
                if (!source.Any(s => string.Equals(s.Name, d.Name, StringComparison.OrdinalIgnoreCase))) warnings?.Add("El punto " + d.Name + " no está en el fichero origen.");
            return pairs;
        }

        public sealed class FileResult { public int Read, Transformed; public List<string> Errors = new List<string>(); }

        /// <summary>
        /// Transforma un fichero de puntos con un <see cref="LocalTransform"/>; el destino se crea con espacio como separador («N X Y Z»).
        /// Lanza <see cref="ArgumentException"/> si origen y destino son el mismo fichero.
        /// </summary>
        public static FileResult TransformFile(string input, string output, LocalTransform t, int decimals = 3)
        {
            if (string.Equals(Path.GetFullPath(input), Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Los ficheros origen y destino son iguales.");
            var r = new FileResult();
            var pts = ReadPoints(input, r.Errors);
            r.Read = pts.Count;
            var sb = new StringBuilder();
            foreach (var p in pts)
            {
                if (t.UsesZ && !p.HasZ) { r.Errors.Add("El punto " + p.Name + " no tiene cota y la transformación la necesita."); continue; }
                var q = t.Apply(new XYZ(p.X, p.Y, p.HasZ ? p.Z : double.NaN));
                if (double.IsNaN(q.X) || double.IsInfinity(q.X) || double.IsNaN(q.Y) || double.IsInfinity(q.Y)) { r.Errors.Add("El punto " + p.Name + " no se puede transformar."); continue; }
                sb.Append(p.Name).Append(' ').Append(GeomUtil.Fmt(q.X, decimals)).Append(' ').Append(GeomUtil.Fmt(q.Y, decimals));
                if (p.HasZ) sb.Append(' ').Append(GeomUtil.Fmt(q.Z, decimals));
                sb.AppendLine();
                r.Transformed++;
            }
            File.WriteAllText(output, sb.ToString(), new UTF8Encoding(false));
            return r;
        }
    }
}
