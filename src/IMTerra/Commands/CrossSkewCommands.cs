using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Commands
{
    /// <summary>
    /// Perfiles transversales esviados (spec 037a): obtener a un <c>.TRE</c> los cortes no normales al eje, cada grupo de PK con su esviaje.
    /// El cálculo está en <c>IMTerra.Core</c> (<c>CrossGenerate.GenerateSkewed</c>); aquí se piden los datos y se escribe el fichero. No modifica el dibujo.
    /// </summary>
    public partial class CrossCommands
    {
        /// <summary>Obtiene los cortes esviados de un eje y una superficie y escribe el .TRE (spec 037a, RF-3, RF-5, RF-8). Devuelve el resumen.</summary>
        internal static string RunSkew(CrossSkewOptions o, PlanAxis axis, ISurface surface, string axisPath)
        {
            string outFile = string.IsNullOrWhiteSpace(o.OutputFile)
                ? (string.IsNullOrEmpty(axisPath) ? null : Path.ChangeExtension(axisPath, ".TRE")) : o.OutputFile.Trim();
            if (outFile == null) throw new FormatException("Indique el fichero .TRE de salida.");
            List<SkewGroup> groups = !string.IsNullOrWhiteSpace(o.GroupsFile) ? TedFile.Read(Path.GetFullPath(o.GroupsFile.Trim())) : SkewGroups.ParseText(o.Groups);
            string err = SkewGroups.Validate(groups);
            if (err != null) throw new InvalidOperationException(err);
            var g = new CrossGenOptions { Left = o.Left, Right = o.Right, Ends = (CrossEnds)(int)o.Ends };
            var doc = CrossGenerate.GenerateSkewed(axis, surface, groups, g);
            if (doc.Profiles.Count == 0) throw new InvalidOperationException("No se ha obtenido ningún corte: el eje no corta la superficie.");
            string full = Path.GetFullPath(outFile);
            if (File.Exists(full) && o.Overwrite) File.Copy(full, Path.ChangeExtension(full, ".BAK"), true);
            TreFile.Write(doc, full, o.Overwrite);
            int vertices = doc.Profiles.Sum(p => p.Points.Count);
            return doc.Profiles.Count + " cortes esviados (" + vertices + " vértices) en " + full + ".";
        }

        [CommandMethod("ITCP", "ITTRAESVIADOS", CommandFlags.Modal)]
        public void SkewCmd()
        {
            try
            {
                var o = Cfg.Skew;
                if (!OptionsForm.Edit("Obtener transversales esviados a un .TRE", ref o, "Corta la superficie con rectas que pasan por el eje en cada PK, giradas el esviaje de su grupo (grados centesimales, −100 a 100) respecto de la normal, y guarda los cortes en un .TRE como el programa de referencia. Los grupos se editan en la tabla «Pks a generar» o se leen de un .TED.")) return;
                Cfg.Skew = o;
                string axisPath = "";
                PlanAxis axis;
                if (string.IsNullOrWhiteSpace(o.AxisFile)) { axis = PickAxis(out axisPath); if (axis == null) return; }
                else { axis = LoadAxisFile(o.AxisFile); axisPath = Path.GetFullPath(o.AxisFile.Trim()); }
                var surface = LoadSurfaceOrCurrent(o.SurfaceFile);
                CadUtil.Msg(RunSkew(o, axis, surface, axisPath));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
