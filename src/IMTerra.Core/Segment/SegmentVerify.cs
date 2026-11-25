using System;
using System.Collections.Generic;
using System.IO;

namespace IMTerra.Core
{
    /// <summary>Estado de un segmento tras verificarlo (el programa de referencia muestra «No Generado» y «Generado sin errores» [APP §39]).</summary>
    public enum SegmentState { NoGenerado, GeneradoSinErrores, GeneradoConAvisos }

    /// <summary>Error o advertencia de la verificación, con su rango de PK, un código estable y el texto en castellano.</summary>
    public sealed class SegmentIssue
    {
        public bool IsError;
        public double PkStart, PkEnd;
        public string Code, Text;
        public override string ToString() { return (IsError ? "Error " : "Aviso ") + Code + ": " + Text; }
    }

    /// <summary>
    /// Verificación del segmento (spec 032a, RF-5). Los mensajes son propios de IM-Terra: el programa de referencia solo muestra el estado
    /// «No Generado» / «Generado sin errores» (§39) y no se vio ninguna lista de errores.
    /// Códigos: SEG001 sin eje, SEG002 sin longitudinal, SEG010 fichero ausente, SEG011 fichero obsoleto, SEG012 fichero ilegible,
    /// SEG020 rasante ausente, SEG021 rasante no cubre el eje, SEG022 sin transversales, SEG023 transversales no cubren el eje,
    /// SEG024 peraltes no cubren el inicio del eje, SEG025 sobreanchos no cubren el inicio del eje (pueden acabar antes: pasado su último PK valen 0, como en Solera), SEG026 sin sección tipo, SEG027 longitudinal no cubre el eje.
    /// </summary>
    public static class SegmentVerify
    {
        /// <summary>Tolerancia en PK (m) para dar por cubierto el final del eje (Solera: eje 358,332 y rasante 358,333).</summary>
        public const double PkTolerance = 0.01;
        /// <summary>Margen (s) con que el fichero puede ser más nuevo que la fecha guardada (precisión de los sistemas de ficheros).</summary>
        public const double StaleSeconds = 2;

        /// <summary>
        /// Verifica <paramref name="seg"/> con sus componentes en <paramref name="folder"/>; añade los avisos y errores a
        /// <paramref name="issues"/> y devuelve el estado: algún error → NoGenerado; solo avisos → GeneradoConAvisos; nada → GeneradoSinErrores.
        /// </summary>
        public static SegmentState Check(RoadSegment seg, string folder, List<SegmentIssue> issues)
        {
            int errors = 0, warnings = 0;
            Action<bool, string, double, double, string> add = (isErr, code, p0, p1, text) =>
            {
                issues.Add(new SegmentIssue { IsError = isErr, Code = code, PkStart = p0, PkEnd = p1, Text = text });
                if (isErr) errors++; else warnings++;
            };

            var eje = seg.Find(SegmentComponentKind.Eje);
            if (eje == null) add(true, "SEG001", 0, 0, "El segmento no tiene eje.");
            if (seg.Find(SegmentComponentKind.Longitudinal) == null) add(true, "SEG002", 0, 0, "El segmento no tiene longitudinal.");

            // Rango real de cada componente (el del fichero, no el guardado)
            var range = new Dictionary<SegmentComponentKind, double[]>();
            foreach (var c in seg.Components)
            {
                string path = SegmentFiles.FullPath(folder, c);
                if (!File.Exists(path)) { add(true, "SEG010", c.PkStart, c.PkEnd, "Falta el fichero del componente " + Name(c.Kind) + ": " + c.RelativePath + "."); continue; }
                if (c.SavedUtc != default(DateTime) && (File.GetLastWriteTimeUtc(path) - c.SavedUtc).TotalSeconds > StaleSeconds)
                    add(false, "SEG011", c.PkStart, c.PkEnd, "El componente " + Name(c.Kind) + " (" + c.RelativePath + ") es más nuevo que el segmento: actualícelo.");
                double p0, p1;
                try
                {
                    if (c.Kind == SegmentComponentKind.Seccion) SectionFile.Read(path);
                    else if (SegmentFiles.PkRange(c.Kind, path, out p0, out p1)) range[c.Kind] = new[] { p0, p1 };
                }
                catch (Exception e)
                {
                    add(true, "SEG012", c.PkStart, c.PkEnd, "No se puede leer el componente " + Name(c.Kind) + " (" + c.RelativePath + "): " + e.Message);
                }
            }

            double[] ax;
            if (range.TryGetValue(SegmentComponentKind.Eje, out ax))
            {
                Cover(range, SegmentComponentKind.Longitudinal, ax, true, "SEG027", "La longitudinal", add);
                if (seg.Find(SegmentComponentKind.Rasante) == null) add(false, "SEG020", ax[0], ax[1], "El segmento no tiene rasante: no se pueden generar las cotas del proyecto.");
                else Cover(range, SegmentComponentKind.Rasante, ax, true, "SEG021", "La rasante", add);
                if (seg.Find(SegmentComponentKind.Transversales) == null) add(false, "SEG022", ax[0], ax[1], "El segmento no tiene transversales.");
                else Cover(range, SegmentComponentKind.Transversales, ax, false, "SEG023", "Las transversales", add);
                if (seg.Find(SegmentComponentKind.Peraltes) != null) Cover(range, SegmentComponentKind.Peraltes, ax, false, "SEG024", "Los peraltes", add, false);
                if (seg.Find(SegmentComponentKind.Sobreanchos) != null) Cover(range, SegmentComponentKind.Sobreanchos, ax, false, "SEG025", "Los sobreanchos", add, false);
            }
            if (seg.Find(SegmentComponentKind.Seccion) == null) add(false, "SEG026", 0, 0, "El segmento no tiene sección tipo propia (se usará la de la configuración).");

            if (errors > 0) return SegmentState.NoGenerado;
            return warnings > 0 ? SegmentState.GeneradoConAvisos : SegmentState.GeneradoSinErrores;
        }

        /// <summary>Un componente debe cubrir el rango del eje; si no, error (rasante y longitudinal) o aviso (los demás).</summary>
        static void Cover(Dictionary<SegmentComponentKind, double[]> range, SegmentComponentKind kind, double[] ax, bool isError,
            string code, string what, Action<bool, string, double, double, string> add, bool checkEnd = true)
        {
            double[] r;
            if (!range.TryGetValue(kind, out r)) return;
            if (r[0] > ax[0] + PkTolerance)
                add(isError, code, ax[0], r[0], what + " empieza en el PK " + r[0].ToString("0.###") + ", después del inicio del eje (" + ax[0].ToString("0.###") + ").");
            if (checkEnd && r[1] < ax[1] - PkTolerance)
                add(isError, code, r[1], ax[1], what + " termina en el PK " + r[1].ToString("0.###") + ", antes del final del eje (" + ax[1].ToString("0.###") + ").");
        }

        static string Name(SegmentComponentKind k)
        {
            switch (k)
            {
                case SegmentComponentKind.Eje: return "eje";
                case SegmentComponentKind.Longitudinal: return "longitudinal";
                case SegmentComponentKind.Transversales: return "transversales";
                case SegmentComponentKind.Rasante: return "rasante";
                case SegmentComponentKind.Peraltes: return "peraltes";
                case SegmentComponentKind.Sobreanchos: return "sobreanchos";
                case SegmentComponentKind.Seccion: return "sección";
                default: return "bloques";
            }
        }
    }
}
