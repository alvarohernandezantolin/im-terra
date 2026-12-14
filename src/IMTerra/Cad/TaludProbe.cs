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

[assembly: CommandClass(typeof(IMTerra.Cad.TaludProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 052 (<c>ITPRUEBA052</c>): con <c>Terreno.SUP</c> de <c>ITCP_PRUEBAS25\talud_052</c> como superficie actual ejerce
    /// <c>ITROTTALUD</c> sin cuadros ni clics (cerrada fuera y dentro, abierta a un lado y a los dos, solo ascendente, 3D con cota variable y esquinas
    /// redondeadas), comprueba las entidades, capas y colores creados, que la superficie y la capa actual no cambian, las vistas previas y el cuadro.
    /// Borra el dibujo abierto: se lanza en uno de pruebas. El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>pr052_probe.txt</c>).
    /// </summary>
    public class TaludProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        StringBuilder _sb;
        int _bad;
        string _report, _src, _out;
        Database _db;
        Tin _tin;
        int _triangles;

        void Line(string text)
        {
            _sb.AppendLine(text);
            if (_report != null) File.AppendAllText(_report, text + Environment.NewLine, new UTF8Encoding(false));
        }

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

        [CommandMethod("ITCP", "ITPRUEBA052", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "talud_052");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _sb = new StringBuilder();
            _report = Path.Combine(_out, "pr052_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;

            if (ProbeData.Omit("ITPRUEBA052", Line, _src, "Terreno.SUP")) return;
            Section("datos", Setup);
            if (_tin != null)
            {
                Section("cerrada hacia fuera y hacia dentro", Closed);
                Section("abierta: un lado, solo ascendente y ambos lados", Open);
                Section("3D con cota variable y esquinas redondeadas", Round3D);
                Section("errores y opciones", Errors);
                Section("cuadro, vistas previas y menú", Interface);
            }
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA052: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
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

        static XYZ[] Closed052(double z)
        {
            return new[]
            {
                new XYZ(376182.886901923, 4085647.550867, z), new XYZ(376193.286260402, 4085511.75062504, z),
                new XYZ(376370.075343356, 4085520.06492584, z), new XYZ(376365.222306914, 4085653.0937342, z)
            };
        }

        static XYZ[] Open052(double z)
        {
            return new[] { new XYZ(376200, 4085540, z), new XYZ(376200, 4085600, z), new XYZ(376260, 4085640, z) };
        }

        /// <summary>Dibuja la polilínea de prueba (2D con cota 0, o 3D si las cotas no son todas iguales) y devuelve su vértices tal como los lee el comando.</summary>
        List<XYZ> Draw(XYZ[] pts, bool closed, bool poly3d = false)
        {
            ObjectId id;
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                var ms = CadUtil.ModelSpace(tr, _db);
                CadUtil.EnsureLayer(tr, _db, "EXP", 7);
                Curve c;
                if (poly3d)
                {
                    var col = new Point3dCollection();
                    foreach (var p in pts) col.Add(new Point3d(p.X, p.Y, p.Z));
                    c = new Polyline3d(Poly3dType.SimplePoly, col, closed) { Layer = "EXP" };
                }
                else
                {
                    var pl = new Polyline { Layer = "EXP", Closed = closed };
                    for (int i = 0; i < pts.Length; i++) pl.AddVertexAt(i, new Point2d(pts[i].X, pts[i].Y), 0, 0, 0);
                    c = pl;
                }
                ms.AppendEntity(c); tr.AddNewlyCreatedDBObject(c, true);
                id = c.ObjectId;
                tr.Commit();
            }
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                bool cl;
                var v = TaludService.ReadVertices(tr, id, out cl);
                tr.Commit();
                return v;
            }
        }

        sealed class Counts
        {
            public int Contact, Lines, CombsCut, CombsFill;
            public List<List<XYZ>> Chains = new List<List<XYZ>>();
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
                    if (e.Layer == TaludService.ContactLayer && e is Polyline3d)
                    {
                        c.Contact++;
                        var l = new List<XYZ>();
                        foreach (ObjectId vid in (Polyline3d)e) { var v = (PolylineVertex3d)tr.GetObject(vid, OpenMode.ForRead); l.Add(new XYZ(v.Position.X, v.Position.Y, v.Position.Z)); }
                        c.Chains.Add(l);
                    }
                    else if (e.Layer == TaludService.LinesLayer && e is Polyline3d) c.Lines++;
                    else if (e.Layer == "SUP-TALUD-PEINES" && e is Line) { if (e.ColorIndex == 1) c.CombsCut++; else if (e.ColorIndex == 4) c.CombsFill++; }
                }
                tr.Commit();
            }
            return c;
        }

        TaludSettings Opts(Action<TaludSettings> set = null)
        {
            var o = new TaludSettings { OwnCota = false, Cota = 579.428, DrawLines = true, DrawCombs = true };
            if (set != null) set(o);
            return o;
        }

        // ------------------------------------------------------------------ datos

        void Setup()
        {
            string sup = Path.Combine(_src, "Terreno.SUP");
            _tin = File.Exists(sup) ? SupFile.Read(sup) : null;
            _triangles = _tin != null ? _tin.TriangleCount : 0;
            Check("Terreno.SUP de los datos de el programa de referencia", _tin != null && _tin.TriangleCount > 1000, _tin == null ? sup + " no existe" : _tin.TriangleCount + " triángulos");
            if (_tin == null) return;
            Clear();
            using (var tr = _db.TransactionManager.StartTransaction()) { SurfaceManager.Set(tr, _db, _tin); tr.Commit(); }
            Check("Terreno.SUP es la superficie actual", SurfaceManager.Get(_db) != null);
        }

        // ------------------------------------------------------------------ cerrada

        void Closed()
        {
            string layer0 = CurrentLayer();
            Clear();
            var v = Draw(Closed052(0), true);
            Check("La polilínea cerrada se lee con 4 vértices", v.Count == 4, v.Count.ToString());
            SlopeContactResult res;
            string text = TaludCommands.Run(_db, Opts(), v, true, ContactSide.Outside, out res);
            var c = Count();
            // los mismos números que CoreTests con los volcados de el programa de referencia (t1)
            Check("Hacia fuera: un anillo de contacto continuo de 81 vértices (el programa de referencia: 83 en dos polilíneas con 2 puntos comunes)", c.Contact == 1 && c.Chains[0].Count == 81, c.Contact + " polilíneas, " + string.Join("+", c.Chains.Select(x => x.Count)));
            Check("79 líneas de rotura en SUP-TALUDES, como el programa de referencia", c.Lines == 79, c.Lines.ToString());
            Check("Peines rojos y cian como el programa de referencia (299 y 331, ±3 %)", Math.Abs(c.CombsCut - 299) <= 9 && Math.Abs(c.CombsFill - 331) <= 10, c.CombsCut + " rojos y " + c.CombsFill + " cian");
            Check("Resumen en la línea de comandos", text.Contains("polilínea de contacto") && text.Contains("líneas de rotura") && text.Contains("peines"), text);
            Check("No cambia la capa actual", CurrentLayer() == layer0, layer0 + " → " + CurrentLayer());
            Check("Capas con los colores de el programa de referencia", LayerColor("SUP-CONTACTOS") == 6 && LayerColor("SUP-TALUDES") == 5 && LayerColor("SUP-TALUD-PEINES") == 7,
                LayerColor("SUP-CONTACTOS") + "," + LayerColor("SUP-TALUDES") + "," + LayerColor("SUP-TALUD-PEINES"));
            var cur = SurfaceManager.Get(_db) as Tin; double zb, za;
            _tin.TryGetZ(376250, 4085580, out zb);
            Check("La superficie no cambia", cur != null && cur.TriangleCount == _triangles && cur.TryGetZ(376250, 4085580, out za) && Math.Abs(za - zb) < 1e-9, cur == null ? "sin superficie" : cur.TriangleCount + " triángulos");
            // hacia dentro
            Clear();
            v = Draw(Closed052(0), true);
            text = TaludCommands.Run(_db, Opts(), v, true, ContactSide.Inside, out res);
            c = Count();
            Check("Hacia dentro: un anillo de 67 vértices y 63 a 65 líneas de rotura", c.Contact == 1 && c.Chains[0].Count == 67 && c.Lines >= 63 && c.Lines <= 65, c.Contact + " polilíneas, " + string.Join("+", c.Chains.Select(x => x.Count)) + ", " + c.Lines + " líneas");
            // solo ascendente: todos los peines rojos y todos los vértices por encima de la cota
            Clear();
            v = Draw(Closed052(0), true);
            TaludCommands.Run(_db, Opts(o => o.Descending = false), v, true, ContactSide.Outside, out res);
            c = Count();
            Check("Solo ascendente: ningún peine cian y el contacto por encima de la cota", c.CombsFill == 0 && c.CombsCut > 0 && c.Chains.SelectMany(x => x).All(p => p.Z >= 579.428 - 1e-6), c.CombsCut + " rojos, " + c.CombsFill + " cian");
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
                if (!lt.Has(name)) return -1;
                var r = (LayerTableRecord)tr.GetObject(lt[name], OpenMode.ForRead);
                int c = r.Color.ColorIndex;
                tr.Commit();
                return c;
            }
        }

        // ------------------------------------------------------------------ abierta

        void Open()
        {
            Clear();
            var v = Draw(Open052(0), false);
            SlopeContactResult res;
            TaludCommands.Run(_db, Opts(o => o.Cota = 580), v, false, ContactSide.Left, out res);
            var c = Count();
            Check("Un lado, los dos taludes: una cadena continua con la parte ascendente que el programa de referencia no dibuja", c.Contact == 1 && c.Chains[0].Count >= 16, c.Contact + " polilíneas, " + string.Join("+", c.Chains.Select(x => x.Count)));
            Check("Líneas de rotura: las 15 de el programa de referencia (más alguna del abanico)", c.Lines >= 15 && c.Lines <= 19, c.Lines.ToString());
            Check("Peines rojos y cian (el programa de referencia: 68 y 65)", Math.Abs(c.CombsCut - 68) <= 8 && Math.Abs(c.CombsFill - 65) <= 8, c.CombsCut + " y " + c.CombsFill);
            Clear();
            v = Draw(Open052(0), false);
            TaludCommands.Run(_db, Opts(o => { o.Cota = 580; o.Descending = false; }), v, false, ContactSide.Left, out res);
            c = Count();
            Check("Solo ascendente: 7 vértices y 6 a 8 líneas (el programa de referencia: 7 y 6)", c.Contact == 1 && c.Chains[0].Count == 7 && c.Lines >= 6 && c.Lines <= 8, c.Contact + ": " + string.Join("+", c.Chains.Select(x => x.Count)) + ", " + c.Lines + " líneas");
            Clear();
            v = Draw(Open052(0), false);
            TaludCommands.Run(_db, Opts(o => o.Cota = 580), v, false, ContactSide.Both, out res);
            c = Count();
            Check("Ambos lados: contacto a los dos lados (el programa de referencia: dos polilíneas; aquí cadenas continuas)", c.Contact >= 1 && c.Chains.Sum(x => x.Count) >= 27, c.Contact + ": " + string.Join("+", c.Chains.Select(x => x.Count)));
            // taludes por tramo: el diagonal a 1,000
            Clear();
            v = Draw(Open052(0), false);
            TaludCommands.Run(_db, Opts(o => { o.Cota = 580; o.PerSegment = "2=1/1.5"; o.Descending = false; }), v, false, ContactSide.Left, out res);
            c = Count();
            var pt = c.Chains.Count == 1 ? c.Chains[0].FirstOrDefault(p => Math.Abs(p.X - 376212.9449) < 0.05 && Math.Abs(p.Y - 4085613.0157) < 0.05) : default(XYZ);
            Check("Taludes por tramo: el punto de el programa de referencia (376212,945; 4085613,016; 583,649) está en el contacto", c.Chains.Count == 1 && Math.Abs(pt.Z - 583.6492) < 0.02, pt.X + "," + pt.Y + "," + pt.Z);
            // un solo trazo: las entidades salen de una transacción (deshacer de una vez se comprueba en pantalla)
        }

        // ------------------------------------------------------------------ 3D, cota variable y redondeo

        void Round3D()
        {
            Clear();
            var p3 = new[] { new XYZ(376200, 4085540, 570), new XYZ(376200, 4085600, 580), new XYZ(376260, 4085640, 590) };
            var v = Draw(p3, false, true);
            Check("La polilínea 3D se lee con sus cotas", v.Count == 3 && Math.Abs(v[0].Z - 570) < 1e-9 && Math.Abs(v[2].Z - 590) < 1e-9, string.Join(",", v.Select(p => p.Z.ToString("0.#", Inv))));
            SlopeContactResult res;
            TaludCommands.Run(_db, new TaludSettings { OwnCota = true, DrawLines = true }, v, false, ContactSide.Left, out res);
            var plain = Count();
            Clear();
            v = Draw(p3, false, true);
            TaludCommands.Run(_db, new TaludSettings { OwnCota = true, DrawLines = true, Round = true }, v, false, ContactSide.Left, out res);
            var round = Count();
            Check("Con cota «Variable» (la de cada vértice) y esquinas redondeadas el contacto gana vértices", round.Chains.Sum(x => x.Count) > plain.Chains.Sum(x => x.Count), plain.Chains.Sum(x => x.Count) + " → " + round.Chains.Sum(x => x.Count));
            Check("Las líneas de rotura parten de cotas distintas", plain.Lines > 0 && round.Lines > plain.Lines, plain.Lines + " → " + round.Lines);
            // cota 1000 solo descendente: el talud no alcanza el terreno
            Clear();
            v = Draw(Open052(0), false);
            string text = TaludCommands.Run(_db, new TaludSettings { OwnCota = false, Cota = 1000, Ascending = false }, v, false, ContactSide.Left, out res);
            var none = Count();
            Check("Si el talud no alcanza el terreno se avisa y no se dibuja nada", none.Contact == 0 && text.Contains("No hay taludes que calcular"), text);
        }

        // ------------------------------------------------------------------ errores y opciones

        void Errors()
        {
            bool failed = false;
            try { TaludCommands.ParseRound("9", 4); } catch (FormatException) { failed = true; }
            Check("Un vértice a redondear que no existe: error claro", failed);
            var r = TaludCommands.ParseRound("1,3", 4);
            Check("Vértices «1,3»: el primero y el tercero", r[0] && !r[1] && r[2] && !r[3]);
            r = TaludCommands.ParseRound("", 3);
            Check("Vacío: todos", r.All(x => x));
            failed = false;
            try { TaludCommands.Options(new TaludSettings { PerSegment = "5=1/1" }, Open052(0), false, ContactSide.Left); } catch (FormatException) { failed = true; }
            Check("Un tramo que no existe: error claro", failed);
            var cfg = AppSettings.Clone(new TaludSettings { OwnCota = false, Cota = 12.5, Ascending = false, PerSegment = "1=1/1", Round = true, RoundVertices = "2", DrawLines = true, DrawCombs = true, ShortCount = 5, Spacing = 2, CombLayer = "PEINES", Draw3D = true });
            Check("Las opciones se copian y se guardan con todos sus campos", !cfg.OwnCota && Math.Abs(cfg.Cota - 12.5) < 1e-9 && !cfg.Ascending && cfg.PerSegment == "1=1/1" && cfg.Round && cfg.RoundVertices == "2" && cfg.DrawLines && cfg.DrawCombs && cfg.ShortCount == 5 && Math.Abs(cfg.Spacing - 2) < 1e-9 && cfg.CombLayer == "PEINES" && cfg.Draw3D);
        }

        // ------------------------------------------------------------------ interfaz

        void Interface()
        {
            foreach (var set in new[]
            {
                Tuple.Create("previa_talud", new TaludSettings()),
                Tuple.Create("previa_talud_todo", new TaludSettings { Round = true, DrawLines = true, DrawCombs = true }),
                Tuple.Create("previa_talud_asc", new TaludSettings { Descending = false, DrawCombs = true })
            })
                Section("vista " + set.Item1, () =>
                {
                    var draw = Previews.For(set.Item2.GetType());
                    using (var bmp = new Bitmap(314, 455))
                    {
                        using (var g = Graphics.FromImage(bmp)) draw(g, new Rectangle(0, 0, 314, 455), set.Item2);
                        bmp.Save(Path.Combine(_out, "pr052_" + set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Check("Vista previa " + set.Item1, true);
                });
            Section("cuadro dlg_talud", () =>
            {
                using (var f = new OptionsForm("Calcular talud", new TaludSettings { DrawLines = true, DrawCombs = true }, "Calcula la polilínea de contacto de los taludes de una polilínea con la superficie actual."))
                {
                    string closed = "";
                    f.FormClosing += (s, e) => closed = e.CloseReason + ", " + f.DialogResult;
                    f.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
                    f.Location = new System.Drawing.Point(-4000, -4000);
                    f.ShowInTaskbar = false;
                    f.Show();
                    System.Windows.Forms.Application.DoEvents();
                    if (f.IsDisposed || closed.Length > 0) { Check("Cuadro dlg_talud", false, "se ha cerrado solo (" + closed + ")"); return; }
                    using (var bmp = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(Path.Combine(_out, "pr052_dlg_talud.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Check("Cuadro dlg_talud", true, f.Width + " × " + f.Height);
                    f.Close();
                }
            });
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = IMTerra.Core.BarMenu.Tree(CommandTable.Panels).All().Where(n => n.Path.Contains("Líneas Rotura")).Select(n => n.Cmd).ToList();
            Check("ITROTTALUD en ITAYUDA, en la cinta y en el menú", help.Contains("ITROTTALUD") && ribbon.Contains("ITROTTALUD") && menu.Contains("ITROTTALUD"));
        }
    }
}
