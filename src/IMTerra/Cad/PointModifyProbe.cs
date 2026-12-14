using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.PointModifyProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 054 (<c>ITPRUEBA054</c>): con <c>Demo1.pun</c> de <c>ITCP_PRUEBAS25\puntos_054</c> ejerce las siete órdenes de
    /// Modificar y localizar sin cuadros ni clics (sus <c>Run…</c>) y comprueba la vista, los hipervínculos, las incertidumbres, que las órdenes de
    /// edición los conservan (RNF-2), la escala, el formato y el símbolo, el giro 3D frente a el programa de referencia, el intercambio de ejes, las vistas previas y
    /// los cuadros. Borra el dibujo abierto: se lanza en uno de pruebas. El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>pr054_probe.txt</c>).
    /// </summary>
    public class PointModifyProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out, _link;
        Database _db;

        void Line(string text) { File.AppendAllText(_report, text + Environment.NewLine, new UTF8Encoding(false)); }

        void Check(string name, bool ok, string detail = "")
        {
            Line((ok ? "OK    " : "FALLO ") + name + (string.IsNullOrEmpty(detail) ? "" : " — " + detail.Replace("\n", " / ")));
            if (!ok) _bad++;
        }

        void Section(string name, Action action)
        {
            Line("-- " + name);
            try { action(); }
            catch (System.Exception ex) { _bad++; Line("FALLO excepción en «" + name + "»: " + ex); }
        }

        static string P3(Point3d p) { return "(" + p.X.ToString("0.000", Inv) + ", " + p.Y.ToString("0.000", Inv) + ", " + p.Z.ToString("0.000", Inv) + ")"; }

        [CommandMethod("ITCP", "ITPRUEBA054", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "puntos_054");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr054_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;
            _link = Path.Combine(_src, "hipervinculo_prueba.txt");

            if (ProbeData.Omit("ITPRUEBA054", Line, _src, "Demo1.pun", "hipervinculo_prueba.txt")) return;
            Section("datos", Setup);
            if (PointIds().Count == 101)
            {
                Section("buscar punto", Locate);
                Section("hipervínculos", Links);
                Section("incertidumbres", Uncertainties);
                Section("las órdenes de edición conservan hipervínculo e incertidumbres (RNF-2)", KeepData);
                Section("cambiar escala", Scale);
                Section("cambiar formato y símbolo", Format);
                Section("girar 3D", Rotate3D);
                Section("intercambio de ejes", Swap);
                Section("cuadros, vistas previas y menú", Interface);
            }
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA054: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        // ------------------------------------------------------------------ utilidades

        List<ObjectId> PointIds()
        {
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var l = PointService.AllPointIds(tr, _db);
                tr.Commit();
                return l;
            }
        }

        List<EditPoint> All()
        {
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var l = PointService.AllEditPoints(tr, _db);
                tr.Commit();
                return l;
            }
        }

        EditPoint Find(string name) { return All().First(p => p.Name == name); }

        ObjectId IdOf(string name) { return (ObjectId)Find(name).Tag; }

        T With<T>(ObjectId id, Func<Transaction, BlockReference, T> f)
        {
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var r = f(tr, (BlockReference)tr.GetObject(id, OpenMode.ForRead));
                tr.Commit();
                return r;
            }
        }

        static int Colours(Bitmap bmp)
        {
            var seen = new HashSet<int>();
            for (int y = 0; y < bmp.Height; y += 3)
                for (int x = 0; x < bmp.Width; x += 3)
                    seen.Add(bmp.GetPixel(x, y).ToArgb());
            return seen.Count;
        }

        // ------------------------------------------------------------------ datos

        void Setup()
        {
            string pun = Path.Combine(_src, "Demo1.pun");
            Check("Demo1.pun y el hipervínculo de prueba", File.Exists(pun) && File.Exists(_link), pun);
            var fmt = new PointFormat { Fields = PointFormat.ParseFields("NXYZC"), Separator = FieldSeparator.Espacios };
            var pts = PointFile.Read(pun, fmt, new List<string>());
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) tr.GetObject(id, OpenMode.ForWrite).Erase();
                var o = AppSettings.Clone(AppSettings.Current.Points);
                o.Draw3D = true;
                PointService.Insert(tr, _db, pts, o);
                tr.Commit();
            }
            Check("101 puntos dibujados", PointIds().Count == 101, PointIds().Count.ToString());
        }

        // ------------------------------------------------------------------ buscar

        void Locate()
        {
            var all = All();
            PointView v;
            // En modo guion con la ventana minimizada, la primera llamada no cambia el alto de la vista (visto en la 051): una de calentamiento
            PointModifyCommands.RunLocate(all, "6", 10, out v);
            using (var v0 = CadUtil.Ed.GetCurrentView()) Line("INFO  tras la llamada de calentamiento: alto " + v0.Height.ToString("0.###", Inv));
            string msg = PointModifyCommands.RunLocate(all, "5", 10, out v);
            Check("Punto 5 con margen 10: centro (260,736; 284,925), altura 20", v != null && Math.Abs(v.CenterX - 260.736) < 0.001 && Math.Abs(v.CenterY - 284.925) < 0.001 && Math.Abs(v.Height - 20) < 1e-9, msg);
            try
            {
                using (var view = CadUtil.Ed.GetCurrentView())
                    Check("La vista del CAD queda con esa altura y en el punto", Math.Abs(view.Height - 20) < 0.01 && Math.Abs(view.Target.X - 260.736) < 0.01 && Math.Abs(view.Target.Y - 284.925) < 0.01,
                        "altura " + view.Height.ToString("0.###", Inv) + ", destino " + P3(view.Target) + (Prompts.ZoomError != null ? " · " + Prompts.ZoomError : ""));
            }
            catch (System.Exception ex) { Check("La vista del CAD se puede leer", false, ex.Message); }
            msg = PointModifyCommands.RunLocate(all, "99999", 10, out v);
            Check("Un nombre que no existe: «Punto no encontrado.»", v == null && msg == "Punto no encontrado.", msg);
            msg = PointModifyCommands.RunLocate(all, " 5 ", 10, out v);
            Check("Con espacios alrededor también lo encuentra", v != null, msg);
        }

        // ------------------------------------------------------------------ hipervínculos

        void Links()
        {
            var id5 = IdOf("5");
            int n = PointModifyCommands.RunAddLink(_db, new[] { id5 }, _link);
            var links = PointModifyCommands.LinksOf(_db, id5);
            Check("Asignar: el punto 5 tiene el hipervínculo (colección del CAD)", n == 1 && links.Count == 1 && links[0] == _link, string.Join(" | ", links));
            Check("Asignar dos veces el mismo no lo repite", PointModifyCommands.RunAddLink(_db, new[] { id5 }, _link) == 0 && PointModifyCommands.LinksOf(_db, id5).Count == 1);
            string second = Path.Combine(_src, "Demo1.pun");
            PointModifyCommands.RunAddLink(_db, new[] { id5 }, second);
            Check("Admite varios por punto", PointModifyCommands.LinksOf(_db, id5).Count == 2);
            string apps = With(id5, (tr, br) =>
            {
                var rb = br.XData;
                return rb == null ? "" : string.Join(",", rb.AsArray().Where(t => t.TypeCode == (int)DxfCode.ExtendedDataRegAppName).Select(t => (string)t.Value));
            });
            Line("INFO  aplicaciones de datos extendidos del punto 5 con hipervínculos: " + apps);
            Check("Sus datos INGEMISUR_TCP siguen ahí", apps.Contains("INGEMISUR_TCP") && With(id5, (tr, br) => PointService.Read(tr, br).Name) == "5", apps);
            Check("Quitar: sin hipervínculos", PointModifyCommands.RunRemoveLinks(_db, new[] { id5 }) == 1 && PointModifyCommands.LinksOf(_db, id5).Count == 0);
            PointModifyCommands.RunAddLink(_db, new[] { id5 }, _link);
            Check("La ruta se resuelve tal cual si es absoluta", PointModifyService.Resolve(_link, _db) == _link);
            Check("Un fichero que no existe da el aviso", (PointModifyService.Open(Path.Combine(_src, "no_existe_054.txt")) ?? "").StartsWith("No se encuentra el fichero"));
            Check("Un punto sin enlace no tiene ninguno", PointModifyCommands.LinksOf(_db, IdOf("6")).Count == 0);
        }

        // ------------------------------------------------------------------ incertidumbres

        void Uncertainties()
        {
            int total, with = PointModifyCommands.CountUncertainties(_db, out total);
            Check("Recuento inicial: 101 puntos, 0 con incertidumbres", total == 101 && with == 0, total + " / " + with);
            var all = All().OrderBy(p => p.Name.Length).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();
            var first16 = all.Take(16).ToList();
            int n = PointModifyCommands.RunUncertainty(_db, first16, new UncertaintyOptions { X = 0.01, Y = 0.01, Z = 0.01 });
            Check("Asignar 0,01 a 16 puntos", n == 16 && PointModifyCommands.CountUncertainties(_db, out total) == 16, n.ToString());
            n = PointModifyCommands.RunUncertainty(_db, all, new UncertaintyOptions { X = 0.05, Y = 0.02, Z = 0.03, Overwrite = false });
            Check("Asignar 0,05 a todos sin sobrescribir: cambian 85 (como el programa de referencia)", n == 85 && PointModifyCommands.CountUncertainties(_db, out total) == 101, n.ToString());
            var u1 = With((ObjectId)first16[0].Tag, (tr, br) => PointModifyService.ReadUncertainty(br));
            var u2 = With((ObjectId)all[50].Tag, (tr, br) => PointModifyService.ReadUncertainty(br));
            Check("Los 16 conservan 0,01 y los demás 0,05 / 0,02 / 0,03", u1 != null && u1.X == 0.01 && u2 != null && u2.X == 0.05 && u2.Y == 0.02 && u2.Z == 0.03, u1 + " · " + u2);
            n = PointModifyCommands.RunUncertainty(_db, first16, new UncertaintyOptions { Action = AccionIncertidumbre.Eliminar });
            Check("Eliminar las de 16: quedan 85", n == 16 && PointModifyCommands.CountUncertainties(_db, out total) == 85, n.ToString());
            // el punto 5 con incertidumbres para la prueba de RNF-2
            PointModifyCommands.RunUncertainty(_db, new[] { Find("5") }, new UncertaintyOptions { X = 0.02, Y = 0.02, Z = 0.04, Overwrite = true });
            var u5 = With(IdOf("5"), (tr, br) => PointModifyService.ReadUncertainty(br));
            Check("El punto 5 con 0,02 / 0,02 / 0,04", u5 != null && u5.Z == 0.04, u5 == null ? "sin" : u5.ToString());
        }

        // ------------------------------------------------------------------ RNF-2

        void KeepData()
        {
            var p = Find("5");
            var m = p.Clone();
            m.Name = "5B"; m.Code = "PRUEBA054"; m.Level = 3; m.Layer = "PR054-CAPA"; m.X += 1; m.Z += 0.5;
            var r = new EditResult();
            r.Modified.Add(m); r.AddLayer("PR054-CAPA");
            PointEditCommands.Apply(_db, r, "Prueba RNF-2", null, true);
            var id = (ObjectId)p.Tag;
            var rec = With(id, (tr, br) => PointService.Read(tr, br));
            int level = With(id, (tr, br) => PointService.ReadLevel(br));
            string layer = With(id, (tr, br) => br.Layer);
            Check("Nombre, código, nivel, capa, X y cota cambiados (lo que hacen ITPUNRENUM, ITPUNCODIGO, ITPUNNIVEL, ITPUNCAPA, ITPUNTRASL e ITPUNCOTA)",
                rec.Name == "5B" && rec.Code == "PRUEBA054" && level == 3 && layer == "PR054-CAPA" && Math.Abs(rec.X - 261.736) < 1e-6 && Math.Abs(rec.Z - 47.63) < 1e-6,
                rec.Name + " " + rec.Code + " nivel " + level + " " + layer + " X " + rec.X.ToString("0.000", Inv) + " Z " + rec.Z.ToString("0.000", Inv));
            var links = PointModifyCommands.LinksOf(_db, id);
            var u = With(id, (tr, br) => PointModifyService.ReadUncertainty(br));
            Check("Tras editarlo sigue con su hipervínculo", links.Count == 1 && links[0] == _link, string.Join(" | ", links));
            Check("Tras editarlo sigue con sus incertidumbres", u != null && u.X == 0.02 && u.Z == 0.04, u == null ? "sin" : u.ToString());
            // giro 2D (ITPUNGIRAR) y vuelta atrás
            var g = Transform.Rotate(new[] { Find("5B") }, 250, 250, 50);
            PointEditCommands.Apply(_db, g, "Prueba RNF-2 giro", null, true);
            Check("Tras girarlo (ITPUNGIRAR) sigue con los dos", PointModifyCommands.LinksOf(_db, id).Count == 1 && With(id, (tr, br) => PointModifyService.ReadUncertainty(br)) != null);
            var back = Transform.Rotate(new[] { Find("5B") }, 250, 250, -50);
            PointEditCommands.Apply(_db, back, "Prueba RNF-2 giro", null, true);
            var orig = p.Clone(); orig.Tag = id;
            var r2 = new EditResult(); r2.Modified.Add(orig);
            PointEditCommands.Apply(_db, r2, "Prueba RNF-2 vuelta", null, true);
            var again = With(id, (tr, br) => PointService.Read(tr, br));
            Check("Vuelve a ser el punto 5 de antes", again.Name == "5" && Math.Abs(again.X - 260.736) < 1e-6 && Math.Abs(again.Y - 284.925) < 1e-6 && Math.Abs(again.Z - 47.13) < 1e-6,
                again.Name + " " + again.X.ToString("0.000", Inv) + " " + again.Y.ToString("0.000", Inv) + " " + again.Z.ToString("0.000", Inv));
        }

        // ------------------------------------------------------------------ escala

        ObjectId AddBlock(string block, double x, double y, double rot)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
                ObjectId def;
                if (bt.Has(block)) def = bt[block];
                else
                {
                    bt.UpgradeOpen();
                    var btr = new BlockTableRecord { Name = block };
                    def = bt.Add(btr);
                    tr.AddNewlyCreatedDBObject(btr, true);
                    var c = new Circle(Point3d.Origin, Vector3d.ZAxis, 1);
                    btr.AppendEntity(c); tr.AddNewlyCreatedDBObject(c, true);
                }
                var br = new BlockReference(new Point3d(x, y, 0), def) { Rotation = rot };
                var id = CadUtil.Add(tr, CadUtil.ModelSpace(tr, _db), br);
                tr.Commit();
                return id;
            }
        }

        void Scale()
        {
            // la regla del cuadro: cambiar la escala recalcula la altura × nueva / vieja (D-5 de Puntos.md, §70)
            var o = new ScaleEditOptions { Height = 2, ScaleValue = 1000 };
            o.Scale = 500;
            Check("Cuadro: altura 2 a 1:1000 → 1 a 1:500", Math.Abs(o.Height - 1) < 1e-9 && o.ScaleValue == 500, o.Height.ToString(Inv));
            var c = AppSettings.Clone(o);
            Check("Al copiar o leer la configuración la altura no se recalcula", Math.Abs(c.Height - 1) < 1e-9 && c.ScaleValue == 500, c.Height + " · " + c.ScaleValue);

            var p5 = Find("5"); var p6 = Find("6"); var p8 = Find("8");
            var near = AddBlock("PR054_ARBOL", p5.X + 0.0005, p5.Y, 0);
            var far = AddBlock("PR054_ARBOL", p6.X + 0.002, p6.Y, 0);
            var turned = AddBlock("PR054_ARBOL", p8.X, p8.Y, 0.5);
            double h0 = With(IdOf("5"), (tr, br) => br.ScaleFactors.X);
            var before = With(IdOf("5"), (tr, br) => br.AttributeCollection.Cast<ObjectId>().Select(a => (AttributeReference)tr.GetObject(a, OpenMode.ForRead)).Select(a => new[] { a.Position.X - br.Position.X, a.Position.Y - br.Position.Y, a.Height }).ToList());
            int pts, blocks;
            string msg = PointModifyCommands.RunScale(_db, null, new ScaleEditOptions { Height = 2 * h0, ScaleValue = 1000, ModifyBlocks = true, SkipTwoThreePoint = true }, out pts, out blocks);
            Check("Altura × 2: los 101 puntos y 1 bloque (el de 0,5 mm; no el de 2 mm ni el girado)", pts == 101 && blocks == 1, msg);
            var after = With(IdOf("5"), (tr, br) => br.AttributeCollection.Cast<ObjectId>().Select(a => (AttributeReference)tr.GetObject(a, OpenMode.ForRead)).Select(a => new[] { a.Position.X - br.Position.X, a.Position.Y - br.Position.Y, a.Height }).ToList());
            bool ok = before.Count == after.Count && before.Count == 3;
            for (int i = 0; ok && i < before.Count; i++)
                ok = Math.Abs(after[i][0] - 2 * before[i][0]) < 1e-6 && Math.Abs(after[i][1] - 2 * before[i][1]) < 1e-6 && Math.Abs(after[i][2] - 2 * before[i][2]) < 1e-9;
            Check("El punto entero se escala: textos con el doble de altura y de separación", ok && Math.Abs(With(IdOf("5"), (tr, br) => br.ScaleFactors.X) - 2 * h0) < 1e-9,
                string.Join(" / ", after.Select(a => a[2].ToString("0.###", Inv))));
            Check("El bloque que coincide se escala ×2 y los otros no",
                Math.Abs(With(near, (tr, br) => br.ScaleFactors.X) - 2) < 1e-9 && Math.Abs(With(far, (tr, br) => br.ScaleFactors.X) - 1) < 1e-9 && Math.Abs(With(turned, (tr, br) => br.ScaleFactors.X) - 1) < 1e-9);
            msg = PointModifyCommands.RunScale(_db, null, new ScaleEditOptions { Height = h0, ScaleValue = 1000, ModifyBlocks = true, SkipTwoThreePoint = false }, out pts, out blocks);
            Check("Vuelta a la altura inicial, ahora con el girado", pts == 101 && blocks == 2 && Math.Abs(With(near, (tr, br) => br.ScaleFactors.X) - 1) < 1e-9 && Math.Abs(With(turned, (tr, br) => br.ScaleFactors.X) - 0.5) < 1e-9, msg);
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (var id in new[] { near, far, turned }) tr.GetObject(id, OpenMode.ForWrite).Erase();
                tr.Commit();
            }
        }

        // ------------------------------------------------------------------ formato

        void Format()
        {
            var st = PointStyle.Default();
            st.Color = 1; st.Decimals = 3; st.Symbol = 35; st.SymbolSize = 1;
            st.Name.DX = -1; st.Name.DY = 1; st.Name.Justify = AttrJustify.Derecha;
            st.Code.Visible = true; st.Z.Height = 0.8;
            bool sym;
            string msg = PointModifyCommands.RunFormat(_db, All(), st, out sym);
            Check("Formato aplicado a los 101 y símbolo cambiado", msg.Contains("101 puntos") && sym, msg);
            var id = IdOf("5");
            double h = With(id, (tr, br) => br.ScaleFactors.X);
            var info = With(id, (tr, br) =>
            {
                string z = null; bool nameRight = false; Point3d nameAt = Point3d.Origin; double zh = 0; bool codeVis = false;
                foreach (ObjectId a in br.AttributeCollection)
                {
                    var ar = (AttributeReference)tr.GetObject(a, OpenMode.ForRead);
                    if (ar.Tag == PointService.TagZ) { z = ar.TextString; zh = ar.Height; }
                    if (ar.Tag == PointService.TagName) { nameRight = ar.HorizontalMode == TextHorizontalMode.TextRight; nameAt = ar.AlignmentPoint; }
                    if (ar.Tag == PointService.TagCode) codeVis = !ar.Invisible;
                }
                return Tuple.Create(br.ColorIndex, z, nameRight, nameAt - br.Position, zh, codeVis);
            });
            Check("Color 1 y cota con 3 decimales", info.Item1 == 1 && info.Item2 == "47.130", info.Item1 + " · " + info.Item2);
            Check("Nombre justificado a la derecha en (−1, 1) alturas", info.Item3 && Math.Abs(info.Item4.X + h) < 1e-6 && Math.Abs(info.Item4.Y - h) < 1e-6, info.Item4.X.ToString("0.###", Inv) + ", " + info.Item4.Y.ToString("0.###", Inv) + " (h " + h.ToString("0.###", Inv) + ")");
            Check("Cota con 0,8 alturas y código visible", Math.Abs(info.Item5 - 0.8 * h) < 1e-9 && info.Item6, info.Item5.ToString("0.###", Inv));
            var back = With(id, (tr, br) => PointModifyService.ReadStyle(tr, br));
            Check("Punto modelo: se lee el mismo formato", back.Color == 1 && back.Decimals == 3 && back.Name.Justify == AttrJustify.Derecha && Math.Abs(back.Name.DX + 1) < 1e-4 && Math.Abs(back.Name.DY - 1) < 1e-4 && Math.Abs(back.Z.Height - 0.8) < 1e-6 && back.Code.Visible,
                back.Color + " " + back.Decimals + " " + back.Name.Justify + " " + back.Name.DX + "," + back.Name.DY + " " + back.Z.Height);
            int code; double size; int circles = 0, lines = 0;
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                PointModifyService.ReadSymbol(tr, _db, out code, out size);
                var bt = (BlockTable)tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId e in (BlockTableRecord)tr.GetObject(bt[PointService.BlockName], OpenMode.ForRead))
                {
                    var o = tr.GetObject(e, OpenMode.ForRead);
                    if (o is Circle) circles++;
                    if (o is Line) lines++;
                }
                tr.Commit();
            }
            Check("Símbolo 35 (× con círculo) de tamaño 1 en la definición", code == 35 && Math.Abs(size - 1) < 1e-9 && circles == 1 && lines == 2, code + " " + size + " · " + lines + " líneas, " + circles + " círculos");
            Check("El formato no quita el hipervínculo (el programa de referencia sí, D-5)", PointModifyCommands.LinksOf(_db, id).Count == 1);
            Check("Ni las incertidumbres", With(id, (tr, br) => PointModifyService.ReadUncertainty(br)) != null);
            // vuelta al formato y al símbolo de siempre
            msg = PointModifyCommands.RunFormat(_db, All(), PointStyle.Default(), out sym);
            var def = With(id, (tr, br) => PointModifyService.ReadStyle(tr, br));
            Check("Formato por defecto: vuelve a ser el punto de siempre", sym && def.Color == 256 && def.Decimals == 2 && def.Name.Justify == AttrJustify.Izquierda && Math.Abs(def.Name.DX - 0.5) < 1e-4 && Math.Abs(def.Name.DY - 0.4) < 1e-4, msg);
        }

        // ------------------------------------------------------------------ giro 3D

        void Rotate3D()
        {
            var r = Transform.Rotate3D(All(), 250, 250, 40, Axis3.X, 100);
            PointEditCommands.Apply(_db, r, "Giro 3D", null, true);
            var p = With(IdOf("5"), (tr, br) => Tuple.Create(br.Position, PointService.Read(tr, br)));
            Check("Eje X 100 gon por (250, 250, 40): el 5 en (260,736; 242,870; 74,925) como el programa de referencia",
                Math.Abs(p.Item1.X - 260.736) < 0.001 && Math.Abs(p.Item1.Y - 242.870) < 0.001 && Math.Abs(p.Item1.Z - 74.925) < 0.001 && Math.Abs(p.Item2.Z - 74.925) < 0.001, P3(p.Item1));
            r = Transform.Rotate3D(All(), 250, 250, 40, Axis3.Z, 100);
            PointEditCommands.Apply(_db, r, "Giro 3D", null, true);
            p = With(IdOf("5"), (tr, br) => Tuple.Create(br.Position, PointService.Read(tr, br)));
            Check("Después eje Z 100 gon: (257,130; 260,736; 74,925), antihorario", Math.Abs(p.Item1.X - 257.130) < 0.001 && Math.Abs(p.Item1.Y - 260.736) < 0.001 && Math.Abs(p.Item1.Z - 74.925) < 0.001, P3(p.Item1));
            var cota = With(IdOf("5"), (tr, br) => br.AttributeCollection.Cast<ObjectId>().Select(a => (AttributeReference)tr.GetObject(a, OpenMode.ForRead)).First(a => a.Tag == PointService.TagZ).TextString);
            Check("La cota del texto se actualiza", cota == "74.93" || cota == "74.92", cota);
            Check("Sigue con hipervínculo e incertidumbres", PointModifyCommands.LinksOf(_db, IdOf("5")).Count == 1 && With(IdOf("5"), (tr, br) => PointModifyService.ReadUncertainty(br)) != null);
        }

        // ------------------------------------------------------------------ intercambio de ejes

        void Swap()
        {
            ObjectId lwId, p3Id;
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, _db);
                var lw = new Polyline();
                lw.AddVertexAt(0, new Point2d(100, 200), 0.5, 0, 0);
                lw.AddVertexAt(1, new Point2d(110, 200), 0, 0, 0);
                lw.AddVertexAt(2, new Point2d(110, 210), 0, 0, 0);
                lw.Elevation = 10;
                lw.Layer = "0";
                lwId = CadUtil.Add(tr, ms, lw);
                var p3 = new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(new[] { new Point3d(100, 200, 10), new Point3d(110, 205, 12) }), false);
                p3Id = CadUtil.Add(tr, ms, p3);
                tr.Commit();
            }
            var op = new AxisSwapOp(AxisSource.Y, AxisSource.MinusX, AxisSource.Z);
            var rep = PointModifyCommands.RunSwapPolylines(_db, new[] { lwId, p3Id }, op);
            Check("X ← Y, Y ← −X: dos polilíneas cambiadas en el sitio", rep.Changed == 2 && rep.Replaced == 0 && rep.ArcsLost == 0, PointModifyCommands.SwapReport(rep));
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var lw = (Polyline)tr.GetObject(lwId, OpenMode.ForRead);
                var v0 = lw.GetPoint3dAt(0);
                Check("Ligera: (100, 200, 10) → (200, −100, 10), mismo objeto y el arco conservado", Math.Abs(v0.X - 200) < 1e-9 && Math.Abs(v0.Y + 100) < 1e-9 && Math.Abs(v0.Z - 10) < 1e-9 && Math.Abs(lw.GetBulgeAt(0) - 0.5) < 1e-12, P3(v0) + " abultamiento " + lw.GetBulgeAt(0));
                var p3 = (Polyline3d)tr.GetObject(p3Id, OpenMode.ForRead);
                var pts = p3.Cast<ObjectId>().Select(v => ((PolylineVertex3d)tr.GetObject(v, OpenMode.ForRead)).Position).ToList();
                Check("3D: (110, 205, 12) → (205, −110, 12)", Math.Abs(pts[1].X - 205) < 1e-9 && Math.Abs(pts[1].Y + 110) < 1e-9 && Math.Abs(pts[1].Z - 12) < 1e-9, P3(pts[1]));
                tr.Commit();
            }
            rep = PointModifyCommands.RunSwapPolylines(_db, new[] { lwId }, new AxisSwapOp(AxisSource.MinusX, AxisSource.Y, AxisSource.Z));
            double bulge;
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction()) { bulge = ((Polyline)tr.GetObject(lwId, OpenMode.ForRead)).GetBulgeAt(0); tr.Commit(); }
            Check("Simetría (X ← −X): el arco cambia de signo", rep.Changed == 1 && Math.Abs(bulge + 0.5) < 1e-12, bulge.ToString(Inv));
            rep = PointModifyCommands.RunSwapPolylines(_db, new[] { lwId }, new AxisSwapOp(AxisSource.X, AxisSource.Z, AxisSource.Y));
            Check("Cambio de plano (Y ← Z, Z ← Y): sustituida por una 3D y el arco a tramo recto, con aviso", rep.Changed == 1 && rep.Replaced == 1 && rep.ArcsLost == 1, PointModifyCommands.SwapReport(rep));

            string outFile = Path.Combine(_out, "pr054_ejes.pun");
            if (File.Exists(outFile)) File.Delete(outFile);
            var fo = new AxisSwapFileOptions { NewX = OrigenCoordenada.Y, NewY = OrigenCoordenada.MenosX, NewZ = OrigenCoordenada.Z };
            var res = PointModifyCommands.RunSwapFile(Path.Combine(_src, "Demo1.pun"), outFile, fo);
            var lines = File.Exists(outFile) ? File.ReadAllLines(outFile) : new string[0];
            Check("Fichero: 101 puntos grabados con nombre, 3 decimales y código", res.Points.Count == 101 && lines.Length == 101 && lines.Contains("5 284.925 -260.736 47.130") && lines.Contains("110 237.945 -315.551 48.250 LBD"),
                res.Points.Count + " · " + lines.FirstOrDefault(l => l.StartsWith("5 ", StringComparison.Ordinal)));
            bool same = false;
            try { PointModifyCommands.RunSwapFile(outFile, outFile, fo); } catch (ArgumentException) { same = true; }
            Check("La salida no puede ser el mismo fichero que la entrada", same);
        }

        // ------------------------------------------------------------------ interfaz

        void Interface()
        {
            var styled = PointStyleSettings.From(PointStyle.Default());
            styled.Symbol = SimboloPunto.AspaCirculo; styled.Color = 1; styled.NameJustify = JustificacionTexto.Derecha; styled.NameDX = -1; styled.NameDY = 1; styled.CodeVisible = false;
            foreach (var set in new[]
            {
                Tuple.Create("previa_escala", (object)new ScaleEditOptions { Height = 1.5 }),
                Tuple.Create("previa_inc_asignar", (object)new UncertaintyOptions { X = 0.05, Y = 0.02, Z = 0.03 }),
                Tuple.Create("previa_inc_eliminar", (object)new UncertaintyOptions { Action = AccionIncertidumbre.Eliminar }),
                Tuple.Create("previa_formato", (object)new PointStyleSettings()),
                Tuple.Create("previa_formato_cambiado", (object)styled),
                Tuple.Create("previa_giro3d", (object)new Rotate3DOptions { Axis = EjeGiro.X, Angle = 100, OriginX = 250, OriginY = 250, OriginZ = 40 }),
                Tuple.Create("previa_ejes", (object)new AxisSwapOptions { NewX = OrigenCoordenada.Y, NewY = OrigenCoordenada.MenosX }),
                Tuple.Create("previa_ejes_fichero", (object)new AxisSwapFileOptions { NewX = OrigenCoordenada.X, NewY = OrigenCoordenada.Z, NewZ = OrigenCoordenada.Y })
            })
                Section("vista " + set.Item1, () =>
                {
                    var draw = Previews.For(set.Item2.GetType());
                    Check("Hay vista previa para " + set.Item2.GetType().Name, draw != null);
                    if (draw == null) return;
                    using (var bmp = new Bitmap(314, 455))
                    {
                        using (var g = Graphics.FromImage(bmp)) draw(g, new Rectangle(0, 0, 314, 455), set.Item2);
                        bmp.Save(Path.Combine(_out, "pr054_" + set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        int colours = Colours(bmp);
                        Check("Vista previa " + set.Item1 + " dibujada", colours >= 8, colours + " colores");
                    }
                });
            foreach (var dlg in new[]
            {
                Tuple.Create("formato", "Cambiar formato", (object)new PointStyleSettings()),
                Tuple.Create("escala", "Cambiar escala", (object)new ScaleEditOptions()),
                Tuple.Create("giro3d", "Girar puntos (3D)", (object)new Rotate3DOptions())
            })
                Section("cuadro " + dlg.Item1, () =>
                {
                    using (var f = new OptionsForm(dlg.Item2, dlg.Item3, "Prueba de la spec 054."))
                    {
                        f.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
                        f.Location = new System.Drawing.Point(-4000, -4000);
                        f.ShowInTaskbar = false;
                        f.Show();
                        System.Windows.Forms.Application.DoEvents();
                        using (var bmp = new Bitmap(f.Width, f.Height))
                        {
                            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                            bmp.Save(Path.Combine(_out, "pr054_dlg_" + dlg.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                            Check("Cuadro " + dlg.Item1 + " pintado", Colours(bmp) >= 12, f.Width + " × " + f.Height + ", " + Colours(bmp) + " colores");
                        }
                        f.Close();
                    }
                });
            Section("lista de hipervínculos", () =>
            {
                using (var bmp = HyperlinkListForm.Snapshot(new[] { _link, Path.Combine(_src, "Demo1.pun") }))
                {
                    bmp.Save(Path.Combine(_out, "pr054_dlg_hipervinculos.png"), System.Drawing.Imaging.ImageFormat.Png);
                    Check("Lista de hipervínculos pintada", Colours(bmp) >= 8, Colours(bmp) + " colores");
                }
            });
            var cmds = new[] { "ITPUNBUSCAR", "ITPUNHIPER", "ITPUNESCALA", "ITPUNFORMATO", "ITPUNINC", "ITPUNGIRARTRESD", "ITPUNEJES" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = IMTerra.Core.BarMenu.Tree(CommandTable.Panels).All().Where(n => n.Path.Contains("Puntos")).Select(n => n.Cmd).ToList();
            foreach (string cmd in cmds) Check(cmd + " en ITAYUDA, en la cinta y en el menú", help.Contains(cmd) && ribbon.Contains(cmd) && menu.Contains(cmd));
            var missing = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", missing != null && missing.Count == 0, missing == null ? "sin fuente" : (missing.Count == 0 ? "todos" : string.Join(", ", missing)));
        }
    }
}
