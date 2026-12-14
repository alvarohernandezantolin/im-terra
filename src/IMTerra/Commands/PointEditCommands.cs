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
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.PointEditCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Edición y utilidades de puntos (spec 021): cambiar cota, código, capa y nivel; grupos; renumerar y filtrar; girar y trasladar; crear puntos
    /// (interpolados, en rejilla y en pendiente) y comparar con la superficie. Las operaciones están en el núcleo (<c>IMTerra.Core</c>); aquí solo se
    /// piden los datos, se lee el dibujo y se aplica el resultado en <b>una transacción</b> (un solo paso de deshacer).
    /// </summary>
    public class PointEditCommands
    {
        // ------------------------------------------------------------- Ayudas comunes

        /// <summary>Todos los puntos ITCP del dibujo y sus grupos.</summary>
        static List<EditPoint> ReadAll(Database db, out PointGroups groups)
        {
            List<EditPoint> all;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                all = PointService.AllEditPoints(tr, db);
                groups = PointEditService.ReadGroups(tr, db);
                tr.Commit();
            }
            return all;
        }

        /// <summary>
        /// Selección común (RF-1): los puntos preseleccionados o, si no hay, el cuadro «Selección de puntos» (todos o designados en pantalla, con
        /// criterios por números, código, nivel, capa, cotas y grupo). Devuelve <c>null</c> si se cancela o no queda ninguno.
        /// </summary>
        internal static List<EditPoint> ChoosePoints(Database db, out List<EditPoint> all, out PointGroups groups)
        {
            all = ReadAll(db, out groups);
            if (all.Count == 0) { CadUtil.Msg("No hay puntos de IM-Terra en el dibujo: impórtelos con ITPUNIMP."); return null; }

            var imp = CadUtil.Ed.SelectImplied();
            if (imp.Status == PromptStatus.OK)
            {
                List<EditPoint> pre;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { pre = PointEditService.ReadIds(tr, imp.Value.GetObjectIds()); tr.Commit(); }
                if (pre.Count > 0) { CadUtil.Msg(pre.Count + " puntos preseleccionados de " + all.Count + " disponibles."); return pre; }
            }

            var sel = new PointSelectionOptions();
            Previews.SelectionSnapshot = all;
            Previews.SelectionGroups = groups;
            try
            {
                if (!OptionsForm.Edit("Selección de puntos", ref sel,
                    "Elija los puntos sobre los que actúa la orden: todos o los que designe en pantalla, y reduzca la elección con los criterios (números, código, nivel, capa, cotas, grupo).")) return null;
            }
            finally { Previews.SelectionSnapshot = null; Previews.SelectionGroups = null; }

            var pool = all;
            if (sel.Source == OrigenSeleccion.Pantalla)
            {
                var ids = Prompts.Select("Seleccione puntos: ", "INSERT");
                if (ids == null) return null;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { pool = PointEditService.ReadIds(tr, ids); tr.Commit(); }
            }
            var warn = new List<string>();
            var res = sel.ToQuery(groups, warn).Apply(pool, warn);
            foreach (string w in warn.Distinct().Take(10)) CadUtil.Msg(w);
            CadUtil.Msg(res.Count + " puntos seleccionados de " + all.Count + " disponibles.");
            if (res.Count == 0) return null;
            return res;
        }

        static void WarnSurface(Database db)
        {
            if (Prompts.CurrentSurface(db, false) != null) CadUtil.Msg("Aviso: la superficie actual no refleja estos cambios; vuélvala a crear si hace falta.");
        }

        /// <summary>Aplica el resultado en una transacción, con los grupos si cambian, y cuenta lo hecho.</summary>
        internal static ApplyReport Apply(Database db, EditResult r, string what, PointGroups groupsToWrite = null, bool movesPoints = false)
        {
            foreach (string w in r.Warnings.Distinct().Take(10)) CadUtil.Msg(w);
            if (r.IsEmpty && groupsToWrite == null) { CadUtil.Msg(what + ": ningún punto cambia."); return null; }
            ApplyReport rep;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                rep = PointEditService.Apply(tr, db, r, AppSettings.Current.Points);
                if (groupsToWrite != null) PointEditService.WriteGroups(tr, db, groupsToWrite);
                tr.Commit();
            }
            var parts = new List<string>();
            if (rep.Modified > 0) parts.Add(rep.Modified + " puntos modificados");
            if (rep.Erased > 0) parts.Add(rep.Erased + " borrados");
            if (rep.Added > 0) parts.Add(rep.Added + " creados");
            CadUtil.Msg(what + ": " + (parts.Count == 0 ? "sin cambios" : string.Join(", ", parts)) + ".");
            foreach (string w in rep.Warnings.Take(5)) CadUtil.Msg(w);
            if (movesPoints) WarnSurface(db);
            return rep;
        }

        static string Layer(AppSettings s) { return CadUtil.CleanSymbolName(s.Points.Layer); }

        static bool PickPoint(Database db, string msg, out EditPoint pt)
        {
            pt = null;
            var ids = Prompts.Select(msg, "INSERT");
            if (ids == null) return false;
            List<EditPoint> list;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction()) { list = PointEditService.ReadIds(tr, ids); tr.Commit(); }
            if (list.Count == 0) { CadUtil.Msg("Lo designado no es un punto de IM-Terra."); return false; }
            pt = list[0];
            return true;
        }

        // ------------------------------------------------------------- Cota, código, capa y nivel

        [CommandMethod("ITCP", "ITPUNCOTA", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Elevation()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = AppSettings.Current;
                List<EditPoint> all; PointGroups groups;
                var pts = ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                var o = s.PointEdit.Elevation;
                if (!OptionsForm.Edit("Cambiar cotas de puntos", ref o, "Cambia la cota de los puntos: absoluta (todos a un valor), relativa (se suma un valor) o la de la superficie actual.")) return;
                s.PointEdit.Elevation = o; AppSettings.Save();
                var mode = o.Mode == ModoCotaPunto.Absoluta ? ElevationMode.Absolute : ElevationMode.Relative;
                EditResult r;
                if (o.FromSurface)
                {
                    var surf = Prompts.CurrentSurface(db);
                    if (surf == null) return;
                    r = ElevationOps.ToSurface(pts, mode, o.Value, PointEditService.SurfaceDelegate(surf));
                }
                else r = ElevationOps.SetZ(pts, mode, o.Value);
                Apply(db, r, "Cota", null, true);
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPUNCODIGO", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Code()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = AppSettings.Current;
                List<EditPoint> all; PointGroups groups;
                var pts = ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                var o = s.PointEdit.Code;
                if (!OptionsForm.Edit("Cambiar códigos de puntos", ref o, "Añade un código al primero o último lugar del código de cada punto, quita una de sus partes o sustituye el código completo.")) return;
                s.PointEdit.Code = o; AppSettings.Save();
                EditResult r;
                switch (o.Operation)
                {
                    case OperacionCodigo.Quitar: r = CodeOps.RemoveCode(pts, o.Code, o.Separator); break;
                    case OperacionCodigo.Sustituir: r = CodeOps.ReplaceCode(pts, o.Code); break;
                    default: r = CodeOps.AddCode(pts, o.Code, !o.AtEnd, o.UseSeparator, o.Separator); break;
                }
                Apply(db, r, "Código");
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPUNCAPA", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void LayerCmd()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = AppSettings.Current;
                List<EditPoint> all; PointGroups groups;
                var pts = ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                var o = s.PointEdit.Layer;
                if (!OptionsForm.Edit("Cambiar capa de puntos", ref o, "Lleva los puntos a la capa de su código (el primer componente antes de coma o espacio) o a una capa elegida.")) return;
                s.PointEdit.Layer = o; AppSettings.Save();
                var r = o.ByCode ? CodeOps.LayerByCode(pts, Layer(s), CadUtil.CleanSymbolName) : CodeOps.SetLayer(pts, CadUtil.CleanSymbolName(o.Layer));
                Apply(db, r, "Capa");
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPUNNIVEL", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Level()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = AppSettings.Current;
                List<EditPoint> all; PointGroups groups;
                var pts = ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                var o = s.PointEdit.Level;
                if (!OptionsForm.Edit("Cambiar nivel de puntos", ref o, "Asigna a los puntos uno de los niveles de el programa de referencia (por defecto, relleno, rotura, información o replanteo).")) return;
                s.PointEdit.Level = o; AppSettings.Save();
                Apply(db, Levels.SetLevel(pts, (int)o.Level), "Nivel");
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        // ------------------------------------------------------------- Grupos

        [CommandMethod("ITCP", "ITPUNGRUPO", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Groups()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                PointGroups groups;
                var all = ReadAll(db, out groups);
                string op = Prompts.Keyword("Grupos de puntos [Nuevo/Editar/Borrar/Listar]", "Listar", "Nuevo", "Editar", "Borrar", "Listar");
                if (op == null) return;
                string err;
                switch (op)
                {
                    case "Listar":
                        if (groups.Items.Count == 0) CadUtil.Msg("No hay grupos de puntos en el dibujo.");
                        foreach (var g in groups.Items) CadUtil.Msg(g.Name + " (" + g.Points.Count + " puntos): " + PointGroups.Describe(g));
                        return;
                    case "Borrar":
                        {
                            string n = Prompts.String("Nombre del grupo a borrar", "");
                            if (string.IsNullOrWhiteSpace(n)) return;
                            if (!groups.Remove(n)) { CadUtil.Msg("No existe el grupo '" + n + "'."); return; }
                            Save(db, groups);
                            CadUtil.Msg("Grupo '" + n.Trim() + "' borrado.");
                            return;
                        }
                    case "Nuevo":
                        {
                            string n = Prompts.String("Nombre del nuevo grupo", "");
                            if (string.IsNullOrWhiteSpace(n)) return;
                            if (groups.Find(n) != null) { CadUtil.Msg("Ya existe el grupo '" + n.Trim() + "'."); return; }
                            var names = GroupPoints(db, all, groups);
                            if (names == null) return;
                            if (!groups.TryCreate(n, names, out err)) { CadUtil.Msg(err); return; }
                            Save(db, groups);
                            CadUtil.Msg("Grupo '" + n.Trim() + "' creado con " + names.Count + " puntos.");
                            return;
                        }
                    default: // Editar
                        {
                            string n = Prompts.String("Nombre del grupo a editar", "");
                            if (string.IsNullOrWhiteSpace(n)) return;
                            var g = groups.Find(n);
                            if (g == null) { CadUtil.Msg("No existe el grupo '" + n + "'."); return; }
                            CadUtil.Msg("Puntos actuales: " + PointGroups.Describe(g));
                            string how = Prompts.Keyword("Puntos del grupo [Anadir/Quitar/Sustituir]", "Sustituir", "Anadir", "Quitar", "Sustituir");
                            if (how == null) return;
                            var names = GroupPoints(db, all, groups);
                            if (names == null) return;
                            IEnumerable<string> result;
                            if (how == "Anadir") result = g.Points.Concat(names);
                            else if (how == "Quitar") { var gone = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase); result = g.Points.Where(p => !gone.Contains(p)); }
                            else result = names;
                            groups.TrySet(g.Name, result.ToList(), out err);
                            Save(db, groups);
                            CadUtil.Msg("Grupo '" + g.Name + "': " + groups.Find(g.Name).Points.Count + " puntos.");
                            return;
                        }
                }
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>Nombres de los puntos de un grupo: lista y rangos escritos (5-35,40) o, con Intro, los designados con la selección común.</summary>
        static List<string> GroupPoints(Database db, List<EditPoint> all, PointGroups groups)
        {
            string spec = Prompts.String("Puntos (números y rangos, p. ej. 5-35,40; Intro = designar en pantalla)", "");
            if (!string.IsNullOrWhiteSpace(spec))
            {
                var warn = new List<string>();
                var names = PointGroups.Expand(spec, all, warn);
                foreach (string w in warn) CadUtil.Msg(w);
                CadUtil.Msg("Puntos: " + string.Join(", ", names));
                return names;
            }
            List<EditPoint> a; PointGroups g2;
            var pts = ChoosePoints(db, out a, out g2);
            return pts == null ? null : pts.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        static void Save(Database db, PointGroups groups)
        {
            using (var tr = db.TransactionManager.StartTransaction()) { PointEditService.WriteGroups(tr, db, groups); tr.Commit(); }
        }

        // ------------------------------------------------------------- Renumerar y filtrar

        [CommandMethod("ITCP", "ITPUNRENUM", CommandFlags.Modal)]
        public void RenumberCmd()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = AppSettings.Current;
                PointGroups groups;
                var all = ReadAll(db, out groups);
                if (all.Count == 0) { CadUtil.Msg("No hay puntos de IM-Terra en el dibujo: impórtelos con ITPUNIMP."); return; }
                var o = s.PointEdit.Renumber;
                if (!OptionsForm.Edit("Renumerar puntos", ref o, "Renumera los puntos de un rango: respetando los saltos (nuevo = nuevo inicial + viejo − inicial) o de forma correlativa con un incremento. Si el resultado repitiera nombres, no se cambia nada.")) return;
                s.PointEdit.Renumber = o; AppSettings.Save();
                var r = Renumber.Apply(all, new RenumberOptions { From = o.From, To = o.To, NewStart = (long)o.NewStart, KeepGaps = o.KeepGaps, Increment = (long)o.Increment, IgnoreAlphanumeric = o.IgnoreAlphanumeric });
                if (r.Modified.Count > 0) groups.RenamePoints(r.NameMap);
                Apply(db, r, "Renumerar", r.Modified.Count > 0 && groups.Items.Count > 0 ? groups : null);
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPUNFILTRO", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Filter()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = AppSettings.Current;
                List<EditPoint> all; PointGroups groups;
                var pts = ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                var o = s.PointEdit.Filter;
                if (!OptionsForm.Edit("Filtrar puntos", ref o, "Elimina (o cambia de capa) los puntos que están más cerca que la distancia mínima de otro: de cada grupo de puntos cercanos se conserva el de menor número.")) return;
                s.PointEdit.Filter = o; AppSettings.Save();
                var r = PointFilter.Apply(pts, new FilterOptions { MinDistance = o.MinDistance, Use3D = o.Use3D, MoveToLayer = o.Action == AccionFiltro.CambiarCapa ? CadUtil.CleanSymbolName(o.Layer) : "" });
                CadUtil.Msg(r.Summary + ".");
                if (r.Removed == 0) return;
                if (!Prompts.YesNo("¿Aplicar el filtro?", true)) return;
                Apply(db, r, "Filtrar", null, true);
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        // ------------------------------------------------------------- Girar y trasladar

        [CommandMethod("ITCP", "ITPUNGIRAR", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Rotate()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = AppSettings.Current;
                List<EditPoint> all; PointGroups groups;
                var pts = ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                var o = s.PointEdit.Rotate;
                if (!OptionsForm.Edit("Girar puntos", ref o, "Gira los puntos en gradianes y en sentido horario alrededor de un origen (coordenadas o un punto, que queda fijo). La cota no cambia.")) return;
                s.PointEdit.Rotate = o; AppSettings.Save();
                double ox = o.OriginX, oy = o.OriginY;
                if (!string.IsNullOrWhiteSpace(o.OriginPoint))
                {
                    var op = Transform.FindOrigin(all, o.OriginPoint);
                    if (op == null) { CadUtil.Msg("No existe el punto origen '" + o.OriginPoint.Trim() + "'."); return; }
                    ox = op.X; oy = op.Y;
                }
                else
                {
                    Point3d pk;
                    if (Prompts.Point("Designe el origen del giro en pantalla <Intro = usar las opciones (" + o.OriginX.ToString("0.###", CultureInfo.InvariantCulture) + ", " + o.OriginY.ToString("0.###", CultureInfo.InvariantCulture) + ")>: ", out pk)) { ox = pk.X; oy = pk.Y; }
                }
                var r = Transform.Rotate(pts, ox, oy, o.Angle, o.Mode == ModoGiroPunto.Absoluto ? RotateMode.Absolute : RotateMode.Relative, o.Reference);
                Apply(db, r, "Giro", null, true);
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPUNTRASL", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Translate()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = AppSettings.Current;
                List<EditPoint> all; PointGroups groups;
                var pts = ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                var o = s.PointEdit.Translate;
                if (!OptionsForm.Edit("Trasladar puntos", ref o, "Traslada los puntos con un desplazamiento (relativo) o de un origen a un destino (absoluto). Por defecto solo en planta: la cota no cambia.")) return;
                s.PointEdit.Translate = o; AppSettings.Save();
                var r = o.Mode == ModoTraslado.Absoluto
                    ? Transform.TranslateAbsolute(pts, o.FromX, o.FromY, o.FromZ, o.ToX, o.ToY, o.ToZ, o.PlanimetricOnly)
                    : Transform.Translate(pts, o.DX, o.DY, o.DZ, o.PlanimetricOnly);
                Apply(db, r, "Traslado", null, true);
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        // ------------------------------------------------------------- Crear puntos

        [CommandMethod("ITCP", "ITPUNINTERP", CommandFlags.Modal)]
        public void Interpolate()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = AppSettings.Current;
                PointGroups groups;
                var all = ReadAll(db, out groups);
                var o = s.PointEdit.Interpolate;
                if (!OptionsForm.Edit("Interpolar puntos", ref o, "Crea puntos entre dos puntos del dibujo con la cota interpolada: por número, distancia, incremento de distancia, cota, incremento de cota o en coordenadas designadas.")) return;
                s.PointEdit.Interpolate = o; AppSettings.Save();
                EditPoint a, b;
                if (!PickPoint(db, "Seleccione el primer punto: ", out a)) return;
                if (!PickPoint(db, "Seleccione el segundo punto: ", out b)) return;
                var opt = new InterpolateOptions { Code = o.Code, Level = (int)o.Level, Layer = Layer(s), FirstName = o.FirstName, Value = o.Value };
                switch (o.Method)
                {
                    case MetodoInterpolar.Distancia: opt.Method = InterpMethod.Distance; break;
                    case MetodoInterpolar.IncrementoDistancia: opt.Method = InterpMethod.DistanceStep; break;
                    case MetodoInterpolar.Cota: opt.Method = InterpMethod.Elevation; break;
                    case MetodoInterpolar.IncrementoCota: opt.Method = InterpMethod.ElevationStep; break;
                    case MetodoInterpolar.Coordenadas:
                        opt.Method = InterpMethod.Coordinates;
                        Point3d pk;
                        while (Prompts.Point("Designe una coordenada sobre la línea <Intro = terminar>: ", out pk)) opt.Coordinates.Add(new[] { pk.X, pk.Y });
                        break;
                    default: opt.Method = InterpMethod.Count; break;
                }
                var r = Generate.Interpolate(all, a, b, opt);
                foreach (string i in r.Info.Take(1)) CadUtil.Msg(i);
                Apply(db, r, "Interpolar");
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPUNREJILLA", CommandFlags.Modal)]
        public void Grid()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = AppSettings.Current;
                PointGroups groups;
                var all = ReadAll(db, out groups);
                var o = s.PointEdit.Grid;
                if (!OptionsForm.Edit("Crear puntos en rejilla", ref o, "Crea puntos en una rejilla rectangular o triangular entre dos esquinas; el borde lejano no entra. La cota es constante o la de la superficie actual.")) return;
                s.PointEdit.Grid = o; AppSettings.Save();
                SurfaceZ surf = null;
                if (o.FromSurface)
                {
                    var cs = Prompts.CurrentSurface(db);
                    if (cs == null) return;
                    surf = PointEditService.SurfaceDelegate(cs);
                }
                Point3d p1, p2;
                if (!Prompts.Point("Seleccione una esquina de la rejilla: ", out p1)) return;
                if (!Prompts.Point("Seleccione la esquina opuesta: ", out p2, p1)) return;
                var r = Generate.Grid(all, new PointGridOptions
                {
                    Kind = o.Kind == TipoRejillaPunto.Triangular ? GridKind.Triangular : GridKind.Rectangular,
                    X1 = p1.X, Y1 = p1.Y, X2 = p2.X, Y2 = p2.Y, StepX = o.StepX, StepY = o.StepY, Zigzag = o.Zigzag,
                    FirstName = o.FirstName, Code = o.Code, Level = (int)o.Level, Layer = Layer(s), ConstantZ = o.ConstantZ, Surface = surf
                });
                Apply(db, r, "Rejilla");
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPUNPEND", CommandFlags.Modal)]
        public void Slope()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var s = AppSettings.Current;
                PointGroups groups;
                var all = ReadAll(db, out groups);
                EditPoint origin;
                if (!PickPoint(db, "Seleccione el punto de partida: ", out origin)) return;
                var o = s.PointEdit.Slope;
                if (!OptionsForm.Edit("Insertar puntos en pendiente", ref o, "Crea puntos a partir de un punto con una pendiente en %: la primera coordenada que se designe marca la dirección en que sube; la cota de cada punto nuevo sale del plano así definido.")) return;
                s.PointEdit.Slope = o; AppSettings.Save();
                var coords = new List<double[]>();
                Point3d pk;
                while (Prompts.Point("Designe una coordenada <Intro = terminar>: ", out pk)) coords.Add(new[] { pk.X, pk.Y });
                if (coords.Count == 0) return;
                var r = Generate.Slope(all, origin, o.Percent, coords, new SlopeOptions { Code = o.Code, Level = (int)o.Level, Layer = Layer(s) });
                Apply(db, r, "Pendiente");
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        // ------------------------------------------------------------- Comparar con la superficie

        [CommandMethod("ITCP", "ITPUNCOMP", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Compare()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var surf = Prompts.CurrentSurface(db, false);
                if (surf == null) { CadUtil.Msg("No hay superficie."); return; }
                List<EditPoint> all; PointGroups groups;
                var pts = ChoosePoints(db, out all, out groups);
                if (pts == null) return;
                var res = SurfaceCompare.Compare(pts, PointEditService.SurfaceDelegate(surf));
                CadUtil.Msg(res.Summary);
                using (var f = new CompareForm(res)) AcApp.ShowModalDialog(null, f, false);
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>Ventana «Diferencia de Cotas»: la tabla de el programa de referencia (Núm., X, Y, Z, Cota Sup., Z − CS) con el resumen y la opción de guardarla en CSV.</summary>
        sealed class CompareForm : Form
        {
            readonly CompareResult _res;

            public CompareForm(CompareResult res)
            {
                _res = res;
                Text = "Diferencia de Cotas";
                StartPosition = FormStartPosition.CenterParent;
                Width = 640; Height = 480;
                var grid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
                foreach (string h in CompareResult.Header) grid.Columns.Add(h, h);
                foreach (var row in res.ToTable()) grid.Rows.Add(row.Cast<object>().ToArray());
                for (int c = 1; c < grid.Columns.Count; c++) grid.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                var info = new Label { Dock = DockStyle.Bottom, Height = 36, Text = res.Summary, Padding = new Padding(6, 4, 6, 0) };
                var panel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 38, FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft, Padding = new Padding(6) };
                var close = new Button { Text = "Aceptar", DialogResult = DialogResult.OK, AutoSize = true };
                var csv = new Button { Text = "Guardar CSV…", AutoSize = true };
                csv.Click += (s, e) => SaveCsv();
                panel.Controls.Add(close); panel.Controls.Add(csv);
                Controls.Add(grid); Controls.Add(info); Controls.Add(panel);
                AcceptButton = close;
            }

            void SaveCsv()
            {
                using (var d = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "diferencia_de_cotas.csv" })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    var sb = new StringBuilder();
                    sb.AppendLine(string.Join(";", CompareResult.Header));
                    foreach (var row in _res.ToTable()) sb.AppendLine(string.Join(";", row));
                    File.WriteAllText(d.FileName, sb.ToString(), new UTF8Encoding(true));
                    CadUtil.Msg("Tabla guardada en " + d.FileName + ".");
                }
            }
        }
    }
}
