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
            if (r.Method == VolumeMethod.Grid) sb.Append("  Celdas parciales del borde: ").Append(o.UsePartialBorderCells ? "sí" : "no").Append(Nl);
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
            AppendLayers(sb, "Desmonte", r.CutLayers, r.CutRest);
            AppendLayers(sb, "Terraplén", r.FillLayers, r.FillRest);
            return sb.ToString();
        }

        static void AppendLayers(StringBuilder sb, string kind, System.Collections.Generic.List<VolumeLayerResult> layers, double rest)
        {
            if (layers == null || layers.Count == 0) return;
            sb.Append(Nl).Append(kind).Append(" por capas de volúmenes (profundidad acumulada; sin volumen inicial)").Append(Nl);
            foreach (var l in layers)
                sb.Append("  ").Append(l.Name).Append(" (hasta ").Append(F(l.Depth)).Append(" m): ").Append(F(l.Volume)).Append(" m³").Append(Nl);
            sb.Append("  Resto (por debajo de la última capa): ").Append(F(rest)).Append(" m³").Append(Nl);
        }

        static string Q(string s)
        {
            if (s == null) return "";
            return s.IndexOfAny(new[] { ';', '"', '\r', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }

        static void Row(StringBuilder sb, string concept, string value, string unit)
            => sb.Append(Q(concept)).Append(';').Append(Q(value)).Append(';').Append(unit).Append(Nl);

        /// <summary>
        /// Resultados en CSV («Concepto;Valor;Unidad»): fecha, superficies, método, parámetros y los siete valores.
        /// Separador «;», punto decimal, cultura invariante.
        /// </summary>
        public static string ToResultsCsv(VolumeResult r, VolumeOptions o, string surface1, string surface2, DateTime when)
        {
            if (r == null) throw new ArgumentNullException("r");
            if (o == null) throw new ArgumentNullException("o");
            var sb = new StringBuilder();
            sb.Append("Concepto;Valor;Unidad").Append(Nl);
            Row(sb, "Fecha", when.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), "");
            Row(sb, "Superficie 1", surface1, ""); Row(sb, "Superficie 2", surface2, "");
            Row(sb, "Método", r.Method == VolumeMethod.ExactTin ? "Triangulación exacta" : "Mallas", "");
            if (r.Method == VolumeMethod.Grid) Row(sb, "Dimensión de celda", F(r.CellSize), "m");
            if (r.Method == VolumeMethod.Grid) Row(sb, "Diferencia mínima de cotas", F(o.MinDifference), "m");
            if (r.Method == VolumeMethod.Grid) Row(sb, "Celdas parciales del borde", o.UsePartialBorderCells ? "sí" : "no", "");
            Row(sb, "Factor de desmonte", F(o.CutFactor), ""); Row(sb, "Factor de terraplén", F(o.FillFactor), "");
            Row(sb, "Volumen inicial de desmonte", F(o.InitialCut), "m³"); Row(sb, "Volumen inicial de terraplén", F(o.InitialFill), "m³");
            int rings = o.Contour == null ? 0 : o.Contour.Count;
            Row(sb, "Contorno (anillos)", rings.ToString(CultureInfo.InvariantCulture), "");
            Row(sb, "Filtro de cotas", o.UseZFilter ? F(o.ZMin) + " a " + F(o.ZMax) : "no", o.UseZFilter ? "m" : "");
            Row(sb, "Espesor de tierra vegetal", F(rings > 0 ? o.TopsoilThickness : 0), "m");
            Row(sb, "Volumen en desmonte", F(r.Cut), "m³"); Row(sb, "Volumen en terraplén", F(r.Fill), "m³");
            Row(sb, "Diferencia (desmonte - terraplén)", F(r.Difference), "m³");
            Row(sb, "Volumen de tierra vegetal", F(r.TopsoilVolume), "m³");
            Row(sb, "Área en desmonte", F(r.CutArea), "m²"); Row(sb, "Área en terraplén", F(r.FillArea), "m²"); Row(sb, "Área sin volumen", F(r.NoVolumeArea), "m²");
            Row(sb, r.Method == VolumeMethod.ExactTin ? "Piezas evaluadas" : "Celdas evaluadas", r.CellsEvaluated.ToString(CultureInfo.InvariantCulture), "");
            foreach (var l in r.CutLayers) Row(sb, "Desmonte capa " + l.Name + " (hasta " + F(l.Depth) + " m)", F(l.Volume), "m³");
            if (r.CutLayers.Count > 0) Row(sb, "Desmonte resto", F(r.CutRest), "m³");
            foreach (var l in r.FillLayers) Row(sb, "Terraplén capa " + l.Name + " (hasta " + F(l.Depth) + " m)", F(l.Volume), "m³");
            if (r.FillLayers.Count > 0) Row(sb, "Terraplén resto", F(r.FillRest), "m³");
            return sb.ToString();
        }

        /// <summary>Guarda <see cref="ToResultsCsv"/> en UTF-8 con BOM, de forma atómica (no sobrescribe si <paramref name="overwrite"/> es falso).</summary>
        public static void WriteResultsCsv(string path, VolumeResult r, VolumeOptions o, string surface1, string surface2, DateTime when, bool overwrite)
        {
            string text = ToResultsCsv(r, o, surface1, surface2, when);
            var enc = new UTF8Encoding(true);
            byte[] body = enc.GetBytes(text), bom = enc.GetPreamble(), all = new byte[bom.Length + body.Length];
            Buffer.BlockCopy(bom, 0, all, 0, bom.Length); Buffer.BlockCopy(body, 0, all, bom.Length, body.Length);
            RoadText.WriteNewBytes(path, all, overwrite);
        }
    }
}
