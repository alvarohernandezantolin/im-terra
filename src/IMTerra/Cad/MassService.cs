using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

namespace IMTerra.Cad
{
    /// <summary>
    /// Diagrama de masas en el CAD (spec 044): obtiene los volúmenes (dos <c>.TRA</c> o un segmento) o abre un <c>.DMS</c>, escribe el plan de
    /// <see cref="MassDraw"/> en el dibujo, vincula cada bloque con su polilínea y su texto (datos extendidos <c>MASAS</c> con el nombre del bloque) y guarda
    /// en el diccionario <c>ITCP_MASAS</c> el origen y los manejadores del último diagrama para redibujarlo (<i>Aplicar</i>) y borrarlo.
    /// </summary>
    public static class MassService
    {
        public const string XKind = "MASAS", DictName = "ITCP_MASAS", LinkKey = "DIAGRAMA";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string Require(string path, string what)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new FormatException("Indique el " + what + ".");
            return Path.GetFullPath(path.Trim());
        }

        // ------------------------------------------------------------------ Datos

        /// <summary>Estado del diagrama: abre el <c>.DMS</c> o calcula los tramos con los volúmenes y los factores, y guarda el <c>.DMS</c> si se indica.</summary>
        public static MassProject Compute(MassCadOptions o, out string title)
        {
            if (o.OpenExisting)
            {
                string f = Require(o.DmsFile, "fichero .DMS");
                if (!File.Exists(f)) throw new FileNotFoundException("No existe el .DMS: " + f, f);
                title = Path.GetFileNameWithoutExtension(f);
                return DmsFile.Read(f);
            }
            List<MassStretch> st;
            if (o.Source == MasasOrigen.DosTra)
            {
                string p1 = Require(o.FirstFile, "primer fichero .TRA"), p2 = Require(o.SecondFile, "segundo fichero .TRA");
                var res = CrossVolumeCalc.Run(TraFile.Read(p1), TraFile.Read(p2), new CrossVolumeOptions());
                st = MassCalc.FromCross(res, o.ToCore());
                title = Path.GetFileNameWithoutExtension(p2);
            }
            else
            {
                var so = AppSettings.Clone(AppSettings.Current.Cubicacion.Cubication);
                so.OutputFile = "";
                CubicationResult r;
                CubicationCommands.RunCubicate(so, out r);
                st = MassCalc.FromCubication(r, o.ToCore());
                title = "segmento";
            }
            if (st.Count == 0) throw new InvalidOperationException("No hay tramos con volumen: revise los ficheros de entrada.");
            var p = MassProject.Create(st, o.ToCore(), st[0].PkStart, st[st.Count - 1].Pk);
            if (!string.IsNullOrWhiteSpace(o.DmsFile)) DmsFile.Write(Path.GetFullPath(o.DmsFile.Trim()), p);
            return p;
        }

