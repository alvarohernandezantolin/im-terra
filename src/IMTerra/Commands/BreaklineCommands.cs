using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.BreaklineCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Líneas de rotura (spec 050): crearlas a partir de los puntos, contorno e islas, desplazada paralela, modificarlas, pasarlas a 2D o a 3D y darles
    /// las cotas de la superficie. Cada orden tiene sus rutinas sin cuadros ni clics, que usa también la sonda ITPRUEBA050; todo lo que hace una orden se
    /// deshace con un solo U.
    /// </summary>
    public class BreaklineCommands
    {
        const double OnVertex = 0.001;
        public const string ContourLayer = "ROT-CONTORNO", IslandLayer = "ROT-ISLAS";
        const int ContourColor = 4, IslandColor = 141;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) { return v.ToString("0.###", Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static BreaklineSettings Settings { get { return AppSettings.Current.LineasRotura; } }

        static string Count(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }

        // ------------------------------------------------------------------ dibujar

        static void Warnings(IEnumerable<string> warnings)
        {
            foreach (var w in warnings) CadUtil.Msg("** " + w);
        }

        /// <summary>Crea una línea de rotura 3D; la capa se crea si falta.</summary>
        internal static string RunDraw(Database db, IList<XYZ> pts, bool closed, string layerName, int color, string linetype)
        {
            if (pts.Count < 2) throw new InvalidOperationException("La línea necesita al menos dos puntos.");
            closed = closed && pts.Count >= 3;
            var warnings = new List<string>();
            string layer = BreaklineService.EnsureBreakLayer(db, layerName, color, linetype, warnings);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                BreaklineService.AddLine(tr, db, pts, closed, layer);
                tr.Commit();
            }
            return string.Join("", warnings.Select(w => "** " + w + "\n")) + "Línea de " + pts.Count + " vértices" + (closed ? ", cerrada," : "") + " en la capa " + layer + ".";
        }

        static string Draw(Database db, IList<XYZ> pts, bool closed, BreakLineOptions o) { return RunDraw(db, pts, closed, o.Layer, o.Color, o.Linetype); }

        static void NoZNote(IEnumerable<PointRecord> used)
        {
            var without = used.Where(p => !p.HasZ).Select(p => p.Name).Distinct().ToList();
            if (without.Count > 0) CadUtil.Msg("** Puntos sin cota, que van a 0: " + string.Join(", ", without.Take(10)) + (without.Count > 10 ? "…" : "") + ".");
        }

        static List<PointRecord> RequirePoints(Database db, bool onlyVisible)
        {
            var points = BreaklineService.ReadPoints(db, onlyVisible);
            if (points.Count == 0) CadUtil.Msg(onlyVisible ? "No hay puntos visibles en el dibujo." : "No hay puntos en el dibujo.");
            return points.Count == 0 ? null : points;
        }

        /// <summary>Una línea dibujada indicando puntos.</summary>
        internal sealed class DrawnLine
        {
            public List<XYZ> Pts = new List<XYZ>();
            /// <summary>El código del punto de cada vértice (vacío en los intermedios de un arco).</summary>
            public List<string> Codes = new List<string>();
            public bool Closed;
            /// <summary>Cuántos vértices añadió cada paso, para deshacer.</summary>
            public Stack<int> Steps = new Stack<int>();
            public List<PointRecord> Used = new List<PointRecord>();

            /// <summary>Añade el punto, salvo que sea donde ya acaba la línea.</summary>
            public bool Add(PointRecord p)
            {
                var v = PointSequence.Vertex(p);
                if (Pts.Count > 0 && CurveGeom.Dist(Pts[Pts.Count - 1], v) < 1e-9) return false;
                Pts.Add(v); Codes.Add(p.Code ?? ""); Used.Add(p); Steps.Push(1);
                return true;
            }

            /// <summary>El arco desde el último vértice, pasando por <paramref name="mid"/> hasta <paramref name="end"/> (D-2).</summary>
            public bool AddArc(PointRecord mid, PointRecord end, double maxSag)
            {
                if (Pts.Count == 0) return false;
                var arc = ThreePointArc.Build(Pts[Pts.Count - 1], PointSequence.Vertex(mid), PointSequence.Vertex(end), maxSag);
                if (CurveGeom.Dist(arc[0], arc[arc.Count - 1]) < 1e-9) return false;
                for (int i = 1; i < arc.Count; i++) { Pts.Add(arc[i]); Codes.Add(i == arc.Count - 1 ? end.Code ?? "" : ""); }
                Used.Add(mid); Used.Add(end); Steps.Push(arc.Count - 1);
                return true;
            }

            public bool Undo()
            {
                if (Steps.Count == 0) return false;
                int n = Steps.Pop();
                Pts.RemoveRange(Pts.Count - n, n);
                Codes.RemoveRange(Codes.Count - n, n);
                return true;
            }
        }

        static bool NearestPoint(IList<PointRecord> points, string message, out PointRecord point)
        {
            point = null;
            if (!Prompts.Point(message, out var at)) return false;
            point = PointSequence.Nearest(points, at.X, at.Y);
            return point != null;
        }

        /// <summary>El cuadro de capa de «Por números» y «Por intervalo», sin la flecha de los arcos; lo elegido se recuerda con lo de «Punto más cercano».</summary>
        static BreakLineOptions EditLayer(string title, string help)
        {
            var kept = Settings.Lines;
            var o = new BreakLineOptions { Layer = kept.Layer, Color = kept.Color, Linetype = kept.Linetype };
            if (!OptionsForm.Edit(title, ref o, help)) return null;
            kept.Layer = o.Layer; kept.Color = o.Color; kept.Linetype = o.Linetype;
            AppSettings.Save();
            return o;
        }

        static void PickLayer(BreakLineOptions o)
        {
            var peo = new PromptEntityOptions("\nDesigne una entidad de la capa: ") { AllowObjectOnLockedLayer = true };
            var r = CadUtil.Ed.GetEntity(peo);
            if (r.Status != PromptStatus.OK) return;
            using (var tr = CadUtil.Doc.Database.TransactionManager.StartOpenCloseTransaction())
                o.Layer = ((Entity)tr.GetObject(r.ObjectId, OpenMode.ForRead)).Layer;
            AppSettings.Save();
            CadUtil.Msg("Capa de las líneas: " + o.Layer + ".");
        }

        /// <summary>
        /// Pide los vértices de una línea tomando cada vez el punto más cercano (RF-1). Devuelve null para terminar la orden (Intro en el primer punto o
        /// Esc); <paramref name="layerOptions"/> distinto de null ofrece la opción «Capa».
        /// </summary>
        static DrawnLine AskLine(IList<PointRecord> points, double maxSag, BreakLineOptions layerOptions)
        {
            var ed = CadUtil.Doc.Editor;
            var line = new DrawnLine();
            using (var marks = new TempGraphics())
            {
                while (true)
                {
                    marks.RemoveLast();
                    if (line.Pts.Count > 1) marks.AddPolyline(line.Pts, 3);
                    bool first = line.Pts.Count == 0;
                    string keywords = first ? (layerOptions != null ? "Capa" : null) : "Cerrar Deshacer Arco";
                    // BricsCAD recorta lo que va detrás de las opciones entre corchetes: las indicaciones van delante
                    string msg = first
                        ? (layerOptions != null ? "\nPrimer punto (Intro termina) o [Capa]: " : "\nPrimer punto <terminar>: ")
                        : "\nOtro punto (Intro acaba la línea) o [Cerrar/Deshacer/Arco]: ";
                    var ppo = new PromptPointOptions(msg) { AllowNone = true };
                    if (keywords != null) ppo.SetMessageAndKeywords(msg, keywords);
                    if (!first)
                    {
                        var last = line.Pts[line.Pts.Count - 1];
                        ppo.UseBasePoint = true;
                        ppo.BasePoint = new Point3d(last.X, last.Y, 0).TransformBy(ed.CurrentUserCoordinateSystem.Inverse());
                    }
                    var r = ed.GetPoint(ppo);
                    if (r.Status == PromptStatus.Keyword)
                    {
                        if (r.StringResult == "Capa") PickLayer(layerOptions);
                        else if (r.StringResult == "Deshacer") line.Undo();
                        else if (r.StringResult == "Cerrar")
                        {
                            if (line.Pts.Count < 3) { CadUtil.Msg("** Para cerrar hacen falta tres vértices."); continue; }
                            line.Closed = true;
                            return line;
                        }
                        else if (r.StringResult == "Arco")
                        {
                            if (!NearestPoint(points, "Punto de paso del arco: ", out var mid)) continue;
                            if (!NearestPoint(points, "Punto final del arco: ", out var end)) continue;
                            if (!line.AddArc(mid, end, maxSag)) CadUtil.Msg("** El arco empieza y acaba en el mismo punto.");
                        }
                        continue;
                    }
                    if (r.Status == PromptStatus.None) return first ? null : line;
                    if (r.Status != PromptStatus.OK) return null;
                    var at = r.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    line.Add(PointSequence.Nearest(points, at.X, at.Y));
                }
            }
        }

        [CommandMethod("ITCP", "ITROTPUNTO", CommandFlags.Modal)]
        public void NearestCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var points = RequirePoints(db, true);
                if (points == null) return;
                var o = Settings.Lines;
                if (!OptionsForm.Edit("Línea de rotura por punto más cercano", ref o, "Cada punto que indique toma el punto topográfico más cercano. Intro acaba la línea y pide otra; Intro en el primer punto termina.")) return;
                Settings.Lines = o;
                AppSettings.Save();
                while (true)
                {
                    var line = AskLine(points, o.ArcSag, o);
                    if (line == null) return;
                    if (line.Pts.Count < 2) { CadUtil.Msg("** La línea necesita al menos dos puntos."); continue; }
                    NoZNote(line.Used);
                    CadUtil.Msg(Draw(db, line.Pts, line.Closed, o));
                    CadUtil.Ed.UpdateScreen();
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        static void BoundaryCommand(string layer, int color, string what)
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var points = RequirePoints(db, true);
                if (points == null) return;
                CadUtil.Msg(what + " en la capa " + layer + ": indique los puntos; Intro la cierra.");
                var line = AskLine(points, Settings.Lines.ArcSag, null);
                if (line == null) return;
                if (line.Pts.Count < 3) { CadUtil.Msg("** Hacen falta al menos tres puntos."); return; }
                NoZNote(line.Used);
                CadUtil.Msg(RunDraw(db, line.Pts, true, layer, color, "Continuous"));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITROTCONTORNO", CommandFlags.Modal)]
        public void ContourCmd() { BoundaryCommand(ContourLayer, ContourColor, "Línea de contorno"); }

        [CommandMethod("ITCP", "ITROTISLAS", CommandFlags.Modal)]
        public void IslandCmd() { BoundaryCommand(IslandLayer, IslandColor, "Isla"); }

        // ------------------------------------------------------------------ por números

        /// <summary>La línea que se va tecleando por nombres de punto (RF-3). Un punto que se llame como una orden manda sobre ella.</summary>
        internal sealed class TypedLine
        {
            public List<PointRecord> Points = new List<PointRecord>();
            public bool Closed;

            /// <summary>Atiende lo tecleado; devuelve verdadero cuando la línea ha terminado (cerrada).</summary>
            public bool Enter(IList<PointRecord> all, string text, out string message)
            {
                message = null;
                var p = PointSequence.ByName(all, text, out int repeated);
                if (p != null)
                {
                    if (!PointSequence.Append(Points, p)) message = "Es el mismo punto que el anterior.";
                    else if (repeated > 0) message = "** Hay " + (repeated + 1) + " puntos llamados " + p.Name + ": se usa el primero.";
                    return false;
                }
                string command = (text ?? "").Trim().ToUpperInvariant();
                if (command == "C")
                {
                    if (Points.Count < 3) { message = "** Para cerrar hacen falta tres puntos."; return false; }
                    Closed = true;
                    return true;
                }
                if (command == "D")
                {
                    if (Points.Count > 0) Points.RemoveAt(Points.Count - 1);
                    else message = "No hay nada que deshacer.";
                    return false;
                }
                message = "** Número de punto inválido: no hay ningún punto «" + (text ?? "").Trim() + "».";
                return false;
            }
        }

        static string AskText(string message)
        {
            var r = CadUtil.Ed.GetString(new PromptStringOptions("\n" + message) { AllowSpaces = false });
            return r.Status == PromptStatus.OK ? r.StringResult.Trim() : null;
        }

        [CommandMethod("ITCP", "ITROTNUM", CommandFlags.Modal)]
        public void NumbersCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var points = RequirePoints(db, false);
                if (points == null) return;
                var o = EditLayer("Línea de rotura por números de punto", "Teclee los números de los puntos. C cierra, D deshace el último e Intro acaba la línea; Intro en el primer punto termina.");
                if (o == null) return;
                while (true)
                {
                    var line = new TypedLine();
                    using (var marks = new TempGraphics())
                        while (true)
                        {
                            marks.RemoveLast();
                            if (line.Points.Count > 1) marks.AddPolyline(line.Points.Select(PointSequence.Vertex).ToList(), 3);
                            CadUtil.Ed.UpdateScreen();
                            string text = AskText(line.Points.Count == 0 ? "Primer punto <terminar>: " : "Otro punto (C = cerrar, D = deshacer; Intro acaba la línea): ");
                            if (text == null) return;
                            if (text.Length == 0) break;
                            bool done = line.Enter(points, text, out string message);
                            if (message != null) CadUtil.Msg(message);
                            if (done) break;
                        }
                    if (line.Points.Count == 0) return;
                    if (line.Points.Count < 2) { CadUtil.Msg("** La línea necesita al menos dos puntos."); continue; }
                    NoZNote(line.Points);
                    CadUtil.Msg(Draw(db, line.Points.Select(PointSequence.Vertex).ToList(), line.Closed, o));
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ por intervalo

        internal static string RunInterval(Database db, string start, string end, int step, BreakLineOptions o)
        {
            var all = BreaklineService.ReadPoints(db, false);
            var r = PointSequence.Interval(all, start, end, step);
            if (r.Error != null) throw new InvalidOperationException(r.Error);
            var names = new HashSet<string>(r.Points.Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
            if (all.Count(p => names.Contains(p.Name ?? "")) > r.Points.Count) CadUtil.Msg("** Hay puntos de la serie con el mismo nombre: se usa el primero de cada uno.");
            NoZNote(r.Points);
            return Draw(db, r.Points.Select(PointSequence.Vertex).ToList(), false, o);
        }

        [CommandMethod("ITCP", "ITROTINT", CommandFlags.Modal)]
        public void IntervalCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                if (RequirePoints(db, false) == null) return;
                var o = EditLayer("Línea de rotura por intervalo", "Une los puntos de una serie numérica. Se pide una línea tras otra; Intro en el punto inicial termina.");
                if (o == null) return;
                while (true)
                {
                    string start = AskText("Punto inicial <terminar>: ");
                    if (string.IsNullOrEmpty(start)) return;
                    string end = AskText("Punto final: ");
                    if (string.IsNullOrEmpty(end)) return;
                    int def = PointSequence.DefaultStep(start, end);
                    var pio = new PromptIntegerOptions("\nIntervalo <" + def + ">: ") { AllowNone = true };
                    var r = CadUtil.Ed.GetInteger(pio);
                    if (r.Status != PromptStatus.OK && r.Status != PromptStatus.None) return;
                    try { CadUtil.Msg(RunInterval(db, start, end, r.Status == PromptStatus.OK ? r.Value : def, o)); }
                    catch (InvalidOperationException ex) { CadUtil.Msg("** " + ex.Message); }
                    CadUtil.Ed.UpdateScreen();
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ por código

        internal static string RunCode(Database db, CodeBreakOptions o)
        {
            string code = (o.Code ?? "").Trim();
            if (code.Length == 0) throw new InvalidOperationException("Escriba o elija el código.");
            var result = CodeBreaklines.Build(BreaklineService.ReadPoints(db, true), code, o.Consecutive);
            if (result.Matched == 0) throw new InvalidOperationException("No hay ningún punto visible con el código «" + code + "».");
            if (result.Lines.Count == 0) throw new InvalidOperationException("Con el código «" + code + "» no sale ninguna línea: " + Count(result.Matched, "punto, que no basta.", "puntos sueltos."));
            var warnings = new List<string>();
            string layer = BreaklineService.EnsureBreakLayer(db, string.IsNullOrWhiteSpace(o.Layer) ? code : o.Layer, o.Color, o.Linetype, warnings);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var line in result.Lines) BreaklineService.AddLine(tr, db, line.Points.Select(PointSequence.Vertex).ToList(), line.Closed, layer);
                tr.Commit();
            }
            Warnings(warnings);
            NoZNote(result.Lines.SelectMany(l => l.Points));
            var sb = new StringBuilder();
            sb.Append(Count(result.Lines.Count, "línea dibujada", "líneas dibujadas")).Append(" con el código ").Append(code)
              .Append(" en la capa ").Append(layer).Append(" (").Append(Count(result.Matched, "punto", "puntos")).Append(").");
            if (result.Singles > 0) sb.Append("\n  ").Append(Count(result.Singles, "punto suelto no forma línea.", "puntos sueltos no forman línea."));
            if (result.ArcMarks > 0) sb.Append("\n  ** ").Append(Count(result.ArcMarks, "punto tiene marca de arco y se ha unido con rectas", "puntos tienen marca de arco y se han unido con rectas")).Append(": los arcos los dibuja «Dibujar por códigos» (ITPUNCOD).");
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITROTCOD", CommandFlags.Modal)]
        public void CodeCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var points = RequirePoints(db, true);
                if (points == null) return;
                CodeBreakOptions.DrawingCodes = CodeBreaklines.CodesIn(points);
                var o = Settings.Codes;
                if (!OptionsForm.Edit("Líneas de rotura por código", ref o, "Une en orden de número los puntos del código. Sin capa, la línea va a una capa con el nombre del código.")) return;
                Settings.Codes = o;
                AppSettings.Save();
                CadUtil.Msg(RunCode(db, o));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ desplazada paralela

        /// <summary>La línea base de una paralela a partir de una entidad (los arcos, divididos).</summary>
        internal static DrawnLine ReadBase(Database db, ObjectId id, double maxSag)
        {
            var res = new DrawnLine();
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var c = tr.GetObject(id, OpenMode.ForRead) as Curve;
                if (c is Line line)
                {
                    res.Pts = ContourEditService.RealVertices(tr, line);
                }
                else
                {
                    var source = BreaklineService.Read(tr, id, out string why, true);
                    if (source == null) throw new InvalidOperationException("No se puede usar como línea base: las líneas que " + why + " no sirven.");
                    res.Pts = source.Flatten(maxSag);
                    res.Closed = source.Closed;
                }
            }
            var points = BreaklineService.ReadPoints(db, false);
            foreach (var v in res.Pts)
            {
                var p = PointSequence.Nearest(points, v.X, v.Y);
                res.Codes.Add(p != null && CurveGeom.Dist(PointSequence.Vertex(p), v) <= OnVertex ? p.Code ?? "" : "");
            }
            return res;
        }

        internal static string RunParallel(Database db, DrawnLine baseLine, XYZ side, double startSeparation, double endSeparation, BreakParallelOptions o, IList<double> manual)
        {
            var result = ParallelLine.Build(baseLine.Pts, baseLine.Closed, new ParallelOptions
            {
                Left = ParallelLine.IsLeft(baseLine.Pts, baseLine.Closed, side),
                StartSeparation = startSeparation,
                EndSeparation = endSeparation,
                Heights = (ParallelHeights)(int)o.Heights,
                Value = o.Heights == CotasParalela.Desplazar ? o.Increment : o.Heights == CotasParalela.Constante ? o.Elevation : o.Slope,
                Manual = manual,
                Codes = baseLine.Codes
            });
            var warnings = new List<string>();
            string layer = BreaklineService.EnsureBreakLayer(db, string.IsNullOrWhiteSpace(o.Layer) ? "ROT-PARALELA" : o.Layer, o.Color, "Continuous", warnings);
            Tuple<int, int> numbers = null;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                BreaklineService.AddLine(tr, db, result.Points, result.Closed, layer);
                if (o.CreatePoints) numbers = BreaklineService.AddPoints(tr, db, result.Points, (int)o.Level, o.PointCode);
                tr.Commit();
            }
            Warnings(warnings);
            var sb = new StringBuilder("Paralela de " + result.Points.Count + " vértices en la capa " + layer + ".");
            if (numbers != null) sb.Append("\n  ").Append(result.Points.Count).Append(" puntos creados (del ").Append(numbers.Item1).Append(" al ").Append(numbers.Item2).Append(").");
            if (result.Bevels > 0) sb.Append("\n  ** ").Append(Count(result.Bevels, "esquina muy aguda se ha achaflanado.", "esquinas muy agudas se han achaflanado."));
            if (o.Heights == CotasParalela.Codigos && result.WithoutNumber > 0) sb.Append("\n  ** ").Append(Count(result.WithoutNumber, "vértice sin número en el código conserva su cota.", "vértices sin número en el código conservan su cota."));
            return sb.ToString();
        }

        /// <summary>Las cotas a mano, vértice a vértice, con «Atrás»; Intro deja la original. Null si se cancela.</summary>
        static double[] AskHeights(IList<XYZ> pts)
        {
            var res = Enumerable.Repeat(double.NaN, pts.Count).ToArray();
            using (var marks = new TempGraphics())
                for (int i = 0; i < pts.Count; )
                {
                    marks.RemoveLast();
                    marks.AddPolyline(Square(pts[i]), 2, true, 0, ContourEditService.HighlightWidth() / 2);
                    CadUtil.Ed.UpdateScreen();
                    double current = double.IsNaN(res[i]) ? pts[i].Z : res[i];
                    string msg = "\nCota del vértice " + (i + 1) + " de " + pts.Count + " <" + current.ToString("0.000", Inv) + "> o [Atrás]: ";
                    var pdo = new PromptDoubleOptions(msg) { AllowNone = true };
                    pdo.SetMessageAndKeywords(msg, "Atrás");
                    var r = CadUtil.Ed.GetDouble(pdo);
                    if (r.Status == PromptStatus.Keyword) { i = Math.Max(0, i - 1); continue; }
                    if (r.Status == PromptStatus.OK) res[i] = r.Value;
                    else if (r.Status != PromptStatus.None) return null;
                    i++;
                }
            return res;
        }

        /// <summary>Un cuadradito alrededor de un vértice, para señalarlo.</summary>
        static List<XYZ> Square(XYZ p)
        {
            double s = Math.Max(0.001, ContourEditService.HighlightWidth() * 1.5);
            return new List<XYZ> { new XYZ(p.X - s, p.Y - s, 0), new XYZ(p.X + s, p.Y - s, 0), new XYZ(p.X + s, p.Y + s, 0), new XYZ(p.X - s, p.Y + s, 0) };
        }

        static bool AskSeparations(out double start, out double end)
        {
            start = end = 0;
            const string msg = "\nSeparación o [Extremos]: ";
            var pdo = new PromptDoubleOptions(msg) { AllowNone = false };
            pdo.SetMessageAndKeywords(msg, "Extremos");
            var r = CadUtil.Ed.GetDouble(pdo);
            if (r.Status == PromptStatus.OK) { start = end = r.Value; return true; }
            if (r.Status != PromptStatus.Keyword) return false;
            var first = CadUtil.Ed.GetDouble(new PromptDoubleOptions("\nSeparación inicial: "));
            if (first.Status != PromptStatus.OK) return false;
            var last = CadUtil.Ed.GetDouble(new PromptDoubleOptions("\nSeparación final: "));
            if (last.Status != PromptStatus.OK) return false;
            start = first.Value; end = last.Value;
            return true;
        }

        [CommandMethod("ITCP", "ITROTPARALELA", CommandFlags.Modal)]
        public void ParallelCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Settings.Parallel;
                if (!OptionsForm.Edit("Desplazada paralela", ref o, "Crea una línea paralela a otra. Después se pide el lado y la separación (o una distinta en cada extremo).")) return;
                Settings.Parallel = o;
                AppSettings.Save();

                DrawnLine baseLine;
                if (o.Source == OrigenParalela.Puntos)
                {
                    var points = RequirePoints(db, true);
                    if (points == null) return;
                    CadUtil.Msg("Dibuje la línea base indicando sus puntos (no se guarda).");
                    baseLine = AskLine(points, Settings.Lines.ArcSag, null);
                    if (baseLine == null || baseLine.Pts.Count < 2) return;
                    NoZNote(baseLine.Used);
                }
                else
                {
                    var r = ContourEditCommands.PickPolyline("Designe la línea base: ", null, true);
                    if (r.Status != PromptStatus.OK) return;
                    baseLine = ReadBase(db, r.ObjectId, BreaklineService.ArcSag);
                }

                using (var marks = new TempGraphics())
                {
                    marks.AddPolyline(baseLine.Pts, 3, baseLine.Closed);
                    if (!Prompts.Point("Lado al que va la paralela: ", out var at)) return;
                    if (!AskSeparations(out double start, out double end)) return;
                    double[] manual = null;
                    if (o.Heights == CotasParalela.Manual && (manual = AskHeights(baseLine.Pts)) == null) return;
                    CadUtil.Msg(RunParallel(db, baseLine, new XYZ(at.X, at.Y, 0), start, end, o, manual));
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ modificar líneas

        internal static string RunMove(Database db, ObjectId id, int vertex, PointRecord point)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var poly = ContourEditService.ReadEditable(tr, id);
                ContourEditService.Apply(tr, id, CurveVertexEdit.Move(poly.Line, vertex, PointSequence.Vertex(point)));
                tr.Commit();
            }
            return "Vértice movido al punto " + point.Name + ".";
        }

        internal static string RunInsert(Database db, ObjectId id, int segment, PointRecord point)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var poly = ContourEditService.ReadEditable(tr, id);
                ContourEditService.Apply(tr, id, CurveVertexEdit.InsertVertex(poly.Line, segment, PointSequence.Vertex(point)));
                tr.Commit();
            }
            return "Vértice añadido en el punto " + point.Name + ".";
        }

        internal static string RunRemove(Database db, ObjectId id, int vertex)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var poly = ContourEditService.ReadEditable(tr, id);
                ContourEditService.Apply(tr, id, CurveVertexEdit.RemoveAt(poly.Line, vertex));
                tr.Commit();
            }
            return "Vértice borrado.";
        }

        /// <summary>Añade a la primera la segunda, que se borra, si comparten un extremo (RF-12).</summary>
        internal static string RunJoin(Database db, ObjectId id, ObjectId otherId)
        {
            if (id == otherId) throw new InvalidOperationException("No se han unido las polilíneas: es la misma.");
            int added;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var poly = ContourEditService.ReadEditable(tr, id);
                var other = BreaklineService.Read(tr, otherId, out string why);
                if (other == null) throw new InvalidOperationException("No se han unido las polilíneas: las que " + why + " no se pueden unir.");
                if (other.Closed) throw new InvalidOperationException("No se han unido las polilíneas: las dos tienen que ser abiertas.");
                var target = (Curve)tr.GetObject(id, OpenMode.ForRead);
                List<XYZ> pts = other.Pts;
                List<double> bulges = other.Bulges;
                if (target is Polyline3d) { pts = other.Flatten(BreaklineService.ArcSag); bulges = null; }
                else
                {
                    // en la primera, los arcos van en su propio sentido: si está reflejada, al revés que vistos desde arriba
                    var normal = target is Polyline light ? light.Normal : ((Polyline2d)target).Normal;
                    if (normal.Z < 0) bulges = bulges.Select(b => -b).ToList();
                }
                var edit = CurveVertexEdit.Join(poly.Line, pts, bulges, OnVertex);
                added = edit.Added;
                ContourEditService.Apply(tr, id, edit);
                tr.GetObject(otherId, OpenMode.ForWrite).Erase();
                tr.Commit();
            }
            return Count(added, "vértice añadido.", "vértices añadidos.");
        }

        /// <summary>El vértice y el tramo que se están señalando.</summary>
        internal struct EditCursor
        {
            public int Vertex, Segment;

            /// <summary>Pasa al vértice siguiente (o al anterior), dando la vuelta; el tramo es el que se acaba de recorrer.</summary>
            public static EditCursor Walk(CurveLine line, EditCursor at, int delta)
            {
                int n = line.Count, segments = CurveVertexEdit.SegmentCount(line);
                int vertex = ((at.Vertex + delta) % n + n) % n;
                int segment = delta > 0 ? vertex - 1 : vertex;
                if (line.Closed) segment = (segment + segments) % segments;
                else segment = Math.Max(0, Math.Min(segments - 1, segment));
                return new EditCursor { Vertex = vertex, Segment = segment };
            }

            public EditCursor Clamp(CurveLine line)
            {
                return new EditCursor { Vertex = Math.Max(0, Math.Min(line.Count - 1, Vertex)), Segment = Math.Max(0, Math.Min(CurveVertexEdit.SegmentCount(line) - 1, Segment)) };
            }
        }

        static EditablePolyline Reread(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction()) return ContourEditService.ReadEditable(tr, id);
        }

        static void Highlight(Database db, TempGraphics marks, EditablePolyline poly, EditCursor at, ref int shown)
        {
            while (shown > 0) { marks.RemoveLast(); shown--; }
            List<XYZ> path;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction()) path = ContourEditService.SegmentPath(tr, poly, at.Segment);
            marks.AddPolyline(path, 6, false, path[0].Z, ContourEditService.HighlightWidth());
            marks.AddPolyline(Square(poly.Line.Pts[at.Vertex]), 2, true, poly.Line.Pts[at.Vertex].Z, ContourEditService.HighlightWidth() / 2);
            shown = 2;
            CadUtil.Ed.UpdateScreen();
        }

        static PromptPointResult AskPoint(string message, string keywords)
        {
            var ppo = new PromptPointOptions("\n" + message) { AllowNone = true };
            if (keywords != null) ppo.SetMessageAndKeywords("\n" + message, keywords);
            return CadUtil.Ed.GetPoint(ppo);
        }

        static Point3d World(PromptPointResult r) { return r.Value.TransformBy(CadUtil.Doc.Editor.CurrentUserCoordinateSystem); }

        /// <summary>La edición de una polilínea ya designada. Devuelve falso si se cancela la orden.</summary>
        static bool EditLine(Database db, ObjectId id, EditCursor at, IList<PointRecord> points)
        {
            using (var marks = new TempGraphics())
            {
                int shown = 0;
                while (true)
                {
                    var poly = Reread(db, id);
                    at = at.Clamp(poly.Line);
                    Highlight(db, marks, poly, at, ref shown);
                    var r = AskPoint("Punto adonde mover el vértice señalado (Intro: otra polilínea) o [Insertar/Borrar/Siguiente/Anterior/Unir]: ", "Insertar Borrar Siguiente Anterior Unir");
                    try
                    {
                        if (r.Status == PromptStatus.None) return true;
                        if (r.Status == PromptStatus.OK)
                        {
                            if (points.Count == 0) { CadUtil.Msg("** No hay puntos visibles a los que mover el vértice."); continue; }
                            var p = World(r);
                            CadUtil.Msg(RunMove(db, id, at.Vertex, PointSequence.Nearest(points, p.X, p.Y)));
                            continue;
                        }
                        if (r.Status != PromptStatus.Keyword) return false;
                        switch (r.StringResult)
                        {
                            case "Siguiente": at = EditCursor.Walk(poly.Line, at, 1); break;
                            case "Anterior": at = EditCursor.Walk(poly.Line, at, -1); break;
                            case "Insertar":
                                if (points.Count == 0) { CadUtil.Msg("** No hay puntos visibles que insertar."); break; }
                                while (true)
                                {
                                    poly = Reread(db, id);
                                    at = at.Clamp(poly.Line);
                                    Highlight(db, marks, poly, at, ref shown);
                                    var i = AskPoint("Punto del vértice nuevo (Intro: volver) o [Siguiente/Anterior]: ", "Siguiente Anterior");
                                    if (i.Status == PromptStatus.Keyword) { at = EditCursor.Walk(poly.Line, at, i.StringResult == "Anterior" ? -1 : 1); continue; }
                                    if (i.Status == PromptStatus.None) break;
                                    if (i.Status != PromptStatus.OK) return false;
                                    var p = World(i);
                                    CadUtil.Msg(RunInsert(db, id, at.Segment, PointSequence.Nearest(points, p.X, p.Y)));
                                    at.Vertex = at.Segment + 1;
                                }
                                break;
                            case "Borrar":
                                while (true)
                                {
                                    poly = Reread(db, id);
                                    at = at.Clamp(poly.Line);
                                    Highlight(db, marks, poly, at, ref shown);
                                    var b = AskPoint("Designe el vértice que se borra <volver>: ", null);
                                    if (b.Status == PromptStatus.None) break;
                                    if (b.Status != PromptStatus.OK) return false;
                                    var p = World(b);
                                    int vertex = CurveVertexEdit.NearestVertex(poly.Line, new XYZ(p.X, p.Y, 0));
                                    CadUtil.Msg(RunRemove(db, id, vertex));
                                    at = new EditCursor { Vertex = vertex, Segment = Math.Max(0, vertex - 1) };
                                }
                                break;
                            case "Unir":
                                var u = ContourEditCommands.PickPolyline("Designe la polilínea que se une: ");
                                if (u.Status == PromptStatus.OK) CadUtil.Msg(RunJoin(db, id, u.ObjectId));
                                break;
                        }
                    }
                    catch (InvalidOperationException ex) { CadUtil.Msg("** " + ex.Message); }
                }
            }
        }

        [CommandMethod("ITCP", "ITROTMODIFICAR", CommandFlags.Modal)]
        public void ModifyCmd()
        {
            try
            {
                var doc = CadUtil.Doc;
                var db = doc.Database;
                var points = BreaklineService.ReadPoints(db, true);
                while (true)
                {
                    var r = ContourEditCommands.PickPolyline("Designe la polilínea por un tramo <terminar>: ");
                    if (r.Status != PromptStatus.OK) return;
                    try
                    {
                        var pick = r.PickedPoint.TransformBy(doc.Editor.CurrentUserCoordinateSystem);
                        EditCursor at;
                        using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                        {
                            var poly = ContourEditService.ReadEditable(tr, r.ObjectId);
                            int segment = ContourEditService.SegmentAt(tr, poly, pick);
                            int next = (segment + 1) % poly.Line.Count;
                            var p = new XYZ(pick.X, pick.Y, 0);
                            at = new EditCursor { Segment = segment, Vertex = CurveGeom.Dist(poly.Line.Pts[next], p) < CurveGeom.Dist(poly.Line.Pts[segment], p) ? next : segment };
                        }
                        if (!EditLine(db, r.ObjectId, at, points)) return;
                    }
                    catch (InvalidOperationException ex) { CadUtil.Msg("** " + ex.Message); }
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ convertir y dar cota

        /// <summary>Cuántas polilíneas se han dejado sin tocar y por qué.</summary>
        sealed class Skipped
        {
            readonly Dictionary<string, int> _why = new Dictionary<string, int>();
            public void Add(string why) { _why[why] = (_why.TryGetValue(why, out int n) ? n : 0) + 1; }
            public override string ToString() { return string.Concat(_why.Select(p => "\n  ** " + p.Value + " sin tocar: " + p.Key + ".")); }
        }

        internal static string RunTo2D(Database db, IEnumerable<ObjectId> ids, BreakTo2DOptions o)
        {
            int done = 0;
            var skipped = new Skipped();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var index = o.OnlyOnPoints ? new PointIndex(BreaklineService.ReadPoints(tr, db, false), OnVertex) : null;
                foreach (var id in ids)
                {
                    var source = BreaklineService.Read(tr, id, out string why);
                    if (source == null) skipped.Add(why);
                    else if (index != null && !index.AllOn(source.Pts)) skipped.Add("tienen algún vértice sin punto");
                    else if (BreaklineService.ToFlat(tr, source)) done++;
                    else skipped.Add("ya estaban en 2D a cota 0");
                }
                tr.Commit();
            }
            return Count(done, "polilínea convertida a 2D.", "polilíneas convertidas a 2D.") + skipped;
        }

        internal static string RunTo3D(Database db, IEnumerable<ObjectId> ids, BreakTo3DOptions o, ISurface surface)
        {
            if (!o.UsePoints && !o.UseSurface && !o.Interpolate) throw new InvalidOperationException("Elija algún método para asignar la cota.");
            if (o.UseSurface && surface == null) throw new InvalidOperationException("No hay superficie.");
            int done = 0, arcs = 0;
            var skipped = new Skipped();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var index = o.UsePoints ? new PointIndex(BreaklineService.ReadPoints(tr, db, false), OnVertex) : null;
                var z = o.UseSurface ? PointEditService.SurfaceDelegate(surface) : null;
                foreach (var id in ids)
                {
                    var source = BreaklineService.Read(tr, id, out string why);
                    if (source == null) { skipped.Add(why); continue; }
                    if (source.Is3D) { skipped.Add("ya eran 3D"); continue; }
                    var pts = source.HasArcs ? source.Flatten(BreaklineService.ArcSag) : source.Pts;
                    var heights = ElevationAssign.Assign(pts, source.Closed, index, z, o.Interpolate);
                    if (heights.Missing > 0) { skipped.Add("algún vértice se quedaría sin cota con los métodos marcados"); continue; }
                    BreaklineService.ReplaceWith3d(tr, id, pts.Select((p, i) => new XYZ(p.X, p.Y, heights.Z[i])).ToList(), source.Closed);
                    if (source.HasArcs) arcs++;
                    done++;
                }
                tr.Commit();
            }
            return Count(done, "polilínea convertida a 3D.", "polilíneas convertidas a 3D.")
                + (arcs > 0 ? "\n  " + Count(arcs, "tenía arcos, que se han dividido en tramos rectos.", "tenían arcos, que se han dividido en tramos rectos.") : "") + skipped;
        }

        internal static string RunDrape(Database db, IEnumerable<ObjectId> ids, ISurface surface)
        {
            if (surface == null) throw new InvalidOperationException("No hay superficie.");
            int done = 0, added = 0, outside = 0;
            var skipped = new Skipped();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    var source = BreaklineService.Read(tr, id, out string why);
                    if (source == null) { skipped.Add(why); continue; }
                    var pts = source.HasArcs ? source.Flatten(BreaklineService.ArcSag) : source.Pts;
                    var r = SurfaceDrape.Drape(surface, pts, source.Closed);
                    if (r.Inside == 0 && r.Added == 0) { skipped.Add("quedan fuera de la superficie"); continue; }
                    if (source.Is3D) BreaklineService.SetVertices3d(tr, id, r.Points);
                    else BreaklineService.ReplaceWith3d(tr, id, r.Points, source.Closed);
                    done++; added += r.Added; outside += r.Outside;
                }
                tr.Commit();
            }
            return Count(done, "polilínea con las cotas de la superficie", "polilíneas con las cotas de la superficie") + " (" + Count(added, "vértice añadido", "vértices añadidos") + " en las aristas)."
                + (outside > 0 ? "\n  ** " + Count(outside, "vértice queda fuera de la superficie y conserva su cota.", "vértices quedan fuera de la superficie y conservan su cota.") : "") + skipped;
        }

        /// <summary>Las polilíneas de las capas indicadas o, sin ninguna, las designadas. Null si no hay nada.</summary>
        static IList<ObjectId> AskPolylines(Database db, string layers)
        {
            var list = LayerListEditor.SplitLayers(layers);
            if (list.Count > 0)
            {
                var found = BreaklineService.PolylinesOnLayers(db, list);
                if (found.Count == 0) CadUtil.Msg("No hay polilíneas en las capas indicadas.");
                return found.Count == 0 ? null : found;
            }
            var ids = Prompts.Select("Designe las polilíneas: ", "LWPOLYLINE,POLYLINE,LINE");
            return ids == null || ids.Length == 0 ? null : ids;
        }

        [CommandMethod("ITCP", "ITROTDOSD", CommandFlags.Modal)]
        public void To2DCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Settings.To2D;
                if (!OptionsForm.Edit("Convertir líneas de rotura a 2D", ref o, "Deja las polilíneas en 2D a cota 0. Sin capas elegidas, después se designan.")) return;
                Settings.To2D = o;
                AppSettings.Save();
                var ids = AskPolylines(db, o.Layers);
                if (ids != null) CadUtil.Msg(RunTo2D(db, ids, o));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITROTTRESD", CommandFlags.Modal)]
        public void To3DCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Settings.To3D;
                if (!OptionsForm.Edit("Convertir líneas de rotura a 3D", ref o, "Pasa a 3D las polilíneas 2D, sin añadir vértices. La cota se busca en este orden: punto, superficie e interpolación.")) return;
                Settings.To3D = o;
                AppSettings.Save();
                if (!o.UsePoints && !o.UseSurface && !o.Interpolate) { CadUtil.Msg("** Elija algún método para asignar la cota."); return; }
                ISurface surface = null;
                if (o.UseSurface && (surface = Prompts.CurrentSurface(db, false)) == null) { CadUtil.Msg("** No hay superficie."); return; }
                var ids = AskPolylines(db, o.Layers);
                if (ids != null) CadUtil.Msg(RunTo3D(db, ids, o, surface));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        [CommandMethod("ITCP", "ITROTCOTAS", CommandFlags.Modal)]
        public void DrapeCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var surface = Prompts.CurrentSurface(db, false);
                if (surface == null) { CadUtil.Msg("No hay superficie. Establezca la actual con ITSUPACT o créela con ITSUPCREAR."); return; }
                var ids = Prompts.Select("Designe las polilíneas: ", "LWPOLYLINE,POLYLINE,LINE");
                if (ids == null || ids.Length == 0) return;
                CadUtil.Msg(RunDrape(db, ids, surface));
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
