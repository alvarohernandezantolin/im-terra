using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.PointModifyCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Puntos ▸ Modificar y localizar (spec 054): buscar punto, hipervínculos, escala, incertidumbres, formato, giro 3D e intercambio de ejes. Las
    /// reglas están en el núcleo (<see cref="PointLocate"/>, <see cref="PointScale"/>, <see cref="Uncertainty"/>, <see cref="Transform.Rotate3D"/>,
    /// <see cref="AxisSwap"/>, <see cref="PointStyle"/>); aquí se piden los datos y se cambia el dibujo en una transacción
    /// (<see cref="PointModifyService"/>). Cada orden tiene un <c>Run…</c> sin preguntas que usa también la sonda <c>ITPRUEBA054</c>.
    /// </summary>
    public class PointModifyCommands
    {
        static PointEditOptions Cfg { get { return AppSettings.Current.PointEdit; } }

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string N3(double v) { return v.ToString("0.000", Inv); }

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is FormatException || ex is IOException) CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        static string Folder(Database db)
        {
            try { return string.IsNullOrEmpty(db.Filename) ? "" : Path.GetDirectoryName(db.Filename); } catch { return ""; }
        }

        static List<EditPoint> AllPoints(Database db)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var l = PointService.AllEditPoints(tr, db);
                tr.Commit();
                return l;
            }
        }

        /// <summary>El punto de IM-Terra designado con un clic (con palabras clave opcionales). Devuelve el id, o nulo con la palabra clave en <paramref name="keyword"/>.</summary>
        static ObjectId PickOnePoint(string msg, out string keyword, out bool cancelled, params string[] keys)
        {
            keyword = null; cancelled = false;
            var o = new PromptEntityOptions("\n" + msg) { AllowNone = true };
            foreach (var k in keys) o.Keywords.Add(k);
            o.SetRejectMessage("\nDesigne un punto de IM-Terra.");
            o.AddAllowedClass(typeof(BlockReference), false);
            var r = CadUtil.Ed.GetEntity(o);
            if (r.Status == PromptStatus.Keyword) { keyword = r.StringResult; return ObjectId.Null; }
            if (r.Status != PromptStatus.OK) { cancelled = r.Status != PromptStatus.None; return ObjectId.Null; }
            return r.ObjectId;
        }

        static bool IsPointId(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                bool ok = br != null && PointService.IsPoint(tr, br);
                tr.Commit();
                return ok;
            }
        }

        // ------------------------------------------------------------- Buscar Punto (RF-7)

        /// <summary>Busca el punto y centra la vista (la sonda y <c>ITPUNBUSCAR</c>). Devuelve el mensaje; <paramref name="view"/> es nulo si no se encuentra.</summary>
        internal static string RunLocate(IList<EditPoint> all, string name, double margin, out PointView view)
        {
            view = null;
            var found = PointLocate.Find(all, name);
            if (found.Count == 0) return "Punto no encontrado.";
            var p = found[0];
            view = PointLocate.View(p, margin);
            if (view == null) return "El margen debe ser mayor que 0.";
            Prompts.ZoomCenter(view.CenterX, view.CenterY, view.Height, p.HasZ ? p.Z : 0);
            string s = "Punto " + p.Name + ": X " + N3(p.X) + "  Y " + N3(p.Y) + "  Z " + (p.HasZ ? N3(p.Z) : "(sin cota)") + (string.IsNullOrEmpty(p.Code) ? "" : "  código " + p.Code) + ".";
            if (found.Count > 1) s += " Hay " + found.Count + " puntos con ese nombre: se muestra el primero.";
            return s;
        }

        [CommandMethod("ITCP", "ITPUNBUSCAR", CommandFlags.Modal)]
        public void Locate()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var all = AllPoints(db);
                if (all.Count == 0) { CadUtil.Msg("No hay puntos de IM-Terra en el dibujo."); return; }
                var opt = Cfg.Locate;
                bool hasM = PointLocate.Find(all, "M").Count > 0;
                while (true)
                {
                    var po = new PromptStringOptions("\nNombre del punto (M = margen, ahora " + opt.Margin.ToString("0.###", Inv) + ") <Intro = terminar>: ") { AllowSpaces = true };
                    var r = CadUtil.Ed.GetString(po);
                    if (r.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(r.StringResult)) break;
                    string name = r.StringResult.Trim();
                    if (!hasM && (name.Equals("M", StringComparison.OrdinalIgnoreCase) || name.Equals("Margen", StringComparison.OrdinalIgnoreCase)))
                    {
                        double m;
                        if (Prompts.Double("Margen <" + opt.Margin.ToString("0.###", Inv) + ">: ", opt.Margin, out m) && m > 0)
                        {
                            opt.Margin = m; Cfg.Locate = opt; AppSettings.Save();
                        }
                        else if (!(m > 0)) CadUtil.Msg("El margen debe ser mayor que 0.");
                        continue;
                    }
                    PointView v;
                    CadUtil.Msg(RunLocate(all, name, opt.Margin, out v));
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Hipervínculos (RF-8)

        /// <summary>Añade el enlace a los puntos (la sonda y <c>ITPUNHIPER ▸ Asignar</c>); devuelve cuántos lo han recibido.</summary>
        internal static int RunAddLink(Database db, IEnumerable<ObjectId> ids, string target)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (br == null || !PointService.IsPoint(tr, br)) continue;
                    br.UpgradeOpen();
                    if (PointModifyService.AddLink(br, target)) n++;
                }
                tr.Commit();
            }
            return n;
        }

        internal static int RunRemoveLinks(Database db, IEnumerable<ObjectId> ids)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    var br = tr.GetObject(id, OpenMode.ForRead) as BlockReference;
                    if (br == null || !PointService.IsPoint(tr, br) || PointModifyService.Links(br).Count == 0) continue;
                    br.UpgradeOpen();
                    PointModifyService.RemoveLinks(br);
                    n++;
                }
                tr.Commit();
            }
            return n;
        }

        internal static List<string> LinksOf(Database db, ObjectId id)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                var l = PointModifyService.Links(e);
                tr.Commit();
                return l;
            }
        }

        [CommandMethod("ITCP", "ITPUNHIPER", CommandFlags.Modal)]
        public void Hyperlink()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                while (true)
                {
                    string kw; bool cancelled;
                    var id = PickOnePoint("Seleccione un punto [Asignar/Quitar]: ", out kw, out cancelled, "Asignar", "Quitar");
                    if (cancelled) return;
                    if (kw == "Asignar")
                    {
                        var ids = Prompts.Select("Seleccione los puntos a los que asignar el hipervínculo: ", "INSERT");
                        if (ids == null) continue;
                        string file;
                        using (var dlg = new OpenFileDialog { Title = "Hipervínculo de los puntos", Filter = "Todos (*.*)|*.*", InitialDirectory = Folder(db) })
                            file = dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
                        if (file == null) continue;
                        int n = RunAddLink(db, ids, file);
                        CadUtil.Msg("Hipervínculo asignado a " + n + (n == 1 ? " punto." : " puntos."));
                        continue;
                    }
                    if (kw == "Quitar")
                    {
                        var ids = Prompts.Select("Seleccione los puntos a los que quitar los hipervínculos: ", "INSERT");
                        if (ids == null) continue;
                        int n = RunRemoveLinks(db, ids);
                        CadUtil.Msg("Hipervínculos quitados de " + n + (n == 1 ? " punto." : " puntos."));
                        continue;
                    }
                    if (id.IsNull) return;
                    if (!IsPointId(db, id)) { CadUtil.Msg("Lo designado no es un punto de IM-Terra."); continue; }
                    var links = LinksOf(db, id);
                    if (links.Count == 0) { CadUtil.Msg("El punto no tiene hipervínculo."); continue; }
                    string link = links.Count == 1 ? links[0] : HyperlinkListForm.Choose(links);
                    if (link == null) continue;
                    string err = PointModifyService.Open(PointModifyService.Resolve(link, db));
                    CadUtil.Msg(err ?? "Hipervínculo abierto.");
                }
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Cambiar Escala (RF-9)

        /// <summary>Escala los puntos (todos si <paramref name="ids"/> está vacío) y los bloques que coinciden. Devuelve el mensaje.</summary>
        internal static string RunScale(Database db, ObjectId[] ids, ScaleEditOptions o, out int points, out int blocks)
        {
            points = 0; blocks = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var pids = ids == null || ids.Length == 0 ? PointService.AllPointIds(tr, db)
                    : ids.Where(id => tr.GetObject(id, OpenMode.ForRead) is BlockReference b && PointService.IsPoint(tr, b)).ToList();
                var touched = new List<EditPoint>();
                foreach (var id in pids)
                {
                    var br = (BlockReference)tr.GetObject(id, OpenMode.ForWrite);
                    double f = PointScale.Factor(Math.Abs(br.ScaleFactors.X), o.Height);
                    touched.Add(new EditPoint { X = br.Position.X, Y = br.Position.Y, Tag = f });
                    if (Math.Abs(f - 1) < 1e-12) continue;
                    PointModifyService.ScaleInsert(tr, br, f);
                    points++;
                }
                if (o.ModifyBlocks)
                {
                    foreach (var b in PointScale.MatchBlocks(PointModifyService.OtherInserts(tr, db), touched, o.SkipTwoThreePoint))
                    {
                        double f = (double)b.Point.Tag;
                        if (Math.Abs(f - 1) < 1e-12) continue;
                        var br = (BlockReference)tr.GetObject((ObjectId)b.Tag, OpenMode.ForWrite);
                        PointModifyService.ScaleInsert(tr, br, f);
                        blocks++;
                    }
                }
                tr.Commit();
            }
            return "Cambiar escala: " + points + (points == 1 ? " punto" : " puntos") + (o.ModifyBlocks ? " y " + blocks + (blocks == 1 ? " bloque" : " bloques") : "") +
                " cambiados (altura " + o.Height.ToString("0.###", Inv) + ", escala 1:" + o.ScaleValue.ToString("0", Inv) + ").";
        }

        [CommandMethod("ITCP", "ITPUNESCALA", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Scale()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var o = Cfg.Scale;
                if (!OptionsForm.Edit("Cambiar escala", ref o, "Altura de los textos de los puntos, directamente o cambiando la escala del plano (la altura se recalcula × nueva / vieja). Escala el punto entero: símbolo, textos y su colocación.")) return;
                Cfg.Scale = o;
                AppSettings.Current.Points.TextHeight = o.Height; // los puntos nuevos salen con esta altura
                AppSettings.Save();
                var ids = Prompts.SelectOrAll("Seleccione puntos <Intro = todos>: ", "INSERT");
                if (ids == null) return;
                int p, b;
                CadUtil.Msg(RunScale(db, ids, o, out p, out b));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Cambiar Incertidumbres (RF-10)

        internal static int CountUncertainties(Database db, out int total)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var ids = PointService.AllPointIds(tr, db);
                total = ids.Count;
                foreach (var id in ids) if (PointModifyService.ReadUncertainty(tr.GetObject(id, OpenMode.ForRead)) != null) n++;
                tr.Commit();
            }
            return n;
        }

        /// <summary>Cuántos de los puntos elegidos tienen incertidumbres (la pregunta de <i>Eliminar</i>).</summary>
        internal static int CountUncertainties(Database db, IEnumerable<EditPoint> pts)
        {
            int n = 0;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var p in pts) if (PointModifyService.ReadUncertainty(tr.GetObject((ObjectId)p.Tag, OpenMode.ForRead)) != null) n++;
                tr.Commit();
            }
            return n;
        }

        /// <summary>Asigna o quita incertidumbres a los puntos (la sonda y <c>ITPUNINC</c>); devuelve cuántos han cambiado.</summary>
        internal static int RunUncertainty(Database db, IEnumerable<EditPoint> pts, UncertaintyOptions o)
        {
            int n = 0;
            var value = new PointUncertainty(o.X, o.Y, o.Z);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var p in pts)
                {
                    var obj = tr.GetObject((ObjectId)p.Tag, OpenMode.ForRead);
                    var cur = PointModifyService.ReadUncertainty(obj);
                    if (o.Action == AccionIncertidumbre.Eliminar)
                    {
                        if (cur == null) continue;
                        obj.UpgradeOpen();
                        PointModifyService.WriteUncertainty(tr, db, obj, null);
                        n++;
                    }
                    else
                    {
                        var nv = Uncertainty.Assign(cur, value, o.Overwrite);
                        if (nv == null) continue;
                        obj.UpgradeOpen();
                        PointModifyService.WriteUncertainty(tr, db, obj, nv);
                        n++;
                    }
                }
                tr.Commit();
            }
            return n;
        }

        [CommandMethod("ITCP", "ITPUNINC", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Uncertainties()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                int total, with = CountUncertainties(db, out total);
                if (total == 0) { CadUtil.Msg("No hay puntos de IM-Terra en el dibujo."); return; }
                CadUtil.Msg(total + " puntos en el dibujo, " + with + " con incertidumbres.");
                var o = Cfg.Uncertainty;
                if (!OptionsForm.Edit("Cambiar incertidumbres", ref o, total + " puntos en el dibujo, " + with + " con incertidumbres asignadas. Asigne las incertidumbres en X, Y y Z o quítelas; después se eligen los puntos.")) return;
                if (o.Action == AccionIncertidumbre.Asignar)
                {
                    string err = Uncertainty.Validate(new PointUncertainty(o.X, o.Y, o.Z));
                    if (err != null) { CadUtil.Msg("** " + err); return; }
                }
                Cfg.Uncertainty = o; AppSettings.Save();
                List<EditPoint> all; PointGroups groups;
                var pts = PointEditCommands.ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                if (o.Action == AccionIncertidumbre.Eliminar)
                {
                    int con = CountUncertainties(db, pts);
                    if (con == 0) { CadUtil.Msg("Ninguno de los " + pts.Count + " puntos elegidos tiene incertidumbres."); return; }
                    if (!Prompts.YesNo("¿Quitar las incertidumbres de " + con + (con == 1 ? " punto" : " puntos") + "?", false)) return;
                }
                int n = RunUncertainty(db, pts, o);
                int t2, w2 = CountUncertainties(db, out t2);
                CadUtil.Msg((o.Action == AccionIncertidumbre.Eliminar ? "Incertidumbres quitadas de " : "Incertidumbres asignadas a ") + n + (n == 1 ? " punto" : " puntos") +
                    ". Con incertidumbres: " + w2 + " de " + t2 + ".");
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Cambiar Formato (RF-11)

        /// <summary>Aplica el formato a los puntos y, si cambian, redefine símbolo y tamaño del dibujo (la sonda y <c>ITPUNFORMATO</c>).</summary>
        internal static string RunFormat(Database db, IEnumerable<EditPoint> pts, PointStyle st, out bool symbolChanged)
        {
            int n = 0;
            symbolChanged = false;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                int code; double size;
                PointModifyService.ReadSymbol(tr, db, out code, out size);
                if (code != st.Symbol || Math.Abs(size - st.SymbolSize) > 1e-9)
                {
                    PointModifyService.SetSymbol(tr, db, st.Symbol, st.SymbolSize);
                    symbolChanged = true;
                }
                foreach (var p in pts)
                {
                    var br = tr.GetObject((ObjectId)p.Tag, OpenMode.ForWrite) as BlockReference;
                    if (br == null) continue;
                    PointModifyService.ApplyStyle(tr, db, br, st);
                    n++;
                }
                tr.Commit();
            }
            if (symbolChanged) try { CadUtil.Ed.Regen(); } catch { }
            return "Cambiar formato: " + n + (n == 1 ? " punto cambiado." : " puntos cambiados.") +
                (symbolChanged ? " El símbolo (" + PointSymbol.Describe(st.Symbol) + ", " + st.SymbolSize.ToString("0.##", Inv) + ") cambia en todos los puntos del dibujo." : "");
        }

        [CommandMethod("ITCP", "ITPUNFORMATO", CommandFlags.Modal)]
        public void Format()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                string kw; bool cancelled;
                var id = PickOnePoint("Seleccione un punto modelo [Último] <Último>: ", out kw, out cancelled, "Último");
                if (cancelled) return;
                var o = Cfg.Format;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    int code; double size;
                    PointModifyService.ReadSymbol(tr, db, out code, out size);
                    if (!id.IsNull && tr.GetObject(id, OpenMode.ForRead) is BlockReference br && PointService.IsPoint(tr, br))
                    {
                        var st = PointModifyService.ReadStyle(tr, br);
                        st.Symbol = code; st.SymbolSize = size;
                        o = PointStyleSettings.From(st);
                        CadUtil.Msg("Formato tomado del punto " + PointService.Read(tr, br).Name + ".");
                    }
                    else
                    {
                        if (!id.IsNull) CadUtil.Msg("Lo designado no es un punto de IM-Terra: se usa el último formato.");
                        o.Symbol = Enum.IsDefined(typeof(SimboloPunto), code) ? (SimboloPunto)code : SimboloPunto.Aspa; o.SymbolSize = size;
                    }
                    tr.Commit();
                }
                if (!OptionsForm.Edit("Cambiar formato", ref o, "Aspecto de los puntos: color, 3D, decimales y, para el nombre, la cota y el código, visibilidad, tamaño y colocación. El símbolo y su tamaño cambian en todos los puntos del dibujo. Después se eligen los puntos (todos, en pantalla, por nivel o por grupo).")) return;
                var style = o.ToStyle();
                string err = style.Validate();
                if (err != null) { CadUtil.Msg("** " + err); return; }
                Cfg.Format = o; AppSettings.Save();
                List<EditPoint> all; PointGroups groups;
                var pts = PointEditCommands.ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                bool sym;
                CadUtil.Msg(RunFormat(db, pts, style, out sym));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Girar Puntos (3D) (RF-12)

        [CommandMethod("ITCP", "ITPUNGIRARTRESD", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Rotate3D()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                List<EditPoint> all; PointGroups groups;
                var pts = PointEditCommands.ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                var o = Cfg.Rotate3D;
                if (!OptionsForm.Edit("Girar puntos (3D)", ref o, "Gira los puntos en gradianes alrededor de la paralela al eje X, Y o Z que pasa por el origen, según la regla de la mano derecha (en Z, antihorario: al revés que «Girar puntos»).")) return;
                Cfg.Rotate3D = o; AppSettings.Save();
                double ox = o.OriginX, oy = o.OriginY, oz = o.OriginZ;
                if (!string.IsNullOrWhiteSpace(o.OriginPoint))
                {
                    var op = Transform.FindOrigin(all, o.OriginPoint);
                    if (op == null) { CadUtil.Msg("No existe el punto origen '" + o.OriginPoint.Trim() + "'."); return; }
                    ox = op.X; oy = op.Y; oz = op.HasZ ? op.Z : 0;
                }
                else
                {
                    Point3d pk;
                    if (Prompts.Point("Designe el origen del giro <Intro = usar las opciones (" + N3(o.OriginX) + ", " + N3(o.OriginY) + ", " + N3(o.OriginZ) + ")>: ", out pk)) { ox = pk.X; oy = pk.Y; oz = pk.Z; }
                }
                var r = Transform.Rotate3D(pts, ox, oy, oz, (Axis3)(int)o.Axis, o.Angle);
                PointEditCommands.Apply(db, r, "Giro 3D", null, true);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------- Intercambio de Ejes (RF-13)

        internal static string SwapReport(AxisSwapReport r)
        {
            var sb = new StringBuilder("Intercambio de ejes: " + r.Changed + (r.Changed == 1 ? " polilínea cambiada" : " polilíneas cambiadas"));
            if (r.Replaced > 0) sb.Append(" (" + r.Replaced + " sustituidas por polilíneas 3D)");
            sb.Append(".");
            if (r.ArcsLost > 0) sb.Append(" ** " + r.ArcsLost + " arcos convertidos en tramos rectos.");
            if (r.Skipped > 0) sb.Append(" " + r.Skipped + " objetos no son polilíneas.");
            return sb.ToString();
        }

        internal static AxisSwapReport RunSwapPolylines(Database db, IEnumerable<ObjectId> ids, AxisSwapOp op)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var r = PointModifyService.SwapPolylines(tr, ids, op);
                tr.Commit();
                return r;
            }
        }

        /// <summary>Pasa un fichero de puntos por la operación y lo graba (la sonda y <c>ITPUNEJES ▸ Fichero</c>).</summary>
        internal static AxisSwapFileResult RunSwapFile(string input, string output, AxisSwapFileOptions o)
        {
            if (string.Equals(Path.GetFullPath(input), Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("El fichero de salida debe ser distinto del de entrada.");
            var res = AxisSwap.SwapRecords(PointFile.ReadLines(input), AxisSwap.Format(o.InputFormat.ToString(), o.InputSeparator), o.ToOp());
            var lines = AxisSwap.ToLines(res.Points, AxisSwap.Format(o.OutputFormat.ToString(), o.OutputSeparator, o.Decimals));
            File.WriteAllLines(output, lines, Encoding.Default);
            return res;
        }

        [CommandMethod("ITCP", "ITPUNEJES", CommandFlags.Modal)]
        public void SwapAxes()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                string k = Prompts.Keyword("Intercambio de ejes [Polilíneas/Fichero] <Polilíneas>: ", "Polilíneas", "Polilíneas", "Fichero");
                if (k == null) return;
                var cfg = Cfg.AxisSwap;
                if (k == "Fichero")
                {
                    if (!OptionsForm.Edit("Intercambio de ejes (fichero)", ref cfg, "Lee un fichero de puntos, cambia o permuta sus coordenadas y graba otro fichero con el formato de salida (con nombre, código y decimales).")) return;
                    Cfg.AxisSwap = cfg; AppSettings.Save();
                    foreach (string w in cfg.ToOp().Warnings()) CadUtil.Msg("** " + w);
                    string input, output;
                    using (var dlg = new OpenFileDialog { Title = "Fichero de puntos de entrada", Filter = PointFile.Filter, InitialDirectory = Folder(db) })
                        input = dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
                    if (input == null) return;
                    using (var dlg = new SaveFileDialog { Title = "Fichero de puntos de salida", Filter = "Ficheros de puntos (*.pun)|*.pun|Texto (*.txt)|*.txt|Todos (*.*)|*.*", InitialDirectory = Path.GetDirectoryName(input), FileName = Path.GetFileNameWithoutExtension(input) + "_ejes.pun" })
                        output = dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
                    if (output == null) return;
                    var r = RunSwapFile(input, output, cfg);
                    CadUtil.Msg(r.Points.Count + " puntos grabados en " + output + "." + (r.Errors.Count > 0 ? " ** " + r.Errors.Count + " líneas no se han podido leer." : ""));
                    foreach (string e in r.Errors.Take(5)) CadUtil.Msg("   " + e);
                    foreach (string w in r.Warnings.Where(w => w.Contains("sin cota"))) CadUtil.Msg("** " + w);
                    return;
                }
                var o = new AxisSwapOptions();
                cfg.CopyOpTo(o);
                if (!OptionsForm.Edit("Intercambio de ejes", ref o, "Cambia o permuta las coordenadas X, Y y Z de los vértices de las polilíneas designadas (en la misma polilínea; solo se sustituye por una 3D si hace falta).")) return;
                o.CopyOpTo(cfg); Cfg.AxisSwap = cfg; AppSettings.Save();
                var op = o.ToOp();
                foreach (string w in op.Warnings()) CadUtil.Msg("** " + w);
                var ids = Prompts.Select("Seleccione polilíneas: ", "LWPOLYLINE,POLYLINE");
                if (ids == null) return;
                CadUtil.Msg(SwapReport(RunSwapPolylines(db, ids, op)));
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
