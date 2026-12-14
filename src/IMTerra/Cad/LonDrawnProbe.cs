using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Serialization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Cad.LonDrawnProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 064b (<c>ITPRUEBA064B</c>): dibuja <c>Solera.LON</c> con la rutina de <c>ITPERLON</c> en el mismo marco que el programa de referencia
    /// (origen 468962,697; 4169442,89; plano 1232,50; exageración 10) y pasa las rutinas de las 11 órdenes del perfil dibujado frente a
    /// <c>paso0_064b.dxf</c>. Oráculos en <c>ITCP_PRUEBAS25\longitudinales_064b</c>; informe en <c>ITCP_PRUEBA_SALIDA</c> (<c>pr064b_probe.txt</c>).
    /// </summary>
    public class LonDrawnProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out, _key;
        ProfileLink _link;
        PlanAxis _axis;

        void Line(string text) { File.AppendAllText(_report, text + Environment.NewLine, new UTF8Encoding(false)); }

        void Check(string name, bool ok, string detail = "")
        {
            Line((ok ? "OK    " : "FALLO ") + name + (string.IsNullOrEmpty(detail) ? "" : " — " + detail.Replace("\n", " / ")));
            if (!ok) _bad++;
        }

        void Section(string name, System.Action action)
        {
            Line("-- " + name);
            try { action(); }
            catch (System.Exception ex) { _bad++; Line("FALLO excepción en «" + name + "»: " + ex); }
        }

        [CommandMethod("ITCP", "ITPRUEBA064B", CommandFlags.Modal)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "longitudinales_064b");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr064b_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            if (ProbeData.Omit("ITPRUEBA064B", Line, _src, "Solera.EJE", "Solera.LON", "SoleraB.LON", "polilinea3d.txt", "puntos_regresion2.txt")) return;
            Section("ITPERLON con Solera.LON y vínculo", Draw);
            Section("Propiedades", Props);
            Section("Incorpora Perfil (SoleraB.LON)", Incorpora);
            Section("Proyectar Puntos en Perfil", ProjectPoints);
            Section("Proyectar Polilínea en Perfil", ProjectPolyline);
            Section("Proyectar Puntos y Longitudinal en Planta", Plan);
            Section("Rotular, Insertar Bloques e Insertar Textos", Labels);
            Section("Revisar Perfil (redibujar)", Review);
            Section("Borrar Perfil", Erase);
            Section("Ajustes y vistas previas", Forms);
            Section("Menú, cinta y ayuda", Wiring);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA064B: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        static bool Near(double a, double b, double tol = 0.002) { return Math.Abs(a - b) <= tol; }

        Database Db { get { return CadUtil.Doc.Database; } }

        int Count(Func<Entity, bool> where)
        {
            int n = 0;
            using (var tr = Db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, Db, OpenMode.ForRead)) { var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e != null && where(e)) n++; }
                tr.Commit();
            }
            return n;
        }

        /// <summary>Datos de las entidades del tipo y la condición dados, leídos dentro de la transacción.</summary>
        List<R> Of<T, R>(Func<T, bool> where, Func<T, R> map) where T : Entity
        {
            var res = new List<R>();
            using (var tr = Db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, Db, OpenMode.ForRead)) { var e = tr.GetObject(id, OpenMode.ForRead) as T; if (e != null && where(e)) res.Add(map(e)); }
                tr.Commit();
            }
            return res;
        }

        static List<Point2d> Verts(Polyline p) { return Enumerable.Range(0, p.NumberOfVertices).Select(i => p.GetPoint2dAt(i)).ToList(); }

        void Reload()
        {
            using (var tr = Db.TransactionManager.StartOpenCloseTransaction())
            {
                _link = ProfileLinkService.LoadAll(tr, Db)[_key];
                tr.Commit();
            }
        }

        void Draw()
        {
            var o = new LongProfileOptions { Exaggeration = 10, AutoDatum = false, Datum = 1232.5, LayerPrefix = "PR064B-PERLONG", LabelInterval = 20 };
            _key = LonDrawnCommands.DrawLonAt(Db, Path.Combine(_src, "Solera.LON"), o, new Point3d(468962.697, 4169442.89, 0), "Solera", out _link);
            _axis = AxisEje.Read(Path.Combine(_src, "Solera.EJE"));
            var f = _link.Frame;
            Check("vínculo guardado con el marco de el programa de referencia", _key != null && Near(f.OriginX, 468962.697, 1e-6) && Near(f.OriginY, 4169442.89, 1e-6) && f.Datum == 1232.5 && f.Exaggeration == 10 && Near(_link.Length, 358.332, 1e-6),
                _key + ": " + f.OriginX + " " + f.OriginY + " " + f.Datum + " " + _link.Length + "; " + _link.Base.Count + " entidades");
            var terr = Of<Polyline, List<Point2d>>(p => p.Layer == "PR064B-PERLONG-TERRENO", Verts).FirstOrDefault();
            Check("el terreno sale donde lo dibujó el programa de referencia (PK 0: 468962,697; 4169458,36)", terr != null && Near(terr[0].X, 468962.697) && Near(terr[0].Y, 4169458.36),
                terr == null ? "sin terreno" : terr[0].ToString());
            Check("el vínculo tiene el .LON", _link.LonPath.EndsWith("Solera.LON") && _link.Base.Count > 20, _link.LonPath);
        }

        void Props()
        {
            var t = LonDrawnCommands.PropertiesTable(_link, LonFile.Read(Path.Combine(_src, "Solera.LON")).Points);
            var cells = t.Format(false).ToDictionary(r => r[0], r => r[1]);
            Check("PK 0 a 358,332; cotas 1234,047 / 1234,412 / 1232,863 / 1235,102 / media 1233,982",
                cells["P.K. inicial"] == "0.000" && cells["P.K. final"] == "358.332" && cells["Longitud"] == "358.332" && cells["Cota inicial"] == "1234.047"
                && cells["Cota final"] == "1234.412" && cells["Cota mínima"] == "1232.863" && cells["Cota máxima"] == "1235.102" && cells["Cota media"].StartsWith("1233.98"),
                string.Join("; ", cells.Select(kv => kv.Key + "=" + kv.Value)));
        }

        ProfileDrawer.ProfileData Data()
        {
            using (var tr = Db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (var h in _link.Base)
                {
                    long v = long.Parse(h, NumberStyles.HexNumber); ObjectId id;
                    if (!Db.TryGetObjectId(new Handle(v), out id)) continue;
                    var d = ProfileDrawer.ReadProfile(tr, id);
                    if (d != null) return d;
                }
                tr.Commit();
            }
            return null;
        }

        void Incorpora()
        {
            string msg = LonDrawnCommands.RunIncorpora(Db, _key, _link, Data(), Path.Combine(_src, "SoleraB.LON"), new LonIncorporaOptions { Layer = "PR064B-TERRENOB", Color = 3, RowName = "Cota B" });
            Reload();
            var pl = Of<Polyline, List<Point2d>>(p => p.Layer == "PR064B-TERRENOB", Verts).FirstOrDefault();
            Check("terreno incorporado como TERRENOB de el programa de referencia (PK 0: 4169460,86; 13 vértices)", pl != null && pl.Count == 13 && Near(pl[0].Y, 4169460.86) && Near(pl[12].X, 469321.029),
                msg + (pl == null ? "" : " " + pl[0] + " … " + pl[pl.Count - 1]));
            Check("registrado en el vínculo con la fila de guitarra", _link.Extras.Any(e => e.Kind == "TERRENO" && e.Handles.Count > 1) && Of<DBText, string>(t => true, t => t.TextString).Count(t => t == "Cota B") == 1);
        }

        List<PointRecord> Points()
        {
            return File.ReadAllLines(Path.Combine(_src, "puntos_regresion2.txt")).Where(l => l.Trim().Length > 0)
                .Select(l => l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                .Select(t => new PointRecord { Name = t[0], Code = t[1], X = double.Parse(t[2], Inv), Y = double.Parse(t[3], Inv), Z = double.Parse(t[4], Inv) }).ToList();
        }

        void ProjectPoints()
        {
            var o = new LonProjectPointsOptions { IgnoreExterior = true, Code = true, Layer = "PR064B-PUNTOS" };
            string m1 = LonDrawnCommands.RunProjectPoints(Db, _key, _link, _link.Frame, _link.PkEnd, _axis, Points(), o);
            Check("con «ignorar exteriores», ninguno (como el programa de referencia)", Count(e => e.Layer == "PR064B-PUNTOS") == 0, m1);
            o.IgnoreExterior = false;
            string m2 = LonDrawnCommands.RunProjectPoints(Db, _key, _link, _link.Frame, _link.PkEnd, _axis, Points(), o);
            Reload();
            var mts = Of<MText, string>(t => t.Layer == "PR064B-PUNTOS", t => t.Contents);
            var first = mts.FirstOrDefault(t => t.StartsWith("101"));
            var ln = Of<Line, Point3d>(l => l.Layer == "PR064B-PUNTOS", l => l.StartPoint).Any(q => Near(q.X, 468974.6972763888) && Near(q.Y, 4169419.09));
            Check("14 marcas; la del 101 con el texto de el programa de referencia y la flecha en (468974,697; 4169419,09)", mts.Count == 14 && first == "101\\PD:-1.201\\PR1\\PZ:1230.120" && ln,
                m2 + " · " + (first ?? "sin 101"));
            Check("registradas en el vínculo", _link.Extras.Any(e => e.Kind == "PROYPUN" && e.Handles.Count == 28));
        }

        void ProjectPolyline()
        {
            var verts = File.ReadAllLines(Path.Combine(_src, "polilinea3d.txt")).Where(l => l.Trim().Length > 0)
                .Select(l => l.Split(',')).Select(t => new XYZ(double.Parse(t[0], Inv), double.Parse(t[1], Inv), double.Parse(t[2], Inv))).ToList();
            string msg = LonDrawnCommands.RunProjectPolylines(Db, _key, _link, _link.Frame, _link.PkEnd, _axis,
                new List<Tuple<string, IList<XYZ>>> { Tuple.Create("PR064B-POL3D", (IList<XYZ>)verts) }, new LonProjectPolylineOptions());
            var pl = Of<Polyline, List<Point2d>>(p => p.Layer == "PR064B-POL3D_Alzado", Verts).FirstOrDefault();
            var want = new[] { new Point2d(468992.6973325604, 4169470.89), new Point2d(469012.696751269, 4169472.89), new Point2d(469032.6971483721, 4169474.89), new Point2d(469052.6968863015, 4169476.89) };
            Check("la polilínea _Alzado de el programa de referencia", pl != null && pl.Count == 4 && Enumerable.Range(0, 4).All(i => Near(pl[i].X, want[i].X) && Near(pl[i].Y, want[i].Y)), msg);
        }

        void Plan()
        {
            List<ProfilePlanPoint> rows;
            var picks = new List<XYZ> { new XYZ(469029.422, 4169453.610000001, 0), new XYZ(469173.9749460306, 4169458.918417843, 0) };
            string msg = LonDrawnCommands.RunPlanPoints(Db, _key, _link, _link.Frame, _axis, picks, new LonPlanPointsOptions { ProfileLayer = "PR064B-ALZADO", PlanLayer = "PR064B-PLANTA" }, out rows);
            var cells = ProfileTools.PlanTable(rows).Format(false);
            Check("listado como el programa de referencia (66,725 / 468430,132 / 4169302,632 / 1233,572; 211,278 / … / 1234,103)",
                cells[0][0] == "66.725" && cells[0][2] == "468430.132" && cells[0][3] == "4169302.632" && cells[0][4] == "1233.572" && cells[1][0] == "211.278" && cells[1][4] == "1234.103",
                msg + " " + string.Join(" / ", cells.Select(c => string.Join(" ", c))));
            Check("círculos de radio 0,1 en el perfil y en planta con Z", Count(e => e.Layer == "PR064B-ALZADO" && e is Circle && Near(((Circle)e).Radius, 0.1, 1e-9)) == 2
                && Of<Circle, Point3d>(c => c.Layer == "PR064B-PLANTA", c => c.Center).Any(c => Near(c.Z, 1233.572)));
            var id = LonDrawnCommands.RunToPlan(Db, _axis, LonFile.Read(Path.Combine(_src, "Solera.LON")).Points, new LonToPlanOptions { Layer = "PR064B-APLANTA" });
            var v = new List<Point3d>();
            using (var tr = Db.TransactionManager.StartOpenCloseTransaction())
            {
                var p3 = (Polyline3d)tr.GetObject(id, OpenMode.ForRead);
                foreach (ObjectId vid in p3) v.Add(((PolylineVertex3d)tr.GetObject(vid, OpenMode.ForRead)).Position);
                tr.Commit();
            }
            Check("polilínea 3D de 92 vértices como la de el programa de referencia", v.Count == 92 && Near(v[0].X, 468415.70081285) && Near(v[0].Y, 4169237.55121388) && Near(v[0].Z, 1234.047, 1e-6)
                && Near(v[91].X, 468588.32066745) && Near(v[91].Z, 1234.412, 1e-6), v.Count + " vértices");
        }

        void Labels()
        {
            var picks = new List<XYZ> { new XYZ(469228.1786063128, 4169474.933135654, 0), new XYZ(469262.697, 4169442.89, 0) };
            LonDrawnCommands.RunLabel(Db, _key, _link, _link.Frame, picks, new LonLabelOptions { Layer = "PR064B-ROTULOS" });
            var texts = Of<DBText, string>(t => t.Layer == "PR064B-ROTULOS", t => t.TextString);
            Check("rótulos «PK 265.48», «Cota 1235.70», «PK 300.00», «Cota 1232.50»", texts.Count == 4 && texts.Contains("PK 265.48") && texts.Contains("Cota 1235.70") && texts.Contains("PK 300.00") && texts.Contains("Cota 1232.50"),
                string.Join(", ", texts));
            LonDrawnCommands.RunBlock(Db, _key, _link, _link.Frame, LonFile.Read(Path.Combine(_src, "Solera.LON")).Points, new List<XYZ> { new XYZ(469286.922, 4169500, 0) },
                new LonBlockOptions { Height = 2, Text = "ARBOL", Layer = "PR064B-BLOQUES" });
            var cs = Of<Circle, Point3d>(k => k.Layer == "PR064B-BLOQUES", k => k.Center);
            var tx = Of<DBText, Tuple<string, Point3d, double>>(k => k.Layer == "PR064B-BLOQUES", k => Tuple.Create(k.TextString, k.AlignmentPoint, k.Rotation)).FirstOrDefault();
            Check("bloque (círculo: Alz-Arbol1 no está en el dibujo) en (469286,922; 4169487,785) y texto vertical 7,5 más abajo",
                cs.Count == 1 && Near(cs[0].X, 469286.922) && Near(cs[0].Y, 4169487.785) && tx != null && tx.Item1 == "ARBOL" && Near(tx.Item2.Y, 4169480.285) && Near(tx.Item3, Math.PI / 2, 1e-9),
                cs.Count == 0 ? "sin bloque" : cs[0] + " " + (tx == null ? "" : tx.Item2.ToString()));
            var id = LonDrawnCommands.RunText(Db, new XYZ(468989.6, 4169487.66, 0), new XYZ(469076.24, 4169487.66, 0), new LonTextOptions { Line1 = "TRAMO", Line2 = "AB", Layer = "PR064B-TEXTOS" });
            var mt = Of<MText, Tuple<string, double, Point3d, AttachmentPoint>>(k => k.Layer == "PR064B-TEXTOS", k => Tuple.Create(k.Contents, k.Width, k.Location, k.Attachment)).FirstOrDefault();
            Check("texto «TRAMO\\PAB» centrado entre los dos puntos, con su anchura", mt != null && mt.Item1 == "TRAMO\\PAB" && Near(mt.Item2, 86.64, 0.01) && Near(mt.Item3.X, 469032.92, 0.01) && mt.Item4 == AttachmentPoint.MiddleCenter,
                mt == null ? "sin texto" : mt.Item1 + " " + mt.Item2 + " " + mt.Item3);
            Reload();
            Check("rótulos y bloques registrados en el vínculo", _link.Extras.Any(e => e.Kind == "ROTULO") && _link.Extras.Any(e => e.Kind == "BLOQUE"));
        }

        void Review()
        {
            int extras = _link.Extras.Sum(e => e.Handles.Count);
            var pts = LonEdit.ShiftElevation(LonFile.Read(Path.Combine(_src, "Solera.LON")), 1).Points;
            string msg = LonDrawnCommands.RunRedraw(Db, _key, _link, pts);
            Reload();
            var terr = Of<Polyline, Point2d>(p => p.Layer == "PR064B-PERLONG-TERRENO", p => p.GetPoint2dAt(0));
            Check("redibujado un metro más arriba, en el mismo origen y plano; lo añadido se conserva",
                terr.Count == 1 && Near(terr[0].Y, 4169468.36) && _link.Frame.Datum == 1232.5 && _link.Extras.Sum(e => e.Handles.Count) == extras, msg + " " + (terr.Count > 0 ? terr[0].ToString() : ""));
        }

        void Erase()
        {
            int before = Count(e => e.Layer.StartsWith("PR064B"));
            int n = LonDrawnCommands.RunErase(Db, _key, _link);
            int after = Count(e => e.Layer.StartsWith("PR064B") && e.Layer != "PR064B-PLANTA" && e.Layer != "PR064B-APLANTA" && e.Layer != "PR064B-TEXTOS");
            bool gone;
            using (var tr = Db.TransactionManager.StartOpenCloseTransaction()) { gone = !ProfileLinkService.LoadAll(tr, Db).ContainsKey(_key); tr.Commit(); }
            Check("borrado todo lo del perfil (también lo añadido); lo de planta se queda; vínculo quitado", after == 0 && gone && n > 0 && Count(e => e.Layer == "PR064B-PLANTA") == 2,
                n + " borradas de " + before + "; quedan " + after);
        }

        void Forms()
        {
            var s = new LonToolsSettings();
            s.ProjectPoints.Code = true; s.Label.Decimals = 3; s.Text.Justification = JustificacionTextoPerfil.Derecha;
            var ser = new XmlSerializer(typeof(LonToolsSettings));
            string xml; using (var w = new StringWriter()) { ser.Serialize(w, s); xml = w.ToString(); }
            LonToolsSettings back; using (var r = new StringReader(xml)) back = (LonToolsSettings)ser.Deserialize(r);
            Check("los ajustes se guardan y se leen en XML", back.ProjectPoints.Code && back.Label.Decimals == 3 && back.Text.Justification == JustificacionTextoPerfil.Derecha);
            foreach (var ty in new[] { typeof(LonIncorporaOptions), typeof(LonProjectPointsOptions), typeof(LonProjectPolylineOptions), typeof(LonPlanPointsOptions), typeof(LonToPlanOptions), typeof(LonLabelOptions), typeof(LonBlockOptions), typeof(LonTextOptions) })
            {
                var pv = Previews.For(ty);
                if (pv == null) { Check("vista previa de " + ty.Name, false, "sin vista previa"); continue; }
                string path = Path.Combine(_out, "preview_" + ty.Name + ".png");
                using (var bmp = new Bitmap(560, 420)) using (var g = Graphics.FromImage(bmp))
                {
                    pv(g, new Rectangle(0, 0, 560, 420), Activator.CreateInstance(ty));
                    bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                    var colors = new HashSet<int>();
                    for (int x = 0; x < bmp.Width; x += 3) for (int y = 0; y < bmp.Height; y += 3) colors.Add(bmp.GetPixel(x, y).ToArgb());
                    Check("vista previa de " + ty.Name + " (" + colors.Count + " colores)", colors.Count > 8, path);
                }
            }
        }

        void Wiring()
        {
            var cmds = new[] { "ITPERBORRAR", "ITPERREVISAR", "ITPERPROPIEDADES", "ITPERINCORPORA", "ITPERPROYPUN", "ITPERPROYPOL", "ITPERPLANTAPUN", "ITPERAPLANTA", "ITPERROTULAR", "ITPERBLOQUE", "ITPERTEXTO" };
            var help = GeneralCommands.Commands.Select(c => c[0]).ToList();
            var ribbon = CommandTable.Panels.SelectMany(p => p.Buttons).Select(b => b.Cmd).ToList();
            var menu = BarMenu.Tree(CommandTable.Panels).All().ToList();
            var missing = cmds.Where(c => !help.Contains(c) || !ribbon.Contains(c) || !menu.Any(n => n.Cmd == c)).ToList();
            Check("las 11 órdenes en ITAYUDA, en la cinta y en el menú", missing.Count == 0, string.Join(", ", missing));
            var glyphs = RibbonBuilder.MissingGlyphs();
            Check("Iconos de la cinta en Font-GIS (sin iniciales)", glyphs != null && glyphs.Count == 0, glyphs == null ? "sin fuente" : string.Join(", ", glyphs));
        }
    }
}
