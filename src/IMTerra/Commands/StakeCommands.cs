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

[assembly: CommandClass(typeof(IMTerra.Commands.StakeBaseCommands))]
[assembly: CommandClass(typeof(IMTerra.Commands.StakeoutCommands))]

namespace IMTerra.Commands
{
    /// <summary>Utilidades comunes de los comandos de bases y de replanteo (spec 027a).</summary>
    internal static class StakeCommon
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        internal static StakeSettings Cfg { get { return AppSettings.Current.Replanteo; } }

        internal static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is RoadFormatException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        internal static StakeBaseDrawOptions Draw()
        {
            return new StakeBaseDrawOptions { Layer = string.IsNullOrWhiteSpace(Cfg.Draw.Layer) ? StakeBaseService.DefaultLayer : Cfg.Draw.Layer.Trim(), Draw3D = Cfg.Draw.Draw3D, DecimalsZ = Cfg.Draw.DecimalsZ };
        }

        /// <summary>Ejecuta una escritura en el dibujo con el documento bloqueado y una transacción.</summary>
        internal static string InTx(Func<Transaction, Database, string> f)
        {
            var doc = CadUtil.Doc;
            var db = doc.Database;
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                string r = f(tr, db);
                tr.Commit();
                return r;
            }
        }

        internal static List<StakeBaseRef> ReadBases()
        {
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var l = StakeBaseService.ReadAll(tr, db);
                tr.Commit();
                return l;
            }
        }

        internal static string Plural(int n, string one, string many) { return n + " " + (n == 1 ? one : many); }

        /// <summary>Eje de un fichero .EJE o del eje de un .ITSEG; si no se da fichero, se pide designar la polilínea en el dibujo (null si se cancela).</summary>
        internal static PlanAxis AxisOrPick(string file)
        {
            if (string.IsNullOrWhiteSpace(file))
            {
                string p;
                return CrossCommands.PickAxis(out p);
            }
            string path = Path.GetFullPath(file.Trim());
            if (string.Equals(Path.GetExtension(path), ".itseg", StringComparison.OrdinalIgnoreCase))
            {
                string folder;
                var seg = SegmentCommands.LoadSegment(path, out folder);
                var d = SegmentFiles.Load(seg, folder);
                if (d.Axis == null) throw new InvalidOperationException(SegmentReport.NoAxis);
                d.Axis.Name = seg.Name;
                return d.Axis;
            }
            return CrossCommands.LoadAxisFile(path);
        }

        internal static StakeFrame BuildFrame(StakeBasesOptions o)
        {
            bool st = !string.IsNullOrWhiteSpace(o.StationName), rf = !string.IsNullOrWhiteSpace(o.ReferenceName);
            if (!st)
            {
                if (rf || o.Method != MetodoReplanteo.Polar) throw new InvalidOperationException("Indique la base estación (y la de referencia en la bisección).");
                return null;
            }
            var all = ReadBases().Select(r => r.Base).ToList();
            Func<string, StakeBase> find = n =>
            {
                var b = all.FirstOrDefault(x => string.Equals(x.Name, n.Trim(), StringComparison.OrdinalIgnoreCase));
                if (b == null) throw new InvalidOperationException("ERROR: Alguna de las bases seleccionadas no existe («" + n.Trim() + "»).");
                return b;
            };
            return StakeFrame.Create(find(o.StationName), rf ? find(o.ReferenceName) : null, (StakeMethod)(int)o.Method);
        }

        internal static AngleUnit Unit(UnidadAzimut u) { return u == UnidadAzimut.Grados ? AngleUnit.Degrees : AngleUnit.Gon; }

        /// <summary>Escribe el listado en el fichero de salida (texto, CSV o puntos según la extensión) y devuelve el aviso; vacío si no se pide fichero.</summary>
        internal static string SaveOutput(StakeTable t, string file)
        {
            if (string.IsNullOrWhiteSpace(file)) return "";
            string path = Path.GetFullPath(file.Trim());
            string ext = Path.GetExtension(path).ToLowerInvariant();
            string text = ext == ".csv" ? StakeListing.Csv(t) : ext == ".pun" ? StakeListing.Pun(t) : StakeListing.Text(t);
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return " Escrito en " + path + ".";
        }

        internal static string WarningsText(StakeTable t)
        {
            var w = new List<string>(t.Warnings);
            if (t.Frame != null && t.Frame.Warning != null) w.Add(t.Frame.Warning);
            if (w.Count == 0) return "";
            var sb = new StringBuilder("\n  Avisos (" + w.Count + "):");
            foreach (string s in w.Take(5)) sb.Append("\n    ").Append(s);
            if (w.Count > 5) sb.Append("\n    …");
            return sb.ToString();
        }

        /// <summary>Puntos del dibujo (todos los de IM-Terra o los designados) o de un fichero; null si se cancela la designación.</summary>
        internal static List<PointRecord> CollectPoints(FuentePuntos src, string file)
        {
            if (src == FuentePuntos.Fichero)
            {
                if (string.IsNullOrWhiteSpace(file)) throw new FormatException("Indique el fichero de puntos.");
                string path = Path.GetFullPath(file.Trim());
                var fmt = PointFile.Guess(PointFile.ReadLines(path, 30));
                var errors = new List<string>();
                var pts = PointFile.Read(path, fmt, errors);
                if (pts.Count == 0) throw new InvalidOperationException("El fichero de puntos no tiene ningún punto legible" + (errors.Count > 0 ? ": " + errors[0] : "."));
                return pts;
            }
            ObjectId[] ids = null;
            if (src == FuentePuntos.Designar)
            {
                ids = Prompts.Select("Designe los puntos: ");
                if (ids == null) return null;
            }
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var l = src == FuentePuntos.Dibujo
                    ? PointService.Collect(tr, PointService.AllPointIds(tr, db), new PointService.CollectOptions { IncludeAllEntities = false })
                    : PointService.Collect(tr, ids, new PointService.CollectOptions());
                tr.Commit();
                return l;
            }
        }
    }

    /// <summary>Bases de replanteo (spec 027a, RF-10): bloque BASE de el programa de referencia, insertar, crear desde eje y puntos, importar, exportar, listar, editar, cambiar cotas y borrar.</summary>
    public class StakeBaseCommands
    {
        static StakeSettings Cfg { get { return StakeCommon.Cfg; } }

        // ------------------------------------------------------------------ rutinas (también las ejerce la sonda)

        internal static string InsertBases(IEnumerable<StakeBase> bases, string what)
        {
            var list = bases.ToList();
            return StakeCommon.InTx((tr, db) =>
            {
                StakeBaseService.Insert(tr, db, list, StakeCommon.Draw());
                return StakeCommon.Plural(list.Count, "base", "bases") + what + ".";
            });
        }

        /// <summary>Crea bases desde un eje: una por pareja PK-cota con el desplazamiento dado; omite las duplicadas y avisa de los PK fuera del eje.</summary>
        internal static string CreateFromAxis(BaseAxisCadOptions o)
        {
            var axis = StakeCommon.AxisOrPick(o.AxisFile);
            if (axis == null) return "Cancelado.";
            var w = new List<string>();
            var pairs = PkdFile.Parse((o.PkZ ?? "").Replace(';', '\n'), w);
            if (pairs.Count == 0) throw new FormatException("Indique al menos una pareja «PK cota»." + (w.Count > 0 ? " " + w[0] : ""));
            var reqs = pairs.Select(p => new StakeBaseRequest { Pk = p.Pk, Offset = o.Offset, Z = p.Offset }).ToList();
            var created = StakeOut.BasesFromAxis(axis, o.FirstNumber, reqs, w);
            var merge = StakeOut.Merge(StakeCommon.ReadBases().Select(r => r.Base).ToList(), created);
            w.AddRange(merge.Skipped);
            string msg = merge.Added.Count == 0 ? "No se ha creado ninguna base." : InsertBases(merge.Added, " creadas desde el eje «" + axis.Name + "» (" + string.Join(", ", merge.Added.Select(b => b.Name + " " + b.Code)) + ")");
            return msg + (w.Count > 0 ? "\n  " + string.Join("\n  ", w.Take(5)) : "");
        }

        internal static string CreateFromPoints(IList<PointRecord> pts)
        {
            var existing = StakeCommon.ReadBases().Select(r => r.Base).ToList();
            var res = StakeOut.BasesFromPoints(pts, existing);
            string msg = res.Added.Count == 0 ? "No se ha creado ninguna base." : InsertBases(res.Added, " creadas desde puntos");
            if (res.Skipped.Count > 0) msg += "\n  Existen " + res.Skipped.Count + " puntos repetidos o no válidos que no se han convertido.";
            return msg;
        }

        internal static string CreatePointsFromBases()
        {
            var bases = StakeCommon.ReadBases().Select(r => r.Base).ToList();
            if (bases.Count == 0) throw new InvalidOperationException("ERROR: No hay bases definidas.");
            return StakeCommon.InTx((tr, db) =>
            {
                var existing = PointService.Collect(tr, PointService.AllPointIds(tr, db), new PointService.CollectOptions { IncludeAllEntities = false });
                int skipped;
                var pts = StakeOut.PointsFromBases(bases, existing, out skipped);
                if (pts.Count > 0) PointService.Insert(tr, db, pts, AppSettings.Current.Points);
                return StakeCommon.Plural(pts.Count, "punto insertado", "puntos insertados") + (skipped > 0 ? "; " + StakeCommon.Plural(skipped, "base descartada", "bases descartadas") + " por tener ya un punto en sus coordenadas." : ".");
            });
        }

        internal static string Import(string file)
        {
            if (string.IsNullOrWhiteSpace(file)) throw new FormatException("Indique el fichero de bases.");
            string path = Path.GetFullPath(file.Trim());
            if (!File.Exists(path)) throw new FileNotFoundException("No existe el fichero de bases: " + path, path);
            var w = new List<string>();
            var incoming = BaseFile.Read(path, w);
            var merge = StakeOut.Merge(StakeCommon.ReadBases().Select(r => r.Base).ToList(), incoming);
            string msg = merge.Added.Count == 0 ? "No se ha importado ninguna base." : InsertBases(merge.Added, " importadas de " + Path.GetFileName(path));
            int skipped = merge.Skipped.Count, bad = w.Count;
            if (skipped > 0) msg += "\n  " + StakeCommon.Plural(skipped, "base ya existía", "bases ya existían") + " (mismo nombre o mismas X, Y).";
            if (bad > 0) msg += "\n  " + StakeCommon.Plural(bad, "línea ilegible", "líneas ilegibles") + ": " + w[0];
            return msg;
        }

        internal static string Export(string file)
        {
            if (string.IsNullOrWhiteSpace(file)) throw new FormatException("Indique el fichero de bases.");
            var bases = StakeOut.OrderByName(StakeCommon.ReadBases().Select(r => r.Base));
            if (bases.Count == 0) throw new InvalidOperationException("ERROR: No hay bases definidas.");
            string path = Path.GetFullPath(file.Trim());
            BaseFile.Write(path, bases);
            return StakeCommon.Plural(bases.Count, "base exportada", "bases exportadas") + " a " + path + ".";
        }

        internal static ListingTable BasesTable()
        {
            var bases = StakeOut.OrderByName(StakeCommon.ReadBases().Select(r => r.Base));
            if (bases.Count == 0) throw new InvalidOperationException("ERROR: No hay bases definidas.");
            var t = new ListingTable("Listado de Bases");
            t.Columns.Add(new ListingColumn("Nombre"));
            t.Columns.Add(new ListingColumn("Coord. X", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Coord. Y", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Coord. Z", ListingAlign.Right, 3));
            t.Columns.Add(new ListingColumn("Escala", ListingAlign.Right, 8));
            t.Columns.Add(new ListingColumn("Código"));
            foreach (var b in bases) t.AddRow(b.Name, b.X, b.Y, b.Z, b.Scale, b.Code);
            return t;
        }

        /// <summary>Cambia los datos de una base ya dibujada; rechaza nombre o posición repetidos.</summary>
        internal static string Edit(ObjectId id, StakeBase nb)
        {
            string err = nb.Validate();
            if (err != null) throw new InvalidOperationException(err);
            var all = StakeCommon.ReadBases();
            var self = all.FirstOrDefault(r => r.Id == id);
            if (self == null) throw new InvalidOperationException("ERROR: No es una base.");
            var dup = StakeBase.FindDuplicate(all.Where(r => r.Id != id).Select(r => r.Base), nb);
            if (dup != null) throw new InvalidOperationException("ERROR: Base existente («" + dup.Name + "»).");
            return StakeCommon.InTx((tr, db) =>
            {
                StakeBaseService.Update(tr, id, nb, StakeCommon.Draw());
                return "Base «" + nb.Name + "» modificada.";
            });
        }

        internal static string ChangeZ(IList<ObjectId> ids, double value, TipoCotaBase kind)
        {
            var all = StakeCommon.ReadBases();
            var sel = ids == null || ids.Count == 0 ? all : all.Where(r => ids.Contains(r.Id)).ToList();
            if (sel.Count == 0) throw new InvalidOperationException("ERROR: No hay bases definidas.");
            return StakeCommon.InTx((tr, db) =>
            {
                foreach (var r in sel)
                {
                    var b = r.Base.Clone();
                    b.Z = kind == TipoCotaBase.Absoluta ? value : b.Z + value;
                    StakeBaseService.Update(tr, r.Id, b, StakeCommon.Draw());
                }
                return "Cota " + (kind == TipoCotaBase.Absoluta ? "fijada a " : "incrementada en ") + value.ToString("0.###", CultureInfo.InvariantCulture) + " en " + StakeCommon.Plural(sel.Count, "base", "bases") + ".";
            });
        }

        internal static string Delete(IList<ObjectId> ids)
        {
            var all = StakeCommon.ReadBases();
            var sel = ids == null || ids.Count == 0 ? all.Select(r => r.Id).ToList() : all.Where(r => ids.Contains(r.Id)).Select(r => r.Id).ToList();
            if (sel.Count == 0) throw new InvalidOperationException("ERROR: No hay bases definidas.");
            return StakeCommon.InTx((tr, db) => StakeCommon.Plural(StakeBaseService.Delete(tr, sel), "base suprimida", "bases suprimidas") + ".");
        }

        // ------------------------------------------------------------------ comandos

        [CommandMethod("ITCP", "ITBASEINSERTAR", CommandFlags.Modal)]
        public void InsertCmd()
        {
            try
            {
                var all = StakeCommon.ReadBases().Select(r => r.Base).ToList();
                int made = 0;
                while (true)
                {
                    string name = Prompts.String("Nombre de la base (Intro para terminar)", "");
                    if (string.IsNullOrEmpty(name)) break;
                    name = name.Trim();
                    if (!StakeBase.ValidName(name)) { CadUtil.Msg("ERROR: Nombre inválido (hasta 8 letras o números, sin espacios ni signos)."); continue; }
                    if (all.Any(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase))) { CadUtil.Msg("ERROR: La base ya existe."); continue; }
                    Point3d p;
                    if (!Prompts.Point("Posición en planta: ", out p)) break;
                    double z;
                    if (!Prompts.Double("Cota <0>: ", 0, out z)) break;
                    string code = Prompts.String("Código (hasta 14 caracteres)", "");
                    if (code == null) break;
                    var b = new StakeBase { Name = name, X = p.X, Y = p.Y, Z = z, Code = code.Length > StakeBase.MaxCode ? code.Substring(0, StakeBase.MaxCode) : code };
                    var dup = StakeBase.FindDuplicate(all, b);
                    if (dup != null) { CadUtil.Msg("ERROR: La base ya existe (" + dup.Name + " está en las mismas X, Y)."); continue; }
                    InsertBases(new[] { b }, "");
                    all.Add(b); made++;
                }
                CadUtil.Msg(made == 0 ? "No se ha insertado ninguna base." : StakeCommon.Plural(made, "base insertada", "bases insertadas") + ".");
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITBASEEJE", CommandFlags.Modal)]
        public void FromAxisCmd()
        {
            try
            {
                var o = Cfg.BaseAxis;
                if (!OptionsForm.Edit("Crear bases a partir de un eje", ref o, "Crea bases BR<n> sobre un eje a un desplazamiento (negativo a la izquierda), una por pareja de PK y cota. El código de cada base es PK<pk>,<desplazamiento>, como en el programa de referencia.")) return;
                Cfg.BaseAxis = o;
                CadUtil.Msg(CreateFromAxis(o));
                AppSettings.Save();
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITBASEPUNTOS", CommandFlags.Modal)]
        public void FromPointsCmd()
        {
            try
            {
                var ids = Prompts.SelectOrAll("Designe los puntos para crear bases (Intro = todos los puntos del dibujo): ");
                if (ids == null) return;
                var pts = StakeCommon.CollectPoints(ids.Length == 0 ? FuentePuntos.Dibujo : FuentePuntos.Designar, "");
                if (ids.Length > 0)
                {
                    var db = CadUtil.Doc.Database;
                    using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        pts = PointService.Collect(tr, ids, new PointService.CollectOptions { IncludeAllEntities = false });
                        tr.Commit();
                    }
                }
                if (pts == null || pts.Count == 0) { CadUtil.Msg("No hay puntos."); return; }
                CadUtil.Msg(CreateFromPoints(pts));
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITBASEAPUNTOS", CommandFlags.Modal)]
        public void ToPointsCmd()
        {
            try { CadUtil.Msg(CreatePointsFromBases()); }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITBASEIMPORTAR", CommandFlags.Modal)]
        public void ImportCmd()
        {
            try
            {
                var o = Cfg.BaseFile;
                if (!OptionsForm.Edit("Importar bases", ref o, "Dibuja las bases de un fichero .BSE de el programa de referencia que no existan ya (mismo nombre o mismas X, Y).")) return;
                Cfg.BaseFile = o;
                CadUtil.Msg(Import(o.File));
                AppSettings.Save();
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITBASEEXPORTAR", CommandFlags.Modal)]
        public void ExportCmd()
        {
            try
            {
                var o = Cfg.BaseFile;
                if (!OptionsForm.Edit("Exportar bases", ref o, "Escribe las bases del dibujo en un fichero .BSE de el programa de referencia: una línea por base con nombre, X, Y, Z, anamorfosis y código.")) return;
                Cfg.BaseFile = o;
                CadUtil.Msg(Export(o.File));
                AppSettings.Save();
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITBASELISTAR", CommandFlags.Modal)]
        public void ListCmd()
        {
            try
            {
                ListingCommands.Deliver(BasesTable(), AppSettings.Current.Listing, "bases_replanteo");
                AppSettings.Save();
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITBASEEDITAR", CommandFlags.Modal)]
        public void EditCmd()
        {
            try
            {
                var all = StakeCommon.ReadBases();
                if (all.Count == 0) { CadUtil.Msg("ERROR: No hay bases definidas."); return; }
                var ids = Prompts.Select("Designe la base: ", "INSERT");
                if (ids == null || ids.Length == 0) return;
                var cur = all.FirstOrDefault(r => r.Id == ids[0]);
                if (cur == null) { CadUtil.Msg("ERROR: No es una base."); return; }
                var o = new BaseEditCadOptions { Name = cur.Base.Name, X = cur.Base.X, Y = cur.Base.Y, Z = cur.Base.Z, Scale = cur.Base.Scale, Code = cur.Base.Code };
                if (!OptionsForm.Edit("Editar base", ref o, "Cambia el nombre, las coordenadas, la cota, la anamorfosis y el código de la base; se redibuja al aceptar.")) return;
                CadUtil.Msg(Edit(cur.Id, new StakeBase { Name = (o.Name ?? "").Trim(), X = o.X, Y = o.Y, Z = o.Z, Scale = o.Scale, Code = o.Code ?? "" }));
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITBASECOTA", CommandFlags.Modal)]
        public void CotaCmd()
        {
            try
            {
                var all = StakeCommon.ReadBases();
                if (all.Count == 0) { CadUtil.Msg("ERROR: No hay bases definidas."); return; }
                var ids = Prompts.SelectOrAll("Designe las bases (Intro = todas): ", "INSERT");
                if (ids == null) return;
                var o = Cfg.BaseCota;
                if (!OptionsForm.Edit("Cambiar cotas de bases", ref o, "Cambia la cota de las bases elegidas: absoluta (pasa a ser el valor) o relativa (se suma).")) return;
                Cfg.BaseCota = o;
                CadUtil.Msg(ChangeZ(ids, o.Value, o.Kind));
                AppSettings.Save();
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITBASEBORRAR", CommandFlags.Modal)]
        public void DeleteCmd()
        {
            try
            {
                var all = StakeCommon.ReadBases();
                if (all.Count == 0) { CadUtil.Msg("ERROR: No hay bases definidas."); return; }
                var ids = Prompts.SelectOrAll("Designe las bases a borrar (Intro = todas): ", "INSERT");
                if (ids == null) return;
                int n = ids.Length == 0 ? all.Count : all.Count(r => ids.Contains(r.Id));
                if (n == 0) { CadUtil.Msg("Ninguna de las entidades designadas es una base."); return; }
                if (!Prompts.YesNo("Se suprimirán " + n + " bases. ¿Continuar?", false)) return;
                CadUtil.Msg(Delete(ids));
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }
    }

    /// <summary>Replanteo por eje, por PK y desplazamiento y por puntos (spec 027a, RF-11 a RF-13).</summary>
    public class StakeoutCommands
    {
        static StakeSettings Cfg { get { return StakeCommon.Cfg; } }

        internal static string Summary(StakeTable t, string what, string saved)
        {
            var sb = new StringBuilder();
            sb.Append(what).Append(": ").Append(StakeCommon.Plural(t.Rows.Count, "fila", "filas")).Append('.');
            if (t.Frame != null)
            {
                foreach (string l in StakeListing.FrameLines(t)) sb.Append("\n  ").Append(l);
            }
            sb.Append(StakeCommon.WarningsText(t)).Append(saved);
            return sb.ToString();
        }

        internal static string RunAxis(StakeAxisCadOptions o, out StakeTable table)
        {
            var axis = StakeCommon.AxisOrPick(o.AxisFile);
            if (axis == null) { table = null; return "Cancelado."; }
            var frame = StakeCommon.BuildFrame(o);
            var so = new StakeAxisOptions
            {
                PkStart = o.PkStart <= 0 ? double.NaN : o.PkStart, PkEnd = o.PkEnd <= 0 ? double.NaN : o.PkEnd,
                Interval = o.Interval, Offset = o.Offset, Side = (StakeSide)(int)o.Side, Singular = o.Singular
            };
            table = StakeOut.AxisPoints(axis, so, frame);
            table.Unit = StakeCommon.Unit(o.Unit);
            return Summary(table, "Replanteo de puntos del eje «" + axis.Name + "»", StakeCommon.SaveOutput(table, o.OutputFile));
        }

        internal static string RunPkDesp(StakePkDespCadOptions o, out StakeTable table)
        {
            var axis = StakeCommon.AxisOrPick(o.AxisFile);
            if (axis == null) { table = null; return "Cancelado."; }
            var w = new List<string>();
            var pairs = new List<StakePkOffset>();
            if (!string.IsNullOrWhiteSpace(o.PkdFile))
            {
                string path = Path.GetFullPath(o.PkdFile.Trim());
                if (!File.Exists(path)) throw new FileNotFoundException("No existe el fichero de PK y desplazamientos: " + path, path);
                pairs.AddRange(PkdFile.Read(path, w));
            }
            if (!string.IsNullOrWhiteSpace(o.Pairs)) pairs.AddRange(PkdFile.Parse(o.Pairs.Replace(';', '\n'), w));
            if (pairs.Count == 0) throw new FormatException("Indique parejas «PK desplazamiento» o un fichero .PKD." + (w.Count > 0 ? " " + w[0] : ""));
            table = StakeOut.PkOffsets(axis, pairs);
            table.Warnings.AddRange(w);
            table.Unit = StakeCommon.Unit(o.Unit);
            return Summary(table, "Puntos por PK y desplazamiento del eje «" + axis.Name + "»", StakeCommon.SaveOutput(table, o.OutputFile));
        }

        internal static string RunPoints(StakePointsCadOptions o, out StakeTable table)
        {
            var pts = StakeCommon.CollectPoints(o.Source, o.PointsFile);
            if (pts == null) { table = null; return "Cancelado."; }
            var frame = StakeCommon.BuildFrame(o);
            table = StakeOut.Points(pts, frame);
            table.Unit = StakeCommon.Unit(o.Unit);
            return Summary(table, "Replanteo de puntos", StakeCommon.SaveOutput(table, o.OutputFile));
        }

        internal static string RunPointsAxis(StakePointsAxisCadOptions o, out StakeTable table)
        {
            var axis = StakeCommon.AxisOrPick(o.AxisFile);
            if (axis == null) { table = null; return "Cancelado."; }
            var pts = StakeCommon.CollectPoints(o.Source, o.PointsFile);
            if (pts == null) { table = null; return "Cancelado."; }
            var frame = StakeCommon.BuildFrame(o);
            table = StakeOut.PointsOnAxis(axis, pts, frame);
            table.Unit = StakeCommon.Unit(o.Unit);
            return Summary(table, "Replanteo de puntos con respecto al eje «" + axis.Name + "»", StakeCommon.SaveOutput(table, o.OutputFile));
        }

        static void Show(StakeTable t, string file)
        {
            if (t == null) return;
            ListingCommands.Deliver(StakeListing.Table(t), AppSettings.Current.Listing, file);
        }

        [CommandMethod("ITCP", "ITREPEJE", CommandFlags.Modal)]
        public void AxisCmd()
        {
            try
            {
                var o = Cfg.Axis;
                if (!OptionsForm.Edit("Replanteo de puntos del eje", ref o, "Puntos de un eje cada cierto intervalo (y en los puntos singulares), a un lado, al otro o a ambos, con coordenadas y, si se indican bases, azimut y distancia por polares o bisección.")) return;
                Cfg.Axis = o;
                StakeTable t;
                CadUtil.Msg(RunAxis(o, out t));
                Show(t, "replanteo_eje");
                AppSettings.Save();
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITREPPKDESP", CommandFlags.Modal)]
        public void PkDespCmd()
        {
            try
            {
                var o = Cfg.PkDesp;
                if (!OptionsForm.Edit("Puntos por PK y desplazamiento", ref o, "Coordenadas, azimut de la perpendicular al eje y radio de unas parejas de PK y desplazamiento (a mano o de un fichero .PKD). Los PK fuera del eje se omiten con aviso.")) return;
                Cfg.PkDesp = o;
                StakeTable t;
                CadUtil.Msg(RunPkDesp(o, out t));
                Show(t, "puntos_pk_desplazamiento");
                AppSettings.Save();
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITREPPUNTOS", CommandFlags.Modal)]
        public void PointsCmd()
        {
            try
            {
                var o = Cfg.Points;
                if (!OptionsForm.Edit("Replanteo de puntos", ref o, "Coordenadas y, con bases, azimut y distancia de los puntos del dibujo o de un fichero, por polares o por bisección.")) return;
                Cfg.Points = o;
                StakeTable t;
                CadUtil.Msg(RunPoints(o, out t));
                Show(t, "replanteo_puntos");
                AppSettings.Save();
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }

        [CommandMethod("ITCP", "ITREPPUNTOSEJE", CommandFlags.Modal)]
        public void PointsAxisCmd()
        {
            try
            {
                var o = Cfg.PointsAxis;
                if (!OptionsForm.Edit("Replanteo de puntos con respecto a un eje", ref o, "PK y desplazamiento de cada punto respecto a un eje, ordenados por PK, y con bases su azimut y distancia. Los puntos que no se proyectan sobre el eje se omiten con aviso.")) return;
                Cfg.PointsAxis = o;
                StakeTable t;
                CadUtil.Msg(RunPointsAxis(o, out t));
                Show(t, "replanteo_puntos_eje");
                AppSettings.Save();
            }
            catch (System.Exception ex) { StakeCommon.Fail(ex); }
        }
    }
}
