using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.TransformCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Transformaciones de coordenadas locales (spec 024): sistemas locales (por puntos o parámetros), transformar puntos, dibujo y ficheros, y planas ↔ proyectadas.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Transforms</c>); aquí solo se piden los datos y se escribe el resultado en una transacción.
    /// </summary>
    public class TransformCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v, int d = 4) { return v.ToString("0." + new string('#', d), Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static TransformMethod ToMethod(MetodoTransformacion m) { return (TransformMethod)(int)m; }

        static TransformSettings Cfg { get { return AppSettings.Current.Transforms; } }

        static LocalTransform OpenNtr(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new FormatException("Indique el fichero de transformación (*.NTR).");
            var t = NtrFile.Read(path.Trim());
            Cfg.LastNtr = path.Trim();
            return t;
        }

        // ------------------------------------------------------------------ Sistemas locales

        static double Angle(string text, string what)
        {
            if (!AngleFormat.TryParseDms(text, out double rad)) throw new FormatException("El ángulo «" + text + "» (" + what + ") no es válido: use «grados min seg» o grados decimales.");
            return rad;
        }

        /// <summary>Transformación definida por los parámetros escritos en el cuadro.</summary>
        internal static LocalTransform FromParameters(TransformDefineOptions o)
        {
            var m = ToMethod(o.Method);
            var t = new LocalTransform(m);
            switch (m)
            {
                case TransformMethod.Translation2D: t.P[0] = o.Tx; t.P[1] = o.Ty; break;
                case TransformMethod.Translation3D: t.P[0] = o.Tx; t.P[1] = o.Ty; t.P[2] = o.Tz; break;
                case TransformMethod.Helmert2D: t.P[0] = o.Tx; t.P[1] = o.Ty; t.P[2] = o.Scale; t.P[3] = Angle(o.Rotation, "giro"); break;
                case TransformMethod.Helmert3D:
                    t.P[0] = o.Tx; t.P[1] = o.Ty; t.P[2] = o.Tz; t.P[3] = Angle(o.Rx, "RX"); t.P[4] = Angle(o.Ry, "RY"); t.P[5] = Angle(o.Rz, "RZ"); t.P[6] = o.Scale; break;
                case TransformMethod.Helmert2DVertical:
                case TransformMethod.Helmert2DVerticalSlopes:
                    t.P[0] = o.Tx; t.P[1] = o.Ty; t.P[2] = o.Scale; t.P[3] = Angle(o.Rotation, "giro"); t.P[4] = o.Tz;
                    if (m == TransformMethod.Helmert2DVerticalSlopes) { t.P[5] = o.Px; t.P[6] = o.Py; t.P[7] = o.X0; t.P[8] = o.Y0; }
                    break;
                default:
                    {
                        var nums = (o.Coefficients ?? "").Split(new[] { ' ', ',', ';', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => double.TryParse(s, NumberStyles.Float, Inv, out double v) ? v : double.NaN).ToList();
                        int need = m == TransformMethod.Affine2D ? 6 : 8;
                        if (nums.Count != need || nums.Any(double.IsNaN)) throw new FormatException("Escriba " + need + " coeficientes numéricos separados por espacios.");
                        for (int i = 0; i < need; i++) t.P[i] = nums[i];
                        double det = m == TransformMethod.Affine2D ? t.P[0] * t.P[4] - t.P[1] * t.P[3] : 1;
                        if (Math.Abs(det) < 1e-15) throw new FormatException("La transformación no es invertible (determinante 0).");
                        break;
                    }
            }
            if ((m == TransformMethod.Helmert2D || m == TransformMethod.Helmert3D || m >= TransformMethod.Helmert2DVertical) && (m == TransformMethod.Helmert3D ? t.P[6] : t.P[2]) <= 0)
                throw new FormatException("El valor de la escala es 0.");
            return t;
        }

        /// <summary>Líneas de resumen de una transformación para la línea de comandos.</summary>
        internal static List<string> Summary(LocalTransform t)
        {
            var lines = new List<string> { LocalTransform.DisplayName(t.Method) + ":" };
            var names = LocalTransform.ParameterNames(t.Method);
            int free = LocalTransform.FreeCount(t.Method);
            for (int i = 0; i < names.Length; i++)
            {
                bool angle = names[i] == "Rotation" || names[i] == "RX" || names[i] == "RY" || names[i] == "RZ";
                string v = angle ? AngleFormat.ToDms(t.P[i]) : F(t.P[i], 8);
                string d = t.Pairs.Count > 0 && t.Redundancy > 0 && i < free ? "  ± " + (angle ? AngleFormat.ToDms(t.StdDev[i], 2) : F(t.StdDev[i], 6)) : "";
                lines.Add("  " + names[i] + " = " + v + d);
            }
            if (t.Pairs.Count > 0)
            {
                lines.Add("  Pares de control: " + t.Pairs.Count(p => p.Used) + " usados de " + t.Pairs.Count + "; redundancia " + t.Redundancy + (t.Redundancy <= 0 ? " (sin redundancia: no hay control de errores)" : ""));
                lines.Add("  Error cuadrático medio: H " + F(t.MseH) + (t.UsesZ ? ", V " + F(t.MseV) + ", 3D " + F(t.Mse3D) : ""));
                lines.Add("  Residuo máximo: X " + F(t.MaxResX) + " (punto " + t.MaxResXName + "), Y " + F(t.MaxResY) + " (punto " + t.MaxResYName + ")" + (t.UsesZ ? ", Z " + F(t.MaxResZ) + " (punto " + t.MaxResZName + ")" : ""));
            }
            return lines;
        }

        /// <summary>Calcula (o lee) la transformación y escribe el .NTR y el informe si se piden. Devuelve la transformación.</summary>
        internal static LocalTransform RunDefine(TransformDefineOptions o, IList<ControlPair> drawingPairs, List<string> messages)
        {
            LocalTransform t;
            switch (o.Source)
            {
                case OrigenTransformacion.AbrirNtr: t = OpenNtr(o.OpenFile); break;
                case OrigenTransformacion.Parametros: t = FromParameters(o); break;
                case OrigenTransformacion.Dibujo:
                    if (drawingPairs == null || drawingPairs.Count == 0) throw new InvalidOperationException("No se ha designado ningún par de puntos.");
                    t = LocalTransformFit.Fit(drawingPairs, ToMethod(o.Method));
                    break;
                default:
                    {
                        if (string.IsNullOrWhiteSpace(o.SourceFile) || string.IsNullOrWhiteSpace(o.TargetFile)) throw new FormatException("Indique el fichero origen y el fichero destino.");
                        var errs = new List<string>();
                        var src = PairFiles.ReadPoints(o.SourceFile.Trim(), errs);
                        var dst = PairFiles.ReadPoints(o.TargetFile.Trim(), errs);
                        var warns = new List<string>();
                        var pairs = PairFiles.Match(src, dst, warns);
                        foreach (var w in errs.Concat(warns).Take(8)) messages.Add(w);
                        messages.Add(src.Count + " puntos de origen, " + dst.Count + " de destino y " + pairs.Count + " pares.");
                        t = LocalTransformFit.Fit(pairs, ToMethod(o.Method));
                        break;
                    }
            }
            messages.AddRange(Summary(t));
            if (!string.IsNullOrWhiteSpace(o.SaveFile))
            {
                NtrFile.Write(o.SaveFile.Trim(), t);
                Cfg.LastNtr = o.SaveFile.Trim();
                messages.Add("Transformación guardada en " + o.SaveFile.Trim());
            }
            if (!string.IsNullOrWhiteSpace(o.ReportFile))
            {
                string p = o.ReportFile.Trim();
                bool html = p.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".html", StringComparison.OrdinalIgnoreCase);
                string title = !string.IsNullOrWhiteSpace(o.SaveFile) ? Path.GetFileName(o.SaveFile.Trim()) : "";
                File.WriteAllText(p, html ? TransformReport.ToHtml(t, title) : TransformReport.ToText(t, title), new UTF8Encoding(!html));
                messages.Add("Informe escrito en " + p);
            }
            return t;
        }

        [CommandMethod("ITCP", "ITTRDEFINIR", CommandFlags.Modal)]
        public void DefineCmd()
        {
            try
            {
                var o = Cfg.Define;
                if (!OptionsForm.Edit("Sistemas locales: calcular una transformación", ref o,
                    "Calcula una transformación por mínimos cuadrados con pares de puntos (de dos ficheros o designados en el dibujo), la define por parámetros o abre un .NTR. Muestra los parámetros con su desviación, el error cuadrático medio y los residuos; puede guardar el .NTR y un informe.")) return;
                Cfg.Define = o; AppSettings.Save();
                List<ControlPair> pairs = null;
                if (o.Source == OrigenTransformacion.Dibujo)
                {
                    pairs = new List<ControlPair>();
                    for (int n = 1; ; n++)
                    {
                        if (!Prompts.Point("Punto origen " + n + " <Intro = terminar>: ", out Point3d a)) break;
                        if (!Prompts.Point("Punto destino " + n + ": ", out Point3d b)) break;
                        pairs.Add(new ControlPair(n.ToString(Inv), new XYZ(a.X, a.Y, a.Z), new XYZ(b.X, b.Y, b.Z)));
                    }
                }
                var msgs = new List<string>();
                try { RunDefine(o, pairs, msgs); }
                finally { foreach (var m in msgs) CadUtil.Msg(m); }
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Transformar puntos

        internal static string RunPoints(Database db, List<EditPoint> pts, LocalTransform t, TransformPointsOptions o)
        {
            var r = PointTransforms.Apply(pts, t, o.KeepOriginals, o.Prefix, (int)o.Level, o.Code);
            foreach (var w in r.Warnings.Distinct().Take(10)) CadUtil.Msg(w);
            if (r.IsEmpty) return "Transformar puntos: ningún punto cambia.";
            ApplyReport rep;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                rep = PointEditService.Apply(tr, db, r, AppSettings.Current.Points);
                tr.Commit();
            }
            return o.KeepOriginals ? rep.Added + " puntos creados con el prefijo «" + o.Prefix + "»." : rep.Modified + " puntos transformados.";
        }

        [CommandMethod("ITCP", "ITTRPUNTOS", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void PointsCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Points;
                if (string.IsNullOrWhiteSpace(o.NtrFile)) o.NtrFile = Cfg.LastNtr;
                var ids = Prompts.SelectOrAll("Designe los puntos <Intro = todos>: ", "INSERT");
                if (ids == null) return;
                if (!OptionsForm.Edit("Transformar puntos", ref o, "Aplica un .NTR a los puntos de IM-Terra del dibujo: los transforma o, con «Mantener los puntos originales», crea puntos nuevos con el prefijo, el nivel y el código elegidos (1 → T.1).")) return;
                Cfg.Points = o;
                var t = OpenNtr(o.NtrFile);
                List<EditPoint> pts;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    pts = ids.Length == 0 ? PointService.AllEditPoints(tr, db) : PointEditService.ReadIds(tr, ids);
                    tr.Commit();
                }
                if (pts.Count == 0) { CadUtil.Msg("No hay puntos de IM-Terra: impórtelos con ITPUNIMP."); return; }
                CadUtil.Msg(RunPoints(db, pts, t, o));
                if (Prompts.CurrentSurface(db, false) != null) CadUtil.Msg("Aviso: la superficie actual no refleja estos cambios; vuélvala a crear si hace falta.");
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ Transformar dibujo y planas ↔ proyectadas

        static string Report(TransformEntityReport r, string what)
        {
            var sb = new StringBuilder(r.Converted + " entidades " + what + ".");
            if (r.Unconverted > 0)
            {
                sb.Append(" " + r.Unconverted + " no convertidas" + (r.MovedToLayer > 0 ? " (" + r.MovedToLayer + " pasadas a la capa con prefijo)" : "") + ".");
            }
            return sb.ToString();
        }

        static void ShowErrors(TransformEntityReport r)
        {
            foreach (var kv in r.Reasons.OrderByDescending(k => k.Value).Take(8)) CadUtil.Msg("   " + kv.Value + " × " + kv.Key);
        }

        internal static TransformEntityReport RunDrawing(Database db, LocalTransform t, ElementosTransformar scope, string layers, ObjectId[] picked, bool move, string prefix)
        {
            TransformEntityReport rep;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = TransformService.Scope(tr, db, scope, layers, picked);
                rep = TransformService.Apply(tr, db, ids, t, move, prefix);
                tr.Commit();
            }
            return rep;
        }

        [CommandMethod("ITCP", "ITTRDIBUJO", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void DrawingCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Drawing;
                if (string.IsNullOrWhiteSpace(o.NtrFile)) o.NtrFile = Cfg.LastNtr;
                if (!OptionsForm.Edit("Transformar dibujo", ref o, "Aplica un .NTR a las entidades del dibujo. Líneas, polilíneas, puntos y caras 3D se mueven vértice a vértice (la cota no cambia en las transformaciones 2D). Con una semejanza (traslación, Helmert, homotecia) se transforma también el resto (círculos, arcos, textos, bloques); con afín, proyectiva o 2D+1D esas entidades, y las polilíneas con tramos curvos, quedan sin convertir y pueden pasar a una capa con prefijo.")) return;
                Cfg.Drawing = o;
                var t = OpenNtr(o.NtrFile);
                ObjectId[] picked = null;
                if (o.Scope == ElementosTransformar.Entidades) { picked = Prompts.Select("Designe las entidades a transformar: "); if (picked == null) return; }
                var rep = RunDrawing(db, t, o.Scope, o.Layers, picked, o.MoveUnconverted, o.Prefix);
                CadUtil.Msg(Report(rep, "transformadas con " + LocalTransform.DisplayName(t.Method)));
                ShowErrors(rep);
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        internal static string RunScale(Database db, ScaleConvertOptions o, bool toProjected, ObjectId[] picked, Point3d? designated)
        {
            TransformEntityReport rep; double ox, oy, k;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = TransformService.Scope(tr, db, o.Scope, o.Layers, picked);
                if (ids.Count == 0) throw new InvalidOperationException("No hay entidades que convertir.");
                switch (o.Origin)
                {
                    case OrigenHomotecia.Coordenadas: ox = o.OriginX; oy = o.OriginY; break;
                    case OrigenHomotecia.Designar:
                        if (designated == null) throw new InvalidOperationException("No se ha designado el origen.");
                        ox = designated.Value.X; oy = designated.Value.Y; break;
                    default:
                        var c = ScaleHomothety.Centroid(TransformService.RepresentativePoints(tr, ids)); ox = c.X; oy = c.Y; break;
                }
                k = o.FactorSource == OrigenFactorEscala.UTM ? ScaleHomothety.UtmFactor(ox) : o.Factor;
                var t = ScaleHomothety.AsTransform(ox, oy, k, toProjected);
                rep = TransformService.Apply(tr, db, ids, t, o.MoveUnconverted, o.Prefix);
                tr.Commit();
            }
            return Report(rep, (toProjected ? "pasadas a proyectadas" : "pasadas a planas") + " con factor " + F(toProjected ? k : 1 / k, 8) + " desde (" + F(ox, 3) + ", " + F(oy, 3) + ")");
        }

        void ScaleCmd(bool toProjected)
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Scale;
                string title = toProjected ? "Planas a proyectadas" : "Proyectadas a planas";
                if (!OptionsForm.Edit(title, ref o, "Escala las coordenadas X, Y desde un origen con el factor de escala de la proyección (homotecia de factor constante); la cota no cambia. " + (toProjected ? "Proyectadas = origen + factor · (planas − origen)." : "El comando inverso aplica 1/factor.") + " El manual de el programa de referencia advierte de que un Helmert suele ser más fiable.")) return;
                Cfg.Scale = o;
                ObjectId[] picked = null; Point3d? origin = null;
                if (o.Scope == ElementosTransformar.Entidades) { picked = Prompts.Select("Designe las entidades a convertir: "); if (picked == null) return; }
                if (o.Origin == OrigenHomotecia.Designar) { if (!Prompts.Point("Designe el origen de la escala: ", out Point3d p)) return; origin = p; }
                CadUtil.Msg(RunScale(db, o, toProjected, picked, origin));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITPLANAPROY", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void PlaneToProjectedCmd() { ScaleCmd(true); }

        [CommandMethod("ITCP", "ITPROYAPLANA", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ProjectedToPlaneCmd() { ScaleCmd(false); }

        // ------------------------------------------------------------------ Transformar fichero

        internal static string RunFile(TransformFileOptions o, LocalTransform t)
        {
            if (string.IsNullOrWhiteSpace(o.SourceFile) || string.IsNullOrWhiteSpace(o.TargetFile)) throw new FormatException("Indique el fichero origen y el fichero destino.");
            var r = PairFiles.TransformFile(o.SourceFile.Trim(), o.TargetFile.Trim(), t, o.Decimals);
            foreach (var e in r.Errors.Take(8)) CadUtil.Msg(e);
            return r.Read + " puntos leídos y " + r.Transformed + " transformados en " + o.TargetFile.Trim() + ".";
        }

        [CommandMethod("ITCP", "ITTRFICHERO", CommandFlags.Modal)]
        public void FileCmd()
        {
            try
            {
                var o = Cfg.File;
                if (string.IsNullOrWhiteSpace(o.NtrFile)) o.NtrFile = Cfg.LastNtr;
                if (!OptionsForm.Edit("Transformar fichero de puntos", ref o, "Aplica un .NTR a un fichero de puntos («número X Y [Z]»). El fichero destino se crea con espacio como separador y se sobrescribe si existe.")) return;
                Cfg.File = o;
                var t = OpenNtr(o.NtrFile);
                CadUtil.Msg(RunFile(o, t));
                AppSettings.Save();
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
