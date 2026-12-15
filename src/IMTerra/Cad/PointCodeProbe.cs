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

[assembly: CommandClass(typeof(IMTerra.Cad.PointCodeProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 055 (<c>ITPRUEBA055</c>): con <c>Demo1.pun</c> y la copia de la BDC de el programa de referencia de <c>ITCP_PRUEBAS25\puntos_055</c>
    /// ejerce las órdenes de Códigos y resto sin cuadros ni clics (sus <c>Run…</c>) y comprueba los niveles y códigos frente a el programa de referencia, que se
    /// conservan hipervínculo e incertidumbres, el listado de códigos y la BDC propia (en la carpeta de salida), las tablas de puntos, la
    /// comparación de ficheros, los formatos de nube del CAD, las vistas previas y los cuadros. No inserta la nube (se hace en pantalla).
    /// Borra el dibujo abierto: se lanza en uno de pruebas. El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>pr055_probe.txt</c>).
    /// </summary>
    public class PointCodeProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out;
        Database _db;
        List<CodeEntry> _bdc;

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

        [CommandMethod("ITCP", "ITPRUEBA055", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "puntos_055");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr055_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;

            if (ProbeData.Omit("ITPRUEBA055", Line, _src, "Demo1.pun", "Demo1_mod.pun", "REF_es_copia.BDC", "r1_clasificar.txt", "PNOA_2014_AND-NE_414-4082_ORT-CLA-COL.laz")) return;
            Section("datos", Setup);
            if (All().Count == 101 && _bdc != null)
            {
                Section("clasificar por niveles", Classify);
                Section("códigos a partir de polilíneas", CodePoly);
                Section("hipervínculo e incertidumbres conservados", KeepData);
                Section("códigos diferentes y BDC propia", Distinct);
                Section("rotular puntos", Rotulate);
                Section("comparación de dos ficheros", Compare);
                Section("nube de puntos (formatos)", Cloud);
                Section("cuadros, vistas previas y menú", Interface);
            }
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA055: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        // ------------------------------------------------------------------ utilidades

        List<EditPoint> All()
        {
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var l = PointService.AllEditPoints(tr, _db);
                tr.Commit();
                return l;
            }
        }

        Dictionary<string, EditPoint> ByName() { return All().ToDictionary(p => p.Name); }

        void ApplyResult(EditResult r)
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                PointEditService.Apply(tr, _db, r, AppSettings.Current.Points);
                tr.Commit();
            }
        }

        /// <summary>Volcado de el programa de referencia (<c>pdump.lsp</c>) → nombre, código y nivel.</summary>
        Dictionary<string, Tuple<string, int>> Dump(string file)
        {
            var d = new Dictionary<string, Tuple<string, int>>();
            foreach (string l in File.ReadAllLines(Path.Combine(_src, file), Encoding.UTF8))
            {
                var f = l.Split('|');
                if (f.Length < 5) continue;
                var s = f[3].Split(';');
                var m = System.Text.RegularExpressions.Regex.Match(f[4], @"280=(\d+)");
                d[s[0]] = Tuple.Create(s.Length > 1 ? s[1] : "", m.Success ? int.Parse(m.Groups[1].Value, Inv) : 0);
            }
            return d;
        }

        static int Colours(Bitmap bmp)
        {
            var seen = new HashSet<int>();
            for (int y = 0; y < bmp.Height; y += 3)
                for (int x = 0; x < bmp.Width; x += 3)
                    seen.Add(bmp.GetPixel(x, y).ToArgb());
            return seen.Count;
        }

        int Count(string type, string layer)
        {
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                int n = 0;
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e != null && e.Layer == layer && id.ObjectClass.DxfName == type) n++;
                }
                tr.Commit();
                return n;
            }
        }

        // ------------------------------------------------------------------ datos

        void Setup()
        {
            string pun = Path.Combine(_src, "Demo1.pun"), bdc = Path.Combine(_src, "REF_es_copia.BDC");
            Check("Demo1.pun y la copia de la BDC", File.Exists(pun) && File.Exists(bdc), _src);
            _bdc = BdcFile.Read(bdc).Entries;
            Check("BDC con 19 códigos", _bdc.Count == 19, _bdc.Count.ToString(Inv));
            var fmt = new PointFormat { Fields = PointFormat.ParseFields("NXYZC"), Separator = FieldSeparator.Espacios };
            var pts = PointFile.Read(pun, fmt, new List<string>());
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) tr.GetObject(id, OpenMode.ForWrite).Erase();
                PointService.Insert(tr, _db, pts, AppSettings.Clone(AppSettings.Current.Points));
                tr.Commit();
            }
            // Como el programa de referencia tras importar: todos con nivel 1
            ApplyResult(Levels.SetLevel(All(), 1));
            var all = All();
            Check("101 puntos en nivel 1", all.Count == 101 && all.All(p => p.Level == 1), all.Count + " puntos");
            // Hipervínculo e incertidumbres en el 110 para ver que se conservan
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var e = (Entity)tr.GetObject((ObjectId)all.First(p => p.Name == "110").Tag, OpenMode.ForWrite);
                PointModifyService.AddLink(e, pun);
                PointModifyService.WriteUncertainty(tr, _db, e, new PointUncertainty(0.01, 0.02, 0.03));
                tr.Commit();
            }
        }

        // ------------------------------------------------------------------ clasificar

        void Classify()
        {
            var r = PointCodeCommands.RunClassify(All(), _bdc, new ClassifyOptions { Unmatched = NivelSinCodigo.Nivel1 });
            Check("64 puntos clasificados (como el programa de referencia)", r.Modified.Count == 64, string.Join(" ", r.Info));
            ApplyResult(r);
            var r1 = Dump("r1_clasificar.txt");
            var bad = All().Where(p => p.Level != r1[p.Name].Item2).Select(p => p.Name + ":" + p.Level + "/" + r1[p.Name].Item2).ToList();
            Check("Los 101 niveles iguales que los de el programa de referencia (r1)", bad.Count == 0, bad.Count == 0 ? "101" : string.Join(", ", bad.Take(10)));
            var again = PointCodeCommands.RunClassify(All(), _bdc, new ClassifyOptions());
            Check("Repetir no cambia nada", again.Modified.Count == 0, string.Join(" ", again.Info));
            // Con «dejarlos»: un punto con un código que no está y nivel 4 sigue en 4
            var p112 = All().First(p => p.Name == "112").Clone();
            p112.Code = "ZZZ"; p112.Level = 4;
            var keep = PointCodeCommands.RunClassify(new List<EditPoint> { p112 }, _bdc, new ClassifyOptions());
            var to1 = PointCodeCommands.RunClassify(new List<EditPoint> { p112 }, _bdc, new ClassifyOptions { Unmatched = NivelSinCodigo.Nivel1 });
            Check("Sin fila: «dejarlos» no lo cambia; «nivel 1» como el programa de referencia", keep.Modified.Count == 0 && to1.Modified.Count == 1 && to1.Modified[0].Level == 1);
        }

        // ------------------------------------------------------------------ códigos por polilíneas

        void CodePoly()
        {
            ObjectId a, b;
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, _db);
                CadUtil.EnsureLayer(tr, _db, "PR_VERTICES", 1);
                CadUtil.EnsureLayer(tr, _db, "PR_TRAMO", 3);
                var p1 = new Polyline { Layer = "PR_VERTICES" };
                double[] v = { 317.67, 222.54, 315.601, 237.945, 313.98, 251.949, 300.0, 260.0 };
                for (int i = 0; i < v.Length; i += 2) p1.AddVertexAt(i / 2, new Point2d(v[i], v[i + 1]), 0, 0, 0);
                a = CadUtil.Add(tr, ms, p1);
                var p2 = new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection(new[] { new Point3d(246.992, 246.469, 10), new Point3d(266.992, 246.469, 90) }), false) { Layer = "PR_TRAMO" };
                b = CadUtil.Add(tr, ms, p2);
                tr.Commit();
            }
            int skipped;
            var polys = PointCodeCommands.ReadPolylines(_db, new[] { a, b }, out skipped);
            Check("Dos polilíneas leídas (ligera y 3D)", polys.Count == 2 && skipped == 0 && polys[0].VertexCount == 4 && polys[1].VertexCount == 2);
            var r = PointCodeCommands.RunCodePoly(All(), polys, new CodePolyOptions { Tolerance = 0.1 });
            Check("Sustituir 0,1: 2 códigos asignados (110 y 111, como el programa de referencia)", r.Modified.Count == 2 && r.Modified.All(p => p.Name == "110" || p.Name == "111"), string.Join(" ", r.Info));
            ApplyResult(r);
            var m = ByName();
            Check("110 y 111 con PR_VERTICES; 109 sigue LBD; 112 sin código", m["110"].Code == "PR_VERTICES" && m["111"].Code == "PR_VERTICES" && m["109"].Code == "LBD" && m["112"].Code == "",
                m["110"].Code + " | " + m["111"].Code + " | " + m["109"].Code + " | «" + m["112"].Code + "»");
            Check("El nivel no cambia", m["110"].Level == 2 && m["111"].Level == 2);
            r = PointCodeCommands.RunCodePoly(All(), polys, new CodePolyOptions { Tolerance = 0.5, Mode = AsignacionCodigo.Anadir });
            Check("Añadir 0,5: solo el 109 (sin repetir en 110 y 111)", r.Modified.Count == 1 && r.Modified[0].Name == "109", string.Join(" ", r.Info));
            ApplyResult(r);
            Check("109 = «LBD, PR_VERTICES» como el programa de referencia", ByName()["109"].Code == "LBD, PR_VERTICES", ByName()["109"].Code);
        }

        void KeepData()
        {
            var id = (ObjectId)ByName()["110"].Tag;
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                var links = PointModifyService.Links(e);
                var u = PointModifyService.ReadUncertainty(e);
                Check("Tras clasificar y asignar códigos, el 110 conserva el hipervínculo", links.Count == 1, string.Join(" | ", links));
                Check("y las incertidumbres", u != null && Math.Abs(u.Z - 0.03) < 1e-9, u == null ? "sin" : u.ToString());
                tr.Commit();
            }
        }

        // ------------------------------------------------------------------ códigos diferentes y BDC

        void Distinct()
        {
            var list = PointCodeCommands.RunDistinct(All(), _bdc);
            var pv = list.FirstOrDefault(d => d.Code == "PR_VERTICES");
            Check("PR_VERTICES aparece 3 veces y no está en la BDC", pv != null && pv.Count == 3 && !pv.InBdc, pv == null ? "no está" : pv.Count + " " + pv.InBdc);
            var bt = list.FirstOrDefault(d => d.Code == "BT");
            Check("BT está en la BDC", bt != null && bt.InBdc, bt == null ? "no está" : bt.Count.ToString(Inv));
            Check("Ordenado alfabéticamente", list.Select(d => d.Code).SequenceEqual(list.Select(d => d.Code).OrderBy(c => c, StringComparer.Ordinal)));

            // P-2: la BDC en uso es la de el programa de referencia → copia propia + nuevos (en la carpeta de salida; sin tocar la configuración)
            string refData = Path.Combine(_src, "REF_es_copia.BDC"), own = Path.Combine(_out, "pr055_bdc_propia.BDC");
            byte[] refBefore = File.ReadAllBytes(refData);
            if (File.Exists(own)) File.Delete(own);
            string path = refData, configured = null;
            var missing = list.Where(d => !d.InBdc).ToList();
            var table = PointCodeCommands.AddCodes(ref path, BdcSource.RefInstall, missing, p => own, dest => configured = dest);
            Check("BDC propia creada con los 19 de el programa de referencia y los que faltaban", table != null && File.Exists(own) && table.Count == 19 + missing.Count, (table == null ? "nada" : table.Count.ToString(Inv)) + " filas; " + missing.Count + " nuevos");
            Check("La de el programa de referencia no se toca", File.ReadAllBytes(refData).SequenceEqual(refBefore));
            Check("Se dejaría configurada la propia", configured == own && path == own);
            DistinctCodes.Refresh(list, table);
            Check("Tras añadir, todos están en la BDC", list.All(d => d.InBdc));
            var again = PointCodeCommands.AddCodes(ref path, BdcSource.Configured, missing, p => null, null);
            Check("Añadir otra vez no repite", again != null && again.Count == table.Count);
            bool refused = false;
            try { string prot = @"C:\Program Files (x86)\el editor del programa de referencia\REF25\Config\es\Puntos\REF.BDC"; PointCodeCommands.AddCodes(ref prot, BdcSource.Configured, missing, p => p, null); }
            catch (InvalidOperationException) { refused = true; }
            Check("Nunca escribe en la carpeta de la instalación", refused);
        }

        // ------------------------------------------------------------------ rotular

        void Rotulate()
        {
            int n = PointCodeCommands.RunRotulate(_db, All(), new RotulateOptions { Tables = 2, NativeTable = false, Code = false }, new Point3d(700, 330, 0));
            int texts = Count("TEXT", "TOPO-ROTULOS"), lines = Count("LINE", "TOPO-ROTULOS");
            Check("Sin tabla del CAD: 2 tablas de textos y líneas en TOPO-ROTULOS", n == 2 && texts == 2 + 2 * 4 + 101 * 4 && lines > 0, n + " tablas, " + texts + " textos, " + lines + " líneas");
            n = PointCodeCommands.RunRotulate(_db, All(), new RotulateOptions { Tables = 1 }, new Point3d(350, 330, 0));
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                Table t = null;
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) if (tr.GetObject(id, OpenMode.ForRead) is Table tb && tb.Layer == "TOPO-ROTULOS") t = tb;
                if (t == null) Check("Con tabla del CAD (o su respaldo)", Count("TEXT", "TOPO-ROTULOS") > texts, "sin tabla nativa");
                else
                {
                    Check("Tabla del CAD de 103 × 5 con título y cabecera de el programa de referencia", t.Rows.Count == 103 && t.Columns.Count == 5 && t.GetTextString(0, 0, 0) == "LISTADO DE PUNTOS" && t.GetTextString(1, 4, 0) == "Código",
                        t.Rows.Count + " × " + t.Columns.Count + " «" + t.GetTextString(0, 0, 0) + "» «" + t.GetTextString(1, 4, 0) + "»");
                    Check("Primera fila: el punto 2 con 3 decimales", t.GetTextString(2, 0, 0) == "2" && t.GetTextString(2, 1, 0) == "257.836", t.GetTextString(2, 0, 0) + " " + t.GetTextString(2, 1, 0));
                }
                tr.Commit();
            }
        }

        // ------------------------------------------------------------------ comparación

        void Compare()
        {
            var errors = new List<string>();
            var r = PointCodeCommands.RunCompare(Path.Combine(_src, "Demo1.pun"), Path.Combine(_src, "Demo1_mod.pun"), new CompareFilesOptions(), errors);
            Check("Ficheros leídos sin errores", errors.Count == 0, string.Join("; ", errors.Take(3)));
            Check("100 emparejados, 1 solo en el primero, 1 solo en el segundo", r.Matched == 100 && r.OnlyFirst == 1 && r.OnlySecond == 1, r.Summary);
            var p5 = r.Rows.First(x => x.Name1 == "5");
            Check("5: dX 0,100 y azimut 100 g (como el programa de referencia)", Math.Abs(p5.DX - 0.1) < 1e-6 && Math.Abs(p5.Azimuth - 100) < 1e-6);
            var t = PointFileCompare.ToListing(r, 3);
            Check("Listado de 9 columnas con los números rellenos", t.Columns.Count == 9 && t.Rows.Take(100).All(x => (string)x[0] != ""));
        }

        // ------------------------------------------------------------------ nube

        void Cloud()
        {
            string laz = Path.Combine(_src, "PNOA_2014_AND-NE_414-4082_ORT-CLA-COL.laz");
            // Los formatos dependen del CAD (PointCloudHost): BricsCAD admite LAZ y E57; AutoCAD, solo las nubes de ReCap
            string err = PointCodeCommands.CheckCloud(laz), filter = PointCodeCommands.CloudFilter();
            if (PointCloudHost.Extensions.Contains("laz"))
                Check("El .laz de Ejemplo07 vale en " + PointCloudHost.CadName, err == null, err ?? "sí");
            else
                Check("El .laz de Ejemplo07 no vale en " + PointCloudHost.CadName + " y se avisa", err == PointCloudHost.Unsupported, err ?? "sin aviso");
            Check("Filtro del selector con los formatos de " + PointCloudHost.CadName, PointCloudHost.Extensions.Length > 0 && PointCloudHost.Extensions.All(e => filter.Contains("*." + e)), filter);
            Check("Un fichero que no existe da aviso", PointCodeCommands.CheckCloud(Path.Combine(_src, "no_existe.laz")) != null);
            Check("Orden del CAD", PointCloudHost.Command(laz).StartsWith("_.-POINTCLOUDATTACH \"", StringComparison.Ordinal), PointCloudHost.Command(laz).Trim());
        }

        // ------------------------------------------------------------------ interfaz

        void Interface()
        {
            foreach (var set in new[]
            {
                Tuple.Create("previa_clasificar", (object)new ClassifyOptions()),
                Tuple.Create("previa_clasificar_nivel1", (object)new ClassifyOptions { Unmatched = NivelSinCodigo.Nivel1 }),
                Tuple.Create("previa_codpol", (object)new CodePolyOptions()),
                Tuple.Create("previa_codpol_anadir", (object)new CodePolyOptions { Mode = AsignacionCodigo.Anadir, Tolerance = 0.5 }),
                Tuple.Create("previa_rotular", (object)new RotulateOptions { RowCount = 101, Tables = 2 }),
                Tuple.Create("previa_comparar", (object)new CompareFilesOptions())
            })
                Section("vista " + set.Item1, () =>
                {
                    var draw = Previews.For(set.Item2.GetType());
                    Check("Hay vista previa para " + set.Item2.GetType().Name, draw != null);
                    if (draw == null) return;
                    using (var bmp = new Bitmap(314, 455))
                    {
                        using (var g = Graphics.FromImage(bmp)) draw(g, new Rectangle(0, 0, 314, 455), set.Item2);
                        bmp.Save(Path.Combine(_out, "pr055_" + set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        int colours = Colours(bmp);
                        Check("Vista previa " + set.Item1 + " dibujada", colours >= 8, colours + " colores");
                    }
                });
            foreach (var dlg in new[]
            {
                Tuple.Create("rotular", "Tabla de puntos", (object)new RotulateOptions { RowCount = 101, Tables = 2, Lines = 51 }),
                Tuple.Create("codpol", "Asignar códigos a partir de polilíneas", (object)new CodePolyOptions()),
                Tuple.Create("clasificar", "Clasificar puntos por niveles", (object)new ClassifyOptions())
            })
                Section("cuadro " + dlg.Item1, () =>
                {
                    using (var f = new OptionsForm(dlg.Item2, dlg.Item3, "Prueba de la spec 055."))
                    {
                        f.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
                        f.Location = new System.Drawing.Point(-4000, -4000);
                        f.ShowInTaskbar = false;
                        f.Show();
                        System.Windows.Forms.Application.DoEvents();
                        using (var bmp = new Bitmap(f.Width, f.Height))
                        {
                            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                            bmp.Save(Path.Combine(_out, "pr055_dlg_" + dlg.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                            Check("Cuadro " + dlg.Item1 + " pintado", Colours(bmp) >= 12, f.Width + " × " + f.Height + ", " + Colours(bmp) + " colores");
                        }
                        f.Close();
                    }
                });
            Section("copia del cuadro de rotular", () =>
            {
                var c = AppSettings.Clone(new RotulateOptions { RowCount = 101, Tables = 2 });
                Check("La copia del cuadro conserva 101 puntos y 51 líneas (pasada en pantalla: salían 0)", c.RowCount == 101 && c.Lines == 51 && c.Tables == 2, c.RowCount + " / " + c.Lines + " / " + c.Tables);
            });
            Section("ventana de códigos diferentes", () =>
            {
                using (var bmp = CodesForm.Snapshot(PointCodeCommands.RunDistinct(All(), _bdc), "REF_es_copia.BDC"))
                {
                    bmp.Save(Path.Combine(_out, "pr055_dlg_codigos.png"), System.Drawing.Imaging.ImageFormat.Png);
                    Check("Ventana de códigos pintada", Colours(bmp) >= 8, Colours(bmp) + " colores");
                }
            });
            var cmds = new[] { "ITPUNCLASIFICAR", "ITPUNCODPOL", "ITPUNCODDIF", "ITPUNROTULAR", "ITPUNCOMPARAR", "ITPUNNUBE" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = BarMenu.Tree(CommandTable.Panels).All().Where(n => n.Path.Contains("Puntos")).Select(n => n.Cmd).ToList();
            foreach (string cmd in cmds) Check(cmd + " en ITAYUDA, en la cinta y en el menú", help.Contains(cmd) && ribbon.Contains(cmd) && menu.Contains(cmd));
            var missing = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", missing != null && missing.Count == 0, missing == null ? "sin fuente" : (missing.Count == 0 ? "todos" : string.Join(", ", missing)));
        }
    }
}
