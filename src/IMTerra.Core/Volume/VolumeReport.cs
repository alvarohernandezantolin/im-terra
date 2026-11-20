using System;
using System.Globalization;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Informe de la cubicación (texto y CSV). Siempre con cultura invariante (punto decimal), para que el resultado no
    /// dependa de la configuración regional del equipo.
    /// </summary>
    public static class VolumeReport
    {
        const string Nl = "\r\n";

        static string F(double v) => (v == 0 ? 0.0 : v).ToString("F3", CultureInfo.InvariantCulture); // sin «-0.000»

        /// <summary>Informe de texto con los siete valores, el método, los parámetros, las superficies y la fecha.</summary>
        public static string ToText(VolumeResult r, VolumeOptions o, string surface1, string surface2, DateTime when)
        {
            if (r == null) throw new ArgumentNullException("r");
            if (o == null) throw new ArgumentNullException("o");
            var sb = new StringBuilder();
            sb.Append("CUBICACIÓN ENTRE SUPERFICIES").Append(Nl);
            sb.Append("Fecha: ").Append(when.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(Nl);
            sb.Append("Superficie 1: ").Append(surface1 ?? "").Append(Nl);
            sb.Append("Superficie 2: ").Append(surface2 ?? "").Append(Nl);
            sb.Append("Método: ");
            if (r.Method == VolumeMethod.ExactTin) sb.Append("Triangulación exacta");
            else sb.Append("Mallas, dimensión de celda ").Append(F(r.CellSize)).Append(" m");
            sb.Append(Nl);
            sb.Append(Nl).Append("Parámetros").Append(Nl);
            if (r.Method == VolumeMethod.Grid) sb.Append("  Diferencia mínima de cotas: ").Append(F(o.MinDifference)).Append(" m").Append(Nl);
            sb.Append("  Factor de desmonte: ").Append(F(o.CutFactor)).Append(Nl);
            sb.Append("  Factor de terraplén: ").Append(F(o.FillFactor)).Append(Nl);
            sb.Append("  Volumen inicial de desmonte: ").Append(F(o.InitialCut)).Append(Nl);
            sb.Append("  Volumen inicial de terraplén: ").Append(F(o.InitialFill)).Append(Nl);
            int rings = o.Contour == null ? 0 : o.Contour.Count;
            sb.Append("  Contorno: ").Append(rings == 0 ? "no" : "sí (" + rings.ToString(CultureInfo.InvariantCulture) + (rings == 1 ? " anillo)" : " anillos)")).Append(Nl);
            sb.Append("  Filtro de cotas: ").Append(o.UseZFilter ? F(o.ZMin) + " a " + F(o.ZMax) : "no").Append(Nl);
            sb.Append("  Tierra vegetal: ").Append(rings > 0 && o.TopsoilThickness > 0 ? F(o.TopsoilThickness) + " m" : "no").Append(Nl);
            sb.Append(Nl).Append("Resultados").Append(Nl);
            sb.Append("  Volumen en desmonte: ").Append(F(r.Cut)).Append(" m³").Append(Nl);
            sb.Append("  Volumen en terraplén: ").Append(F(r.Fill)).Append(" m³").Append(Nl);
            sb.Append("  Diferencia (desmonte - terraplén): ").Append(F(r.Difference)).Append(" m³").Append(Nl);
            sb.Append("  Volumen de tierra vegetal: ").Append(F(r.TopsoilVolume)).Append(" m³").Append(Nl);
            sb.Append("  Área en desmonte: ").Append(F(r.CutArea)).Append(" m²").Append(Nl);
            sb.Append("  Área en terraplén: ").Append(F(r.FillArea)).Append(" m²").Append(Nl);
            sb.Append("  Área sin volumen: ").Append(F(r.NoVolumeArea)).Append(" m²").Append(Nl);
            if (r.CutRaw != r.Cut || r.FillRaw != r.Fill)
                sb.Append("  Volumen calculado (sin factor ni volumen inicial): desmonte ").Append(F(r.CutRaw))
                  .Append(" m³, terraplén ").Append(F(r.FillRaw)).Append(" m³").Append(Nl);
            sb.Append("  ").Append(r.Method == VolumeMethod.ExactTin ? "Piezas" : "Celdas").Append(" evaluadas: ")
              .Append(r.CellsEvaluated.ToString(CultureInfo.InvariantCulture)).Append(Nl);
            return sb.ToString();
        }
    }
}