        /// <summary>
        /// Guarda el <c>.DMS</c> del proyecto. Si se leyó de uno de el programa de referencia (binario) no se sobrescribe: se escribe «&lt;nombre&gt;_IMTerra.DMS» a su lado.
        /// Devuelve la ruta escrita o nulo si no hay fichero indicado.
        /// </summary>
        public static string Save(MassProject p, MassCadOptions o)
        {
            if (string.IsNullOrWhiteSpace(o.DmsFile)) return null;
            string path = Path.GetFullPath(o.DmsFile.Trim());
            if (p.FromRefFile) path = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "_IMTerra.DMS");
            DmsFile.Write(path, p);
            return path;
        }

        /// <summary>Texto de resumen para la línea de comandos.</summary>
        public static string Summary(MassProject p)
        {
            var sb = new System.Text.StringBuilder();
            double cut = p.Stretches.Sum(s => s.Cut), fill = p.Stretches.Sum(s => s.Fill);
            sb.Append(p.Stretches.Count).Append(" tramos entre los P.K. ").Append(p.PkMin.ToString("0.###", Inv)).Append(" y ").Append(p.PkMax.ToString("0.###", Inv))
              .Append(": desmonte ").Append(cut.ToString("0.000", Inv)).Append(" m³ y terraplén ").Append(fill.ToString("0.000", Inv)).Append(" m³ (factores ")
              .Append(p.Options.CutFactor.ToString("0.###", Inv)).Append(" y ").Append(p.Options.FillFactor.ToString("0.###", Inv)).Append(").");
            foreach (var b in p.Model.Blocks)
                sb.Append("\n  ").Append(b.Name).Append(" (P.K. ").Append(b.PkStart.ToString("0.###", Inv)).Append(" a ").Append(b.PkEnd.ToString("0.###", Inv)).Append("): ").Append(b.Volume.ToString("0.0", Inv)).Append(" m³");
            foreach (string w in p.Warnings) sb.Append("\n  ** ").Append(w);
            return sb.ToString();
        }

        /// <summary>Inicio de los ejes cuando no se indica: el múltiplo del intervalo horizontal que queda por debajo del primer P.K. (0 con un primer P.K. de 5 y marcas cada 20, como el cuadro de el programa de referencia).</summary>
        public static double AutoStart(MassProject p, double hInterval)
        {
            double first = p.Stretches.Count > 0 ? p.Stretches[0].PkStart : p.PkMin;
            return hInterval > 1e-9 ? Math.Floor(first / hInterval + 1e-9) * hInterval : first;
        }

        // ------------------------------------------------------------------ Dibujo y vínculo

        static ResultBuffer ToBuffer(string text)
        {
            var rb = new ResultBuffer();
            for (int i = 0; i < text.Length; i += 250) rb.Add(new TypedValue((int)DxfCode.Text, text.Substring(i, Math.Min(250, text.Length - i))));
            return rb;
        }

        static DBDictionary GetDict(Transaction tr, Database db, bool create)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            if (nod.Contains(DictName)) return (DBDictionary)tr.GetObject(nod.GetAt(DictName), create ? OpenMode.ForWrite : OpenMode.ForRead);
            if (!create) return null;
            nod.UpgradeOpen();
            var d = new DBDictionary();
            nod.SetAt(DictName, d);
            tr.AddNewlyCreatedDBObject(d, true);
            return d;
        }

        /// <summary>Vínculo del último diagrama dibujado.</summary>
        public sealed class Link
        {
            public double OriginX, OriginY;
            public List<string> Handles = new List<string>();
        }

        static Link ReadLink(Transaction tr, Database db)
        {
            var d = GetDict(tr, db, false);
            if (d == null || !d.Contains(LinkKey)) return null;
            var xr = (Xrecord)tr.GetObject(d.GetAt(LinkKey), OpenMode.ForRead);
            var rb = xr.Data;
            if (rb == null) return null;
            string text = string.Concat(rb.AsArray().Select(t => (string)t.Value));
            var l = new Link();
            foreach (string line in text.Split('\n'))
            {
                var f = line.Split('\t');
                if (f[0] == "ORIGEN" && f.Length >= 3) { double.TryParse(f[1], NumberStyles.Float, Inv, out l.OriginX); double.TryParse(f[2], NumberStyles.Float, Inv, out l.OriginY); }
                else if (f[0] == "HANDLES" && f.Length >= 2) l.Handles.AddRange(f[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            }
            return l;
        }

        static void SaveLink(Transaction tr, Database db, Link l)
        {
            var d = GetDict(tr, db, true);
            string text = "ORIGEN\t" + l.OriginX.ToString("R", Inv) + "\t" + l.OriginY.ToString("R", Inv) + "\nHANDLES\t" + string.Join(",", l.Handles);
            if (d.Contains(LinkKey)) { var xr = (Xrecord)tr.GetObject(d.GetAt(LinkKey), OpenMode.ForWrite); xr.Data = ToBuffer(text); }
            else { var xr = new Xrecord { Data = ToBuffer(text) }; d.SetAt(LinkKey, xr); tr.AddNewlyCreatedDBObject(xr, true); }
        }

        /// <summary>Origen del último diagrama (para redibujarlo en el mismo sitio); falso si no hay.</summary>
        public static bool LastOrigin(out double x, out double y)
        {
            x = y = 0;
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var l = ReadLink(tr, db);
                tr.Commit();
                if (l == null) return false;
                x = l.OriginX; y = l.OriginY;
                return true;
            }
        }

        static int EraseHandles(Transaction tr, Database db, IEnumerable<string> handles)
        {
            int n = 0;
            foreach (string h in handles)
            {
                long v;
                if (!long.TryParse(h, NumberStyles.HexNumber, Inv, out v)) continue;
                ObjectId id;
                if (!db.TryGetObjectId(new Handle(v), out id) || id.IsNull || id.IsErased) continue;
                var e = tr.GetObject(id, OpenMode.ForWrite) as Entity;
                if (e == null) continue;
                e.Erase(); n++;
            }
            return n;
        }

        /// <summary>
        /// Dibuja el diagrama (borrando antes el último con el mismo vínculo) y devuelve el número de entidades. En el tipo «Acumulado» tras mover tierras
        /// se dibuja cada bloque con lo que le queda.
        /// </summary>
        public static int Draw(MassProject p, MassCadOptions o, double ox, double oy)
        {
            var curves = MassCurve.Build(p.Stretches);
            double start = o.PkStart == 0 ? AutoStart(p, o.HInterval) : o.PkStart;
            var d = o.ToDraw(start, p.PkMax, ox, oy);
            d.PkStart = start;
            d.UseRemaining = d.Type == MassDiagram.Blocks && p.Model.Moves.Count > 0;
            var plan = MassDraw.Build(curves, p.Model.Blocks, d);
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var old = ReadLink(tr, db);
                if (old != null) EraseHandles(tr, db, old.Handles);
                foreach (var kv in MassDraw.Layers) CadUtil.EnsureLayer(tr, db, kv.Key, (short)kv.Value);
                List<string> warnings;
                var handles = CrossDrawService.Write(tr, db, plan, "", new Dictionary<int, double>(), out warnings);
                var link = new Link { OriginX = ox, OriginY = oy };
                foreach (var kv in handles)
                {
                    link.Handles.AddRange(kv.Value);
                    if (kv.Key < 1 || kv.Key > p.Model.Blocks.Count) continue;
                    string name = p.Model.Blocks[kv.Key - 1].Name;
                    foreach (string h in kv.Value)
                    {
                        ObjectId id;
                        if (!db.TryGetObjectId(new Handle(long.Parse(h, NumberStyles.HexNumber, Inv)), out id)) continue;
                        var e = (Entity)tr.GetObject(id, OpenMode.ForWrite);
                        CadUtil.SetXData(e, XKind, new TypedValue((int)DxfCode.ExtendedDataAsciiString, name));
                    }
                }
                SaveLink(tr, db, link);
                tr.Commit();
                return plan.Count;
            }
        }

        /// <summary>Borra el último diagrama dibujado; devuelve cuántas entidades.</summary>
        public static int EraseLast()
        {
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var l = ReadLink(tr, db);
                int n = l == null ? 0 : EraseHandles(tr, db, l.Handles);
                if (l != null) { l.Handles.Clear(); SaveLink(tr, db, l); }
                tr.Commit();
                return n;
            }
        }

        // ------------------------------------------------------------------ Bloques designados en el dibujo

        /// <summary>Nombre del bloque (D1, T1…) de una entidad del diagrama; nulo si no es de un diagrama de IM-Terra.</summary>
        public static string BlockName(Transaction tr, ObjectId id)
        {
            var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
            if (e == null || CadUtil.XKind(e) != XKind) return null;
            var v = CadUtil.GetXData(e);
            return v != null && v.Length > 2 ? v[2].Value as string : null;
        }

        /// <summary>Pide un clic sobre el borde de un bloque del diagrama (o su texto) y devuelve su nombre; nulo si se cancela o no es un bloque.</summary>
        public static string PickBlock(string msg)
        {
            var o = new PromptEntityOptions("\n" + msg + " (clic sobre su borde o su texto): ") { AllowNone = true };
            o.SetRejectMessage("\nNo es una polilínea ni un texto.");
            o.AddAllowedClass(typeof(Polyline), true); o.AddAllowedClass(typeof(DBText), true);
            var r = CadUtil.Ed.GetEntity(o);
            if (r.Status != PromptStatus.OK) return null;
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                string name = BlockName(tr, r.ObjectId);
                tr.Commit();
                if (name == null) CadUtil.Msg("** Esa entidad no es un bloque del diagrama de masas.");
                return name;
            }
        }

        /// <summary>Encuadra la vista en el bloque dado; falso si no está dibujado.</summary>
        public static bool Locate(string name)
        {
            var db = CadUtil.Doc.Database;
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var l = ReadLink(tr, db);
                if (l == null) return false;
                foreach (string h in l.Handles)
                {
                    ObjectId id;
                    long v;
                    if (!long.TryParse(h, NumberStyles.HexNumber, Inv, out v) || !db.TryGetObjectId(new Handle(v), out id) || id.IsErased) continue;
                    var pl = tr.GetObject(id, OpenMode.ForRead) as Polyline;
                    if (pl == null || BlockName(tr, id) != name) continue;
                    var ext = pl.GeometricExtents;
                    tr.Commit();
                    Prompts.ZoomTo(ext.MinPoint, ext.MaxPoint, 0.4);
                    return true;
                }
                tr.Commit();
                return false;
            }
        }

        // ------------------------------------------------------------------ Posición de vertederos y acopios

        /// <summary>Pide un punto del dibujo y da su P.K. y su distancia al eje; falso si se cancela o el punto no proyecta sobre el eje.</summary>
        public static bool PickPosition(PlanAxis axis, string msg, out double pk, out double offset)
        {
            pk = offset = 0;
            Point3d pt;
            if (!Prompts.Point(msg, out pt)) return false;
            var q = AxisQuery.Project(axis, pt.X, pt.Y);
            if (Math.Abs(q.Excess) > 1e-6) { CadUtil.Msg("** El punto no proyecta sobre el eje."); return false; }
            pk = Math.Round(q.Pk, 3); offset = Math.Round(Math.Abs(q.Offset), 3);
            return true;
        }
    }
}
