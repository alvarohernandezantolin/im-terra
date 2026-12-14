using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.PointCreateProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 053 (<c>ITPRUEBA053</c>): con los ficheros de <c>ITCP_PRUEBAS25\puntos_053</c> (Ejemplo09) ejerce las cinco órdenes
    /// de Crear Puntos sin cuadros ni clics y comprueba los puntos, capas, polilíneas y textos creados, que no cambia la capa actual, las vistas
    /// previas y los cuadros. Borra el dibujo abierto: se lanza en uno de pruebas. El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>pr053_probe.txt</c>).
    /// </summary>
    public class PointCreateProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out;
        Database _db;
        Tin _tin;
        PlanAxis _axis;
        TraDocument _tra;
        LonDocument _lon;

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

        [CommandMethod("ITCP", "ITPRUEBA053", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "puntos_053");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr053_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;

            if (ProbeData.Omit("ITPRUEBA053", Line, _src, "Solera.SUP", "Solera.EJE", "Solera.TRA", "Solera.LON")) return;
            Section("datos", Setup);
            if (_tin != null && _axis != null)
            {
                Section("vértices de superficie", VerSup);
                Section("eje y transversales", EjeTra);
                Section("eje y longitudinal", EjeLon);
                Section("atributos a texto", AttrText);
                Section("entrada de puntos", Entry);
                Section("cuadros, vistas previas y menú", Interface);
            }
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA053: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        // ------------------------------------------------------------------ utilidades

        void Clear()
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) tr.GetObject(id, OpenMode.ForWrite).Erase();
                tr.Commit();
            }
        }

        sealed class Counts
        {
            public int Points, Profiles, Contours, ContourVertices, SimplePoints, Texts;
            public List<string> Names = new List<string>();
            public Dictionary<string, int> TextsByLayer = new Dictionary<string, int>();
            public HashSet<string> PointLayers = new HashSet<string>();
        }

        Counts Count()
        {
            var c = new Counts();
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db, OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null) continue;
                    var br = e as BlockReference;
                    if (br != null && PointService.IsPoint(tr, br)) { c.Points++; c.Names.Add(PointService.Read(tr, br).Name); c.PointLayers.Add(br.Layer); continue; }
                    var p3 = e as Polyline3d;
                    if (p3 != null && e.Layer == PointCreateService.ProfileLayer) c.Profiles++;
                    if (p3 != null && e.Layer == PointCreateService.ContourLayer) { c.Contours++; c.ContourVertices = p3.Cast<ObjectId>().Count(); if (!p3.Closed) c.ContourVertices = -1; }
                    if (e is DBPoint) c.SimplePoints++;
                    if (e is DBText) { c.Texts++; int n; c.TextsByLayer.TryGetValue(e.Layer, out n); c.TextsByLayer[e.Layer] = n + 1; }
                }
                tr.Commit();
            }
            return c;
        }

        string CurrentLayer()
        {
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var name = ((LayerTableRecord)tr.GetObject(_db.Clayer, OpenMode.ForRead)).Name;
                tr.Commit();
                return name;
            }
        }

        int LayerColor(string name)
        {
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var lt = (LayerTable)tr.GetObject(_db.LayerTableId, OpenMode.ForRead);
                int c = -1;
                if (lt.Has(name)) c = ((LayerTableRecord)tr.GetObject(lt[name], OpenMode.ForRead)).Color.ColorIndex;
                tr.Commit();
                return c;
            }
        }

        // ------------------------------------------------------------------ datos

        void Setup()
        {
            string sup = Path.Combine(_src, "Solera.SUP");
            _tin = File.Exists(sup) ? SupFile.Read(sup) : null;
            Check("Solera.SUP de los datos de el programa de referencia", _tin != null && _tin.VertexCount == 1321, _tin == null ? sup + " no existe" : _tin.VertexCount + " vértices");
            string eje = Path.Combine(_src, "Solera.EJE");
            _axis = File.Exists(eje) ? CrossCommands.LoadAxisFile(eje) : null;
            Check("Solera.EJE", _axis != null && Math.Abs(_axis.EndPk - 358.3316) < 0.001, _axis == null ? "no existe" : _axis.EndPk.ToString("0.0000", Inv));
            _tra = TraFile.Read(Path.Combine(_src, "Solera.TRA"));
            _lon = LonFile.Read(Path.Combine(_src, "Solera.LON"));
            Check("Solera.TRA y Solera.LON", _tra.Profiles.Count == 86 && _lon.Points.Count == 92, _tra.Profiles.Count + " perfiles, " + _lon.Points.Count + " vértices");
            Clear();
        }

        // ------------------------------------------------------------------ superficie

        void VerSup()
        {
            string layer0 = CurrentLayer();
            ConvertResult res;
            string text = PointCreateCommands.RunVerSup(_db, _tin, out res);
            var c = Count();
            Check("1321 puntos, uno por vértice (como el programa de referencia)", c.Points == 1321, c.Points + " · " + text);
            Check("Nombres 1…1321", c.Names.Contains("1") && c.Names.Contains("1321") && c.Names.Distinct().Count() == 1321);
            Check("En la capa de puntos de la configuración", c.PointLayers.Count == 1 && c.PointLayers.Contains(CadUtil.CleanSymbolName(AppSettings.Current.Points.Layer)), string.Join(",", c.PointLayers));
            Check("No cambia la capa actual", CurrentLayer() == layer0, layer0 + " → " + CurrentLayer());
            text = PointCreateCommands.RunVerSup(_db, _tin, out res);
            Check("Repetida: 0 creados (no duplica)", Count().Points == 1321 && res.Duplicates == 1321, text);
            Clear();
        }

        // ------------------------------------------------------------------ transversales

        void EjeTra()
        {
            ConvertResult res;
            string text = PointCreateCommands.RunEjeTra(_db, _axis, _tra, new CrossPointsSettings { AssignCodes = true, DrawProfiles = true, DrawContour = true }, out res);
            var c = Count();
            Check("1765 puntos (el programa de referencia: D-2 deja el 83, a 1,02 mm del 82)", c.Points == 1765, c.Points + " · " + text);
            Check("86 perfiles en planta en PERTRAN-TRANS", c.Profiles == 86, c.Profiles.ToString());
            Check("Un contorno cerrado de 205 vértices en ROT-CONTORNO (el programa de referencia repite el primero: 206)", c.Contours == 1 && c.ContourVertices == 205, c.Contours + " · " + c.ContourVertices);
            Check("Capas PERTRAN-TRANS y ROT-CONTORNO en blanco (7)", LayerColor("PERTRAN-TRANS") == 7 && LayerColor("ROT-CONTORNO") == 7);
            Check("Resumen en la línea de comandos", text.Contains("puntos creados") && text.Contains("perfiles") && text.Contains("contorno") && text.Contains("coinciden"), text);
            Clear();
            text = PointCreateCommands.RunEjeTra(_db, _axis, _tra, new CrossPointsSettings { PkStart = 100, PkEnd = 200, Level = NivelPunto.Rotura }, out res);
            c = Count();
            Check("PK 100-200, nivel 2: 487 puntos y nada más", c.Points == 487 && c.Profiles == 0 && c.Contours == 0, c.Points + " · " + text);
            int lv;
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var first = CadUtil.ModelSpace(tr, _db, OpenMode.ForRead).Cast<ObjectId>().Select(id => tr.GetObject(id, OpenMode.ForRead) as BlockReference).First(b => b != null);
                lv = PointService.ReadLevel(first);
                var rec = PointService.Read(tr, first);
                Check("Código «P.K.:…» sin «Asignar códigos»", rec.Code.StartsWith("P.K.:", StringComparison.Ordinal), rec.Code);
                tr.Commit();
            }
            Check("Nivel 2 guardado en el punto", lv == 2, lv.ToString());
            Clear();
        }

        // ------------------------------------------------------------------ longitudinal

        void EjeLon()
        {
            ConvertResult res;
            string text = PointCreateCommands.RunEjeLon(_db, _axis, _lon, new ProfilePointsSettings(), out res);
            var c = Count();
            Check("92 puntos sobre el eje (el programa de referencia: D-3 acepta el de PK 358,332, 0,4 mm tras el final)", c.Points == 92, c.Points + " · " + text);
        }

        // ------------------------------------------------------------------ atributos a texto (sobre los 92 del longitudinal)

        void AttrText()
        {
            List<ObjectId> ids;
            int visible = 0;
            var attrPos = new List<double[]>();
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                ids = PointService.AllPointIds(tr, _db);
                var br = (BlockReference)tr.GetObject(ids[0], OpenMode.ForRead);
                foreach (ObjectId aid in br.AttributeCollection)
                {
                    var at = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead);
                    if (AttributeText.MakesText(at.TextString, at.Invisible)) { visible++; attrPos.Add(new[] { at.Position.X, at.Position.Y, at.Height }); }
                }
                tr.Commit();
            }
            string layer0 = CurrentLayer();
            PointCreateReport rep;
            string text = PointCreateCommands.RunAttrText(_db, ids, new AttrTextSettings(), out rep);
            var c = Count();
            Check("Un punto simple por punto y un texto por atributo visible", c.SimplePoints == 92 && c.Texts == rep.Texts && rep.Texts >= 92 && c.Points == 92, c.SimplePoints + " puntos, " + c.Texts + " textos (" + visible + " visibles en el primero) · " + text);
            Check("Textos en PUNTOS-N_1 / -Z_1 / -CODIGOS_1", c.TextsByLayer.Keys.All(k => k == "PUNTOS-N_1" || k == "PUNTOS-Z_1" || k == "PUNTOS-CODIGOS_1"), string.Join(", ", c.TextsByLayer.Select(k => k.Key + " " + k.Value)));
            Check("Capas con los colores de el programa de referencia (2, 7, 1, 3)", LayerColor("PUNTOS_1") == 2 && (LayerColor("PUNTOS-N_1") == 7 || LayerColor("PUNTOS-N_1") == -1) && (LayerColor("PUNTOS-Z_1") == 1 || LayerColor("PUNTOS-Z_1") == -1) && (LayerColor("PUNTOS-CODIGOS_1") == 3 || LayerColor("PUNTOS-CODIGOS_1") == -1),
                LayerColor("PUNTOS_1") + "," + LayerColor("PUNTOS-N_1") + "," + LayerColor("PUNTOS-Z_1") + "," + LayerColor("PUNTOS-CODIGOS_1"));
            Check("No cambia la capa actual", CurrentLayer() == layer0);
            // el texto queda donde estaba el atributo (posición y altura)
            bool same = true;
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var texts = CadUtil.ModelSpace(tr, _db, OpenMode.ForRead).Cast<ObjectId>().Select(id => tr.GetObject(id, OpenMode.ForRead) as DBText).Where(t => t != null).ToList();
                foreach (var a in attrPos)
                    if (!texts.Any(t => Math.Abs(t.Position.X - a[0]) < 1e-6 && Math.Abs(t.Position.Y - a[1]) < 1e-6 && Math.Abs(t.Height - a[2]) < 1e-9)) same = false;
                tr.Commit();
            }
            Check("Cada texto en la posición y con la altura de su atributo", same && attrPos.Count > 0, attrPos.Count + " atributos del primer punto");
            // con «Borrar puntos»
            Clear();
            PointCreateCommands.RunEjeLon(_db, _axis, _lon, new ProfilePointsSettings(), out var res2);
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction()) { ids = PointService.AllPointIds(tr, _db); tr.Commit(); }
            text = PointCreateCommands.RunAttrText(_db, ids, new AttrTextSettings { ErasePoints = true }, out rep);
            c = Count();
            Check("Con «Borrar puntos» los puntos desaparecen y quedan los textos", c.Points == 0 && c.SimplePoints == 92 && rep.Erased == 92 && c.Texts == rep.Texts, c.Points + " puntos, " + c.SimplePoints + " simples · " + text);
            Clear();
        }

        // ------------------------------------------------------------------ entrada

        void Entry()
        {
            var t = new PointEntryTable(new string[0]);
            string err;
            t.Add("1", "0", "468500", "4169400", "1235", "Insertado", out err);
            t.Add("1", "0", "468510", "4169410", "1236", "Insertado", out err);
            t.Add("2", "0", "468500", "4169400", "1240", "Insertado", out err);
            t.Add("3", "3", "468520", "4169420", "1237", "ARBOL", out err);
            PointCreateReport rep;
            string text = PointCreateCommands.RunEntry(_db, t, out rep);
            var c = Count();
            Check("Los 4 puntos de el programa de referencia (v6_intro), repetidos incluidos", c.Points == 4 && c.Names.Count(n => n == "1") == 2, c.Points + " · " + text);
            Check("Avisa de nombres y coordenadas repetidos al aceptar", text.Contains("Nombres repetidos") && text.Contains("mismas coordenadas"), text);
            using (var f = new PointEntryForm(t, new List<EditPoint>()))
            using (var bmp = f.Snapshot())
            {
                bmp.Save(Path.Combine(_out, "pr053_dlg_entrada.png"), System.Drawing.Imaging.ImageFormat.Png);
                int colours = Colours(bmp);
                Check("Cuadro de la entrada pintado, con la tabla de 4 filas (pr053_dlg_entrada.png)", colours >= 12 && f.RowCount == 4, colours + " colores, " + f.RowCount + " filas");
            }
            Clear();
        }

        /// <summary>Colores distintos en una muestra de la imagen: una imagen lisa (cuadro sin pintar) da 1 o 2.</summary>
        static int Colours(Bitmap bmp)
        {
            var seen = new HashSet<int>();
            for (int y = 0; y < bmp.Height; y += 3)
                for (int x = 0; x < bmp.Width; x += 3)
                    seen.Add(bmp.GetPixel(x, y).ToArgb());
            return seen.Count;
        }

        // ------------------------------------------------------------------ interfaz

        void Interface()
        {
            foreach (var set in new[]
            {
                Tuple.Create("previa_ejetra", (object)new CrossPointsSettings { DrawProfiles = true, DrawContour = true }),
                Tuple.Create("previa_ejetra_rango", (object)new CrossPointsSettings { PkStart = 10, PkEnd = 40, AssignCodes = true }),
                Tuple.Create("previa_ejelon", (object)new ProfilePointsSettings()),
                Tuple.Create("previa_atrtxt", (object)new AttrTextSettings { ErasePoints = true })
            })
                Section("vista " + set.Item1, () =>
                {
                    var draw = Previews.For(set.Item2.GetType());
                    using (var bmp = new Bitmap(314, 455))
                    {
                        using (var g = Graphics.FromImage(bmp)) draw(g, new Rectangle(0, 0, 314, 455), set.Item2);
                        bmp.Save(Path.Combine(_out, "pr053_" + set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                        int colours = Colours(bmp);
                        Check("Vista previa " + set.Item1 + " dibujada", colours >= 8, colours + " colores");
                    }
                });
            Section("cuadro dlg_ejetra", () =>
            {
                using (var f = new OptionsForm("Convertir eje y perfiles transversales a puntos", new CrossPointsSettings(), "Crea un punto por vértice de cada perfil del .TRA."))
                {
                    f.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
                    f.Location = new System.Drawing.Point(-4000, -4000);
                    f.ShowInTaskbar = false;
                    f.Show();
                    System.Windows.Forms.Application.DoEvents();
                    using (var bmp = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(Path.Combine(_out, "pr053_dlg_ejetra.png"), System.Drawing.Imaging.ImageFormat.Png);
                        Check("Cuadro dlg_ejetra pintado", Colours(bmp) >= 12, f.Width + " × " + f.Height + ", " + Colours(bmp) + " colores");
                    }
                    f.Close();
                }
            });
            var cfg = AppSettings.Clone(new CrossPointsSettings { PkStart = 5, PkEnd = 9, Level = NivelPunto.Replanteo, AssignCodes = true, DrawProfiles = true, DrawContour = true });
            Check("Las opciones de transversales se copian con todos sus campos", Math.Abs(cfg.PkStart - 5) < 1e-9 && Math.Abs(cfg.PkEnd - 9) < 1e-9 && cfg.Level == NivelPunto.Replanteo && cfg.AssignCodes && cfg.DrawProfiles && cfg.DrawContour);
            var cmds = new[] { "ITPUNVERSUP", "ITPUNEJETRA", "ITPUNEJELON", "ITPUNATRTXT", "ITPUNENTRADA" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = IMTerra.Core.BarMenu.Tree(CommandTable.Panels).All().Where(n => n.Path.Contains("Puntos")).Select(n => n.Cmd).ToList();
            foreach (string cmd in cmds) Check(cmd + " en ITAYUDA, en la cinta y en el menú", help.Contains(cmd) && ribbon.Contains(cmd) && menu.Contains(cmd));
            var missing = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", missing != null && missing.Count == 0, missing == null ? "sin fuente" : (missing.Count == 0 ? "todos" : string.Join(", ", missing)));
        }
    }
}
