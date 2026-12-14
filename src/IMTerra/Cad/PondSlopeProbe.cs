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

[assembly: CommandClass(typeof(IMTerra.Cad.PondSlopeProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 047 (<c>ITPRUEBA047</c>): con los datos de <c>ITCP_PRUEBAS25\movtierras_047</c> ejerce las rutinas de
    /// <c>ITTALUDSUP</c> e <c>ITRELLENOCOTA</c> sin cuadros ni clics y compara con las superficies de el programa de referencia. Borra el dibujo abierto: se
    /// lanza en uno de pruebas. El informe va a <c>ITCP_PRUEBA_SALIDA</c> (<c>pr047_probe.txt</c>), con las superficies creadas para abrirlas
    /// en el programa de referencia y las vistas previas.
    /// </summary>
    public class PondSlopeProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        StringBuilder _sb;
        int _bad;
        string _report;

        /// <summary>El informe se guarda línea a línea: si el CAD se cae, queda hasta dónde llegó.</summary>
        void Line(string text)
        {
            _sb.AppendLine(text);
            if (_report != null) File.AppendAllText(_report, text + Environment.NewLine, new UTF8Encoding(false));
        }

        void Check(string name, bool ok, string detail = "")
        {
            Line((ok ? "OK    " : "FALLO ") + name + (string.IsNullOrEmpty(detail) ? "" : " — " + detail));
            if (!ok) _bad++;
        }

        static void EraseAll(Database db)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db))
                {
                    var e = tr.GetObject(id, OpenMode.ForWrite) as Entity;
                    if (e != null && !e.IsErased) e.Erase();
                }
                tr.Commit();
            }
        }

        /// <summary>Las polilíneas 3D de una capa: cuántas y cuántas cerradas.</summary>
        static string Drawn(Database db, string layer)
        {
            int n = 0, closed = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, db, OpenMode.ForRead))
                {
                    var p = tr.GetObject(id, OpenMode.ForRead) as Polyline3d;
                    if (p == null || p.Layer != layer) continue;
                    n++; if (p.Closed) closed++;
                }
                tr.Commit();
            }
            return n + " en " + layer + ", " + closed + " cerrada(s)";
        }

        static void Load(Database db, string path)
        {
            var tin = (Tin)SurfaceIO.Load(path);
            using (var tr = db.TransactionManager.StartTransaction()) { SurfaceManager.Set(tr, db, tin); tr.Commit(); }
        }

        /// <summary>Mayor diferencia de cota entre dos superficies en una cuadrícula de puntos; cuenta los comparados.</summary>
        static double Difference(string a, string b, out int compared)
        {
            var s = (Tin)SurfaceIO.Load(a); var t = (Tin)SurfaceIO.Load(b);
            var box = s.Bounds;
            double max = 0; compared = 0;
            for (int i = 0; i < 100; i++)
                for (int j = 0; j < 100; j++)
                {
                    double x = box.MinX + (i + 0.37) * box.Width / 100, y = box.MinY + (j + 0.61) * box.Height / 100, z1, z2;
                    if (!s.TryGetZ(x, y, out z1) || !t.TryGetZ(x, y, out z2)) continue;
                    compared++;
                    max = Math.Max(max, Math.Abs(z1 - z2));
                }
            return max;
        }

        static string SurfaceError(Action action)
        {
            try { action(); return ""; }
            catch (SurfaceException ex) { return ex.Message; }
            catch (InvalidOperationException ex) { return ex.Message; }
        }

        [CommandMethod("ITCP", "ITPRUEBA047", CommandFlags.Modal)]
        public void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            string oracles = Environment.GetEnvironmentVariable("ITCP_PRUEBAS25");
            string src = string.IsNullOrWhiteSpace(oracles) ? null : Path.Combine(oracles, "movtierras_047");
            _sb = new StringBuilder();
            _bad = 0;
            var db = CadUtil.Doc.Database;
            var previous = db.Clayer;
            _report = null;
            try
            {
                Directory.CreateDirectory(outDir);
                _report = Path.Combine(outDir, "pr047_probe.txt");
                File.WriteAllText(_report, "", new UTF8Encoding(false));
                string[] need = { "terreno.SUP", "limite.SUP", "limite_cruza.SUP", "hoyo.SUP", "hoyo2.SUP", "terreno2.SUP", "terreno3.SUP", "terreno4.SUP" };
                if (src == null || need.Any(f => !File.Exists(Path.Combine(src, f)))) { Line("OMITIDO Faltan los ficheros de ITCP_PRUEBAS25\\movtierras_047."); return; }
                string tmp = Path.Combine(outDir, "trabajo");
                if (Directory.Exists(tmp)) foreach (string old in Directory.GetFiles(tmp, "*_*.SUP")) File.Delete(old);
                Directory.CreateDirectory(tmp);
                foreach (string f in need) File.Copy(Path.Combine(src, f), Path.Combine(tmp, f), true);
                EraseAll(db);

                Line("-- relleno a cota"); Pond(db, tmp, src);
                Line("-- talud entre superficies"); Slope(db, tmp, src);
                Line("-- vistas previas y ayuda"); Interface(outDir);
            }
            catch (System.Exception ex) { _bad++; Line("FALLO excepción: " + ex); }
            finally
            {
                try { db.Clayer = previous; } catch (System.Exception) { }
                Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
                CadUtil.Msg(_sb.ToString());
            }
        }

        void Pond(Database db, string tmp, string src)
        {
            Load(db, Path.Combine(tmp, "hoyo.SUP"));
            var before = File.ReadAllBytes(Path.Combine(tmp, "hoyo.SUP"));
            PondResult r; string file;
            var o = new PondFillCadOptions();
            string msg = PondSlopeCommands.RunPond(o, 1030, 2030, 102, out r, out file);
            Line(msg);
            Check("Área, volumen exacto y orilla", Math.Abs(r.Area - 10400.0 / 9) < 0.01 && Math.Abs(r.Volume - 1051.852) < 0.01 && r.Shore.Count == 18,
                r.Area.ToString("0.000", Inv) + " m2, " + r.Volume.ToString("0.000", Inv) + " m3, " + r.Shore.Count + " vértices, profundidad " + r.MaxDepth.ToString("0.000", Inv));
            int n;
            double d = Difference(file, Path.Combine(src, "hoyo2.SUP"), out n);
            Check("El .SUP escrito coincide con el de el programa de referencia (≤ 1 mm)", Path.GetFileName(file) == "hoyo_REL.SUP" && n > 5000 && d <= 0.001, n + " puntos, diferencia máxima " + d.ToString("0.0000", Inv) + " m");
            Check("Orilla dibujada", Drawn(db, "SUP-EXPLANADA") == (1 + r.Islands.Count) + " en SUP-EXPLANADA, " + (1 + r.Islands.Count) + " cerrada(s)", Drawn(db, "SUP-EXPLANADA"));
            var set = SurfaceSetService.Load(db, new List<string>());
            var ws = set.Find("hoyo_REL");
            Check("Añadida al conjunto como «Proyecto»", ws != null && ws.Function == SurfaceFunction.Project);
            Check("El .SUP de partida no cambia", File.ReadAllBytes(Path.Combine(tmp, "hoyo.SUP")).SequenceEqual(before));
            string high = SurfaceError(() => { PondResult rr; string ff; PondSlopeCommands.RunPond(o, 1030, 2030, 107, out rr, out ff); });
            Check("Con 107 rebosa y dice hasta dónde", high.StartsWith("Explanada errónea") && high.Contains("104.500"), high);
            string low = SurfaceError(() => { PondResult rr; string ff; PondSlopeCommands.RunPond(o, 1030, 2030, 99, out rr, out ff); });
            Check("Con 99 pide una cota mayor", low.StartsWith("La cota debe ser mayor que"), low);
            Check("Los rechazados no crean ficheros", Directory.GetFiles(tmp, "hoyo_REL*.SUP").Length == 1);
        }

        void Slope(Database db, string tmp, string src)
        {
            EraseAll(db);
            Load(db, Path.Combine(tmp, "terreno.SUP"));
            var square = new List<XYZ> { new XYZ(1030, 2030, 0), new XYZ(1070, 2030, 0), new XYZ(1070, 2070, 0), new XYZ(1030, 2070, 0) };
            SlopeToSurfaceResult r; string file;
            int n;

            string noLimit = SurfaceError(() => { SlopeToSurfaceResult rr; string ff; PondSlopeCommands.RunSlope(new SlopeToSurfaceCadOptions(), square, out rr, out ff); });
            Check("Sin superficie límite lo dice", noLimit.StartsWith("Indique la superficie límite"), noLimit);

            // interior, límite de fichero
            string msg = PondSlopeCommands.RunSlope(new SlopeToSurfaceCadOptions { LimitFile = Path.Combine(tmp, "limite.SUP") }, square, out r, out file);
            Line(msg);
            double d = Difference(file, Path.Combine(src, "terreno2.SUP"), out n);
            Check("Interior frente a terreno2.SUP de el programa de referencia (≤ 0,05 m)", Path.GetFileName(file) == "terreno_TAL.SUP" && n > 5000 && d <= 0.05, n + " puntos, diferencia máxima " + d.ToString("0.0000", Inv) + " m");
            Check("Desmonte por mallas ≤ 0,5 % de 13 703,971", Math.Abs(Cut(db, tmp, file) - 13703.971) / 13703.971 <= 0.005, Cut(db, tmp, file).ToString("0.000", Inv));
            string contacts = Drawn(db, "SUP-CONTACTOS");
            Check("Contacto y encuentro dibujados", contacts == (1 + r.Meetings.Count) + " en SUP-CONTACTOS, " + (1 + r.MeetingClosed.Count(c => c)) + " cerrada(s)" && r.Meetings.Count >= 1, contacts);

            // la límite del conjunto del trabajo; en parte por encima y en parte por debajo
            using (CadUtil.Doc.LockDocument())
            {
                var set = SurfaceSetService.Load(db, new List<string>());
                set.AddFile(Path.Combine(tmp, "limite_cruza.SUP"));
                SurfaceSetService.Save(db, set);
            }
            msg = PondSlopeCommands.RunSlope(new SlopeToSurfaceCadOptions { LimitName = "limite_cruza", AddToSet = false, Draw = false }, square, out r, out file);
            Line(msg);
            d = Difference(file, Path.Combine(src, "terreno4.SUP"), out n);
            Check("Límite del conjunto, que cruza, frente a terreno4.SUP (≤ 0,05 m)", Path.GetFileName(file) == "terreno_TAL_2.SUP" && n > 5000 && d <= 0.05, n + " puntos, diferencia máxima " + d.ToString("0.0000", Inv) + " m");

            // exterior
            msg = PondSlopeCommands.RunSlope(new SlopeToSurfaceCadOptions { LimitFile = Path.Combine(tmp, "limite.SUP"), Direction = TaludHacia.Exterior, AddToSet = false, Draw = false }, square, out r, out file);
            Line(msg);
            d = Difference(file, Path.Combine(src, "terreno3.SUP"), out n);
            Check("Exterior frente a terreno3.SUP dentro del terreno (≤ 0,05 m)", n > 5000 && d <= 0.05, n + " puntos, diferencia máxima " + d.ToString("0.0000", Inv) + " m");
            Check("Exterior: dos cifras", msg.Contains("Solo el talud") && msg.Contains("Total de la superficie nueva"));

            // una límite que no cubre no crea nada (el talud que llega al borde se prueba en CoreTests)
            int files = Directory.GetFiles(tmp, "*.SUP").Length;
            var far = new List<XYZ> { new XYZ(1030, 2030, 0), new XYZ(1070, 2030, 0), new XYZ(1070, 2070, 0), new XYZ(1030, 2070, 0) };
            string outside = SurfaceError(() => { SlopeToSurfaceResult rr; string ff; PondSlopeCommands.RunSlope(new SlopeToSurfaceCadOptions { LimitFile = Path.Combine(tmp, "hoyo.SUP"), DownSlope = 30, UpSlope = 30, Direction = TaludHacia.Exterior }, far, out rr, out ff); });
            Check("Una límite que no cubre la zona se avisa y no crea nada", outside.Length > 0 && Directory.GetFiles(tmp, "*.SUP").Length == files, outside);
        }

        /// <summary>Desmonte por mallas de 1 m entre el terreno y una superficie escrita.</summary>
        static double Cut(Database db, string tmp, string file)
        {
            var a = (Tin)SurfaceIO.Load(Path.Combine(tmp, "terreno.SUP")); var b = (Tin)SurfaceIO.Load(file);
            return VolumeEngine.Compute(a, b, new VolumeOptions { Method = VolumeMethod.Grid, CellSize = 1 }).Cut;
        }

        void Interface(string outDir)
        {
            foreach (var set in new[]
            {
                Tuple.Create("previa_talud", (object)new SlopeToSurfaceCadOptions()),
                Tuple.Create("previa_talud_ext", (object)new SlopeToSurfaceCadOptions { Direction = TaludHacia.Exterior }),
                Tuple.Create("previa_relleno", (object)new PondFillCadOptions())
            })
            {
                var draw = Previews.For(set.Item2.GetType());
                // el tamaño que tiene la vista previa en el cuadro: así se ve si algún texto se corta
                using (var bmp = new Bitmap(314, 455))
                {
                    using (var g = Graphics.FromImage(bmp)) draw(g, new Rectangle(0, 0, 314, 455), set.Item2);
                    bmp.Save(Path.Combine(outDir, set.Item1 + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                Check("Vista previa " + set.Item1, true);
            }
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            Check("Las dos órdenes en ITAYUDA y en la cinta", new[] { "ITTALUDSUP", "ITRELLENOCOTA" }.All(c => help.Contains(c) && ribbon.Contains(c)));
        }
    }
}
