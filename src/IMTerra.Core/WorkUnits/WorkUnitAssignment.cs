using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Medición a la que se aplica una unidad de obra [REF cap.12 p.19]: volumen, superficie superior, superficie inferior, longitud o unidad.</summary>
    public enum WorkUnitMeasure { Volume, TopSurface, BottomSurface, Length, Unit }

    /// <summary>Una unidad de obra aplicada a un elemento: código de la base de precios, medición, densidad y dotación (por defecto 1).</summary>
    public sealed class WorkUnitUse
    {
        public string Code = "";
        public WorkUnitMeasure Measure = WorkUnitMeasure.Volume;
        public double Density = 1, Dotation = 1;

        public WorkUnitUse() { }
        public WorkUnitUse(string code, WorkUnitMeasure measure, double density = 1, double dotation = 1) { Code = code; Measure = measure; Density = density; Dotation = dotation; }

        public WorkUnitUse Clone() { return new WorkUnitUse(Code, Measure, Density, Dotation); }
    }

    /// <summary>
    /// Asignación de unidades de obra a una capa de firme o a una entidad (spec 032c, RF-3): una unidad <b>principal</b> y varias <b>complementarias</b>.
    /// Texto: las unidades separadas por «~» (la primera es la principal) y cada una como <c>código,medición,densidad,dotación</c> con la medición
    /// <c>V</c> (volumen), <c>SS</c> (superficie superior), <c>SI</c> (superficie inferior), <c>L</c> (longitud) o <c>U</c> (unidad); sin «, ; | = ~» en el código.
    /// </summary>
    public sealed class WorkUnitAssignment
    {
        public WorkUnitUse Principal;
        public readonly List<WorkUnitUse> Complementary = new List<WorkUnitUse>();

        public bool IsEmpty { get { return Principal == null && Complementary.Count == 0; } }

        /// <summary>Todas las unidades, la principal primero.</summary>
        public IEnumerable<WorkUnitUse> All()
        {
            if (Principal != null) yield return Principal;
            foreach (var c in Complementary) yield return c;
        }

        public WorkUnitAssignment Clone()
        {
            var a = new WorkUnitAssignment { Principal = Principal == null ? null : Principal.Clone() };
            foreach (var c in Complementary) a.Complementary.Add(c.Clone());
            return a;
        }

        static readonly char[] Forbidden = { ',', ';', '|', '=', '~', '\r', '\n' };
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string MeasureKey(WorkUnitMeasure m)
        {
            switch (m)
            {
                case WorkUnitMeasure.Volume: return "V";
                case WorkUnitMeasure.TopSurface: return "SS";
                case WorkUnitMeasure.BottomSurface: return "SI";
                case WorkUnitMeasure.Length: return "L";
                default: return "U";
            }
        }

        static bool TryMeasure(string key, out WorkUnitMeasure m)
        {
            switch ((key ?? "").Trim().ToUpperInvariant())
            {
                case "V": m = WorkUnitMeasure.Volume; return true;
                case "SS": m = WorkUnitMeasure.TopSurface; return true;
                case "SI": m = WorkUnitMeasure.BottomSurface; return true;
                case "L": m = WorkUnitMeasure.Length; return true;
                case "U": m = WorkUnitMeasure.Unit; return true;
                default: m = WorkUnitMeasure.Volume; return false;
            }
        }

        /// <summary>Nombre de la medición para los listados («m³», «m²», «m», «ud»).</summary>
        public static string MeasureUnit(WorkUnitMeasure m)
        {
            switch (m)
            {
                case WorkUnitMeasure.Volume: return "m3";
                case WorkUnitMeasure.TopSurface:
                case WorkUnitMeasure.BottomSurface: return "m2";
                case WorkUnitMeasure.Length: return "m";
                default: return "ud";
            }
        }

        /// <summary>Comprueba la asignación (código no vacío y sin separadores, factores finitos y positivos, complementarias solo con principal).</summary>
        /// <exception cref="ArgumentException">Con el motivo.</exception>
        public void Validate()
        {
            if (Principal == null && Complementary.Count > 0) throw new ArgumentException("Las unidades complementarias necesitan una unidad principal.");
            foreach (var u in All())
            {
                if (string.IsNullOrWhiteSpace(u.Code)) throw new ArgumentException("Una unidad de obra no tiene código.");
                if (u.Code.IndexOfAny(Forbidden) >= 0) throw new ArgumentException("El código de la unidad de obra «" + u.Code + "» no puede tener «, ; | = ~».");
                if (double.IsNaN(u.Density) || double.IsInfinity(u.Density) || !(u.Density > 0)) throw new ArgumentException("La densidad de «" + u.Code + "» debe ser positiva.");
                if (double.IsNaN(u.Dotation) || double.IsInfinity(u.Dotation) || !(u.Dotation > 0)) throw new ArgumentException("La dotación de «" + u.Code + "» debe ser positiva.");
            }
        }

        static string F(double v) { return v.ToString("0.######", Inv); }

        /// <summary>Texto de la asignación (vacío si no hay ninguna unidad).</summary>
        public string ToText()
        {
            Validate();
            return string.Join("~", All().Select(u => u.Code.Trim() + "," + MeasureKey(u.Measure) + "," + F(u.Density) + "," + F(u.Dotation)));
        }

        /// <summary>Interpreta el texto de una asignación; vacío = sin asignación (null).</summary>
        /// <exception cref="FormatException">Una unidad mal formada.</exception>
        public static WorkUnitAssignment Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var a = new WorkUnitAssignment();
            foreach (string part in text.Split('~'))
            {
                string[] f = part.Split(',');
                WorkUnitMeasure m; double den, dot;
                if (f.Length != 4 || f[0].Trim().Length == 0 || !TryMeasure(f[1], out m)
                    || !double.TryParse(f[2].Trim().Replace(',', '.'), NumberStyles.Float, Inv, out den) || !double.TryParse(f[3].Trim().Replace(',', '.'), NumberStyles.Float, Inv, out dot))
                    throw new FormatException("Unidad de obra no válida: «" + part.Trim() + "» (se esperaba «código,medición,densidad,dotación»).");
                var u = new WorkUnitUse(f[0].Trim(), m, den, dot);
                if (a.Principal == null) a.Principal = u; else a.Complementary.Add(u);
            }
            try { a.Validate(); } catch (ArgumentException ex) { throw new FormatException(ex.Message); }
            return a;
        }
    }
}
