using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>De dónde sale una coordenada nueva en <i>Intercambio de Ejes</i>: las seis opciones de las listas de el programa de referencia [APP §70].</summary>
    public enum AxisSource { X, MinusX, Y, MinusY, Z, MinusZ }

    /// <summary>
    /// Operación de <i>Intercambio de Ejes</i> (spec 054, RF-5): para X, Y y Z nuevas, el origen entre X, −X, Y, −Y, Z y −Z.
    /// </summary>
    public class AxisSwapOp
    {
        public AxisSource NewX = AxisSource.X, NewY = AxisSource.Y, NewZ = AxisSource.Z;

        public AxisSwapOp() { }
        public AxisSwapOp(AxisSource x, AxisSource y, AxisSource z) { NewX = x; NewY = y; NewZ = z; }

        public static readonly string[] Labels = { "X", "-X", "Y", "-Y", "Z", "-Z" };

        public static string Label(AxisSource s) { return Labels[(int)s]; }

        /// <summary>Lee «X», «-X», «−X»…; <c>false</c> si no es ninguna.</summary>
        public static bool TryParse(string s, out AxisSource src)
        {
            string t = (s ?? "").Trim().Replace('−', '-').Replace(" ", "").ToUpperInvariant();
            int i = Array.IndexOf(Labels, t);
            src = i < 0 ? AxisSource.X : (AxisSource)i;
            return i >= 0;
        }

        static double Pick(AxisSource s, double x, double y, double z)
        {
            switch (s)
            {
                case AxisSource.X: return x;
                case AxisSource.MinusX: return -x;
                case AxisSource.Y: return y;
                case AxisSource.MinusY: return -y;
                case AxisSource.Z: return z;
                default: return -z;
            }
        }

        static int Base(AxisSource s) { return (int)s / 2; } // 0 X, 1 Y, 2 Z
        static int Sign(AxisSource s) { return (int)s % 2 == 0 ? 1 : -1; }

        public void Apply(double x, double y, double z, out double nx, out double ny, out double nz)
        {
            nx = Pick(NewX, x, y, z); ny = Pick(NewY, x, y, z); nz = Pick(NewZ, x, y, z);
        }

        public XYZ Apply(XYZ p)
        {
            double x, y, z; Apply(p.X, p.Y, p.Z, out x, out y, out z);
            return new XYZ(x, y, z);
        }

        public bool IsIdentity { get { return NewX == AxisSource.X && NewY == AxisSource.Y && NewZ == AxisSource.Z; } }

        /// <summary>La Z nueva es ±Z vieja: X e Y solo se permutan o cambian de signo (la geometría en planta se conserva, salvo simetría).</summary>
        public bool KeepsPlan { get { return Base(NewZ) == 2 && Base(NewX) != 2 && Base(NewY) != 2 && Base(NewX) != Base(NewY); } }

        /// <summary>Con <see cref="KeepsPlan"/>, ¿la planta queda simétrica (cambia el sentido de giro y, por tanto, el signo de los arcos)?</summary>
        public bool MirrorsPlan
        {
            get
            {
                if (!KeepsPlan) return false;
                int det = Sign(NewX) * Sign(NewY) * (Base(NewX) == 0 ? 1 : -1);
                return det < 0;
            }
        }

        /// <summary>Avisos (no bloquean): coordenada de origen sin usar o usada dos veces [REF msg 61].</summary>
        public List<string> Warnings()
        {
            var w = new List<string>();
            var used = new[] { Base(NewX), Base(NewY), Base(NewZ) };
            string[] n = { "X", "Y", "Z" };
            for (int i = 0; i < 3; i++)
            {
                int k = used.Count(u => u == i);
                if (k == 0) w.Add("La coordenada " + n[i] + " no se utiliza.");
                else if (k > 1) w.Add("La coordenada " + n[i] + " se utiliza " + k + " veces.");
            }
            return w;
        }

        /// <summary>Ejemplo para la vista previa: «(1, 2, 3) → (2, -1, 3)».</summary>
        public string Example()
        {
            double x, y, z; Apply(1, 2, 3, out x, out y, out z);
            return string.Format(CultureInfo.InvariantCulture, "(1, 2, 3) → ({0}, {1}, {2})", x, y, z);
        }

        public override string ToString() { return "X ← " + Label(NewX) + ", Y ← " + Label(NewY) + ", Z ← " + Label(NewZ); }
    }

    /// <summary>Resultado de pasar un fichero de puntos por <see cref="AxisSwap.SwapRecords"/>.</summary>
    public class AxisSwapFileResult
    {
        public List<PointRecord> Points = new List<PointRecord>();
        public List<string> Errors = new List<string>();
        public List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// <i>Intercambio de Ejes</i> con ficheros (spec 054, RF-5, D-5): los formatos de el programa de referencia salvo <c>FMT_NXYZL</c> y <i>MS ACCESS</i>, y una salida que
    /// <b>conserva nombre, código y decimales</b> (el programa de referencia escribe enteros sin nombre aunque se elija NXYZ) [APP §70].
    /// </summary>
    public static class AxisSwap
    {
        /// <summary>Formatos de fichero de la lista de el programa de referencia que se admiten.</summary>
        public static readonly string[] Formats = { "XYZ", "YXZ", "ZXY", "ZYX", "NXYZ", "NYXZ", "NZXY", "NZYX", "NXZY", "XY", "YX", "NXY", "NYX", "NCXYZ" };

        /// <summary>
        /// El <see cref="PointFormat"/> de un formato de la lista (<c>NCXYZ</c> = nombre, código, X, Y, Z) con el separador y los decimales. Si el
        /// formato no tiene código, lo que siga a sus columnas se lee y se escribe como código al final de la línea (el programa de referencia también lo conserva).
        /// </summary>
        public static PointFormat Format(string name, FieldSeparator sep, int decimals = 3)
        {
            string n = (name ?? "").Trim().ToUpperInvariant();
            if (!Formats.Contains(n)) throw new ArgumentException("Formato no admitido: " + name);
            var fields = PointFormat.ParseFields(n);
            if (!fields.Contains(PointField.Codigo)) fields.Add(PointField.Codigo);
            return new PointFormat
            {
                Fields = fields,
                Separator = sep,
                DecimalsXY = decimals,
                DecimalsZ = decimals,
                CodeTakesRest = fields[fields.Count - 1] == PointField.Codigo,
                CommentPrefix = "#"
            };
        }

        /// <summary>Las líneas de salida: como <see cref="PointFile.Write"/>, sin separador final cuando el código del final está vacío.</summary>
        public static List<string> ToLines(IEnumerable<PointRecord> points, PointFormat fmt)
        {
            string sep = fmt.Separator == FieldSeparator.Espacios ? " " : fmt.SeparatorChar.ToString();
            var res = new List<string>();
            foreach (var p in points)
            {
                var parts = new List<string>();
                foreach (var f in fmt.Fields)
                {
                    switch (f)
                    {
                        case PointField.Nombre: parts.Add(Quote(p.Name ?? "", fmt)); break;
                        case PointField.X: parts.Add(GeomUtil.Fmt(p.X, fmt.DecimalsXY, fmt.DecimalComma)); break;
                        case PointField.Y: parts.Add(GeomUtil.Fmt(p.Y, fmt.DecimalsXY, fmt.DecimalComma)); break;
                        case PointField.Z: parts.Add(GeomUtil.Fmt(p.HasZ ? p.Z : 0, fmt.DecimalsZ, fmt.DecimalComma)); break;
                        case PointField.Codigo: parts.Add(Quote(p.Code ?? "", fmt)); break;
                    }
                }
                if (parts.Count > 1 && parts[parts.Count - 1].Length == 0 && fmt.Fields[fmt.Fields.Count - 1] == PointField.Codigo) parts.RemoveAt(parts.Count - 1);
                res.Add(string.Join(sep, parts));
            }
            return res;
        }

        static string Quote(string s, PointFormat fmt)
        {
            if (fmt.Separator == FieldSeparator.Espacios) return s;
            char c = fmt.SeparatorChar;
            if (s.IndexOf(c) >= 0 || s.IndexOf('"') >= 0) return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        /// <summary>Lee las líneas con el formato de entrada y aplica la operación; las líneas que no se leen se cuentan en <c>Errors</c>.</summary>
        public static AxisSwapFileResult SwapRecords(IList<string> lines, PointFormat input, AxisSwapOp op)
        {
            var res = new AxisSwapFileResult();
            var pts = PointFile.Parse(lines, input, res.Errors);
            int noZ = 0;
            foreach (var p in pts)
            {
                double z = p.HasZ ? p.Z : 0;
                if (!p.HasZ) noZ++;
                double x, y, nz; op.Apply(p.X, p.Y, z, out x, out y, out nz);
                res.Points.Add(new PointRecord { Name = p.Name, Code = p.Code, X = x, Y = y, Z = nz });
            }
            if (noZ > 0) res.Warnings.Add(noZ + " puntos sin cota: se toma Z = 0.");
            res.Warnings.AddRange(op.Warnings());
            return res;
        }
    }
}
