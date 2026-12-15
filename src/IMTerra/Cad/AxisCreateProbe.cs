using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Commands;
using IMTerra.Core;

[assembly: CommandClass(typeof(IMTerra.Cad.AxisCreateProbe))]

namespace IMTerra.Cad
{
    /// <summary>
    /// Sonda del CAD para la spec 060 (<c>ITPRUEBA060</c>): las órdenes de <i>Ejes ▸ Crear y editar</i> sobre el eje de prueba <c>Eje1.EJE</c> con los
    /// oráculos de el programa de referencia de §76 (<c>ITCP_PRUEBAS25\ejes_060</c>): Desplazar PK, Invertir, Recortar (dos recortes), Paralela (195 vértices), Eje Circular,
    /// Entrada de Eje, Buscar Eje (zoom al PK), Adaptar a Curva y Editar Vértice. Borra el dibujo abierto: se lanza en uno de pruebas. Informe en
    /// <c>ITCP_PRUEBA_SALIDA</c> (<c>pr060_probe.txt</c>).
    /// </summary>
    public class AxisCreateProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        int _bad;
        string _report, _src, _out;
        Database _db;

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

        static string Mm(double v) { return (v * 1000).ToString("0.0", Inv) + " mm"; }

        [CommandMethod("ITCP", "ITPRUEBA060", CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void Run()
        {
            _src = Path.Combine(Environment.GetEnvironmentVariable("ITCP_PRUEBAS25") ?? "", "ejes_060");
            _out = Environment.GetEnvironmentVariable("ITCP_PRUEBA_SALIDA") ?? Path.GetTempPath();
            Directory.CreateDirectory(_out);
            _report = Path.Combine(_out, "pr060_probe.txt");
            File.WriteAllText(_report, "", new UTF8Encoding(false));
            _db = CadUtil.Doc.Database;

            if (ProbeData.Omit("ITPRUEBA060", Line, _src, "Eje1.EJE", "t13_desplazar_pk_1000.EJE", "t14_recortar_1030_1700.EJE", "t14b_recortar_1100_1300.EJE", "t15_invertir.EJE",
                "paralela_mas20_vertices.txt")) return;
            Section("Desplazar PK frente a el programa de referencia", ShiftPk);
            Section("Invertir frente a el programa de referencia", Reverse);
            Section("Recortar frente a el programa de referencia", Trim);
            Section("Paralela frente a el programa de referencia", Parallel);
            Section("Eje Circular", Circular);
            Section("Entrada de Eje", Entry);
            Section("Buscar Eje", Find);
            Section("Adaptar a Curva y Editar Vértice", Curves);
            Line(_bad == 0 ? "TODO CORRECTO" : "FALLOS: " + _bad);
            CadUtil.Msg("ITPRUEBA060: " + (_bad == 0 ? "todo correcto" : _bad + " fallos") + " (" + _report + ")");
        }

        void EraseAll()
        {
            using (var tr = _db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in CadUtil.ModelSpace(tr, _db)) { var e = tr.GetObject(id, OpenMode.ForWrite) as Entity; if (e != null) e.Erase(); }
                tr.Commit();
            }
        }

        /// <summary>Dibujo vacío con Eje1 creado desde el .EJE de prueba (sin vínculo con el fichero).</summary>
        ObjectId Fresh()
        {
            EraseAll();
            return AxisCreateCommands.RunNewAxis(_db, AxisEje.Read(Path.Combine(_src, "Eje1.EJE")), null);
        }

        /// <summary>Eje1 con el PK inicial en 1000 e invertido: la base de los oráculos de Invertir y Recortar de el programa de referencia (§76).</summary>
        ObjectId FreshInverted()
        {
            var id = Fresh(); ObjectId c, c2;
            AxisCreateCommands.RunShiftPk(_db, id, 1000, out c);
            AxisCreateCommands.RunReverse(_db, c, out c2);
            return c2;
        }

        static double MaxDiff(List<EjeElement> a, List<EjeElement> b)
        {
            if (a.Count != b.Count) return double.NaN;
            double m = 0;
            for (int i = 0; i < a.Count; i++)
                m = Math.Max(m, Math.Max(Math.Abs(a[i].Pk - b[i].Pk), Math.Max(Math.Abs(a[i].X - b[i].X), Math.Abs(a[i].Y - b[i].Y))));
            return m;
        }

        List<EjeElement> NodesOf(ObjectId id) { return AxisEje.ToDocument(AxisCreateCommands.LoadAxis(_db, id, null)).Elements; }

        void CompareNodes(string what, ObjectId id, string oracle)
        {
            string path = Path.Combine(_src, oracle);
            if (!File.Exists(path)) { Check("Existe " + path + " (variable ITCP_PRUEBAS25)", false); return; }
            var mine = NodesOf(id); var refData = EjeFile.Read(path).Elements;
            double d = MaxDiff(mine, refData);
            Check(what + ": nodos de el programa de referencia a ≤ 3 cm", !double.IsNaN(d) && d <= 0.03, double.IsNaN(d) ? mine.Count + " nodos frente a " + refData.Count : Mm(d));
        }

        void ShiftPk()
        {
            var id = Fresh(); ObjectId c;
            string m = AxisCreateCommands.RunShiftPk(_db, id, 1000, out c);
            CompareNodes("PK inicial 1000", c, "t13_desplazar_pk_1000.EJE");
            Line(m);
        }

        void Reverse()
        {
            var id = Fresh(); ObjectId c0, c;
            AxisCreateCommands.RunShiftPk(_db, id, 1000, out c0);
            string m = AxisCreateCommands.RunReverse(_db, c0, out c);
            CompareNodes("Eje invertido", c, "t15_invertir.EJE");
            var ax = AxisCreateCommands.LoadAxis(_db, c, null);
            var refData = EjeFile.Read(Path.Combine(_src, "t15_invertir.EJE"));
            Check("Invertir conserva las alineaciones (mismo número que el programa de referencia)", ax.Alignments.Count == refData.Alignments.Count, ax.Alignments.Count + " frente a " + refData.Alignments.Count);
            Line(m);
        }

        void Trim()
        {
            var id = FreshInverted(); ObjectId c;
            AxisCreateCommands.RunTrim(_db, id, 1030, 1700, out c);
            CompareNodes("Recortado 1030–1700 (dentro de clotoide)", c, "t14_recortar_1030_1700.EJE");
            id = FreshInverted();
            AxisCreateCommands.RunTrim(_db, id, 1100, 1300, out c);
            CompareNodes("Recortado 1100–1300", c, "t14b_recortar_1100_1300.EJE");
            id = FreshInverted();
            bool refused = false;
            try { AxisCreateCommands.RunTrim(_db, id, 900, 1100, out c); } catch (ArgumentException) { refused = true; }
            Check("Un intervalo fuera del eje se rechaza", refused);
            AxisCreateCommands.RunTrim(_db, id, 1300, 1100, out c);
            var swapped = AxisCreateCommands.LoadAxis(_db, c, null);
            Check("PK inicial mayor que el final: se toman en orden", Math.Abs(swapped.StartPk - 1100) < 1e-6 && Math.Abs(swapped.EndPk - 1300) < 1e-6);
        }

        void Parallel()
        {
            var id = Fresh();
            string path = Path.Combine(_src, "paralela_mas20_vertices.txt");
            if (!File.Exists(path)) { Check("Existe " + path, false); return; }
            var refData = File.ReadAllLines(path).Where(l => l.Trim().Length > 0).Select(l => l.Split('\t').Select(v => double.Parse(v, Inv)).ToArray()).ToList();
            var pid = AxisCreateCommands.RunParallel(_db, id, 20);
            using (var tr = _db.TransactionManager.StartOpenCloseTransaction())
            {
                var pl = (Polyline)tr.GetObject(pid, OpenMode.ForRead);
                Check("Paralela: " + refData.Count + " vértices como el programa de referencia", pl.NumberOfVertices == refData.Count, pl.NumberOfVertices + " vértices");
                double md = 0, mb = 0;
                for (int i = 0; i < Math.Min(pl.NumberOfVertices, refData.Count); i++)
                {
                    var p = pl.GetPoint2dAt(i);
                    md = Math.Max(md, Math.Max(Math.Abs(p.X - refData[i][0]), Math.Abs(p.Y - refData[i][1])));
                    mb = Math.Max(mb, Math.Abs(pl.GetBulgeAt(i) - refData[i][2]));
                }
                Check("Paralela: vértices a ≤ 3 cm y bulges a ≤ 1e-4", md <= 0.03 && mb <= 1e-4, Mm(md) + ", bulge " + mb.ToString("0.#####", Inv));
                Check("Paralela no es un eje", !AxisService.IsAxis(tr, pid));
                tr.Commit();
            }
            bool zero = false;
            try { AxisCreateCommands.RunParallel(_db, id, 0); } catch (ArgumentException) { zero = true; }
            Check("Desplazamiento 0 se rechaza", zero);
        }

        void Circular()
        {
            EraseAll();
            var axis = AxisCreate.Circular(1000, 2000, 30, 1030, 2000, 0, true);
            var id = AxisCreateCommands.RunNewAxis(_db, axis, null);
            var back = AxisCreateCommands.LoadAxis(_db, id, null);
            Check("Eje circular: cuatro arcos y longitud 2πR", back.Elements.Count == 4 && Math.Abs(back.Length - 2 * Math.PI * 30) < 0.03, back.Elements.Count + " elementos, " + back.Length.ToString("0.###", Inv));
            string path = Path.Combine(_src, "Circ1.EJE");
            if (File.Exists(path))
            {
                var refData = EjeFile.Read(path).Elements;
                var mine = AxisEje.ToDocument(AxisCreate.Circular(refData[0].X + 30 * Math.Cos(AxisMath.GonToRad(refData[0].Azimuth)), refData[0].Y - 30 * Math.Sin(AxisMath.GonToRad(refData[0].Azimuth)), 30, refData[0].X, refData[0].Y, refData[0].Pk, true)).Elements;
                Check("Circular: mismo número de nodos que Circ1.EJE de el programa de referencia", mine.Count == refData.Count, mine.Count + " frente a " + refData.Count);
            }
        }

        void Entry()
        {
            EraseAll();
            var src = AxisEje.Read(Path.Combine(_src, "Eje1.EJE"));
            var table = AxisEntryTable.FromNodes(AxisEje.ToDocument(src).Elements, 80, "Generica");
            ObjectId c;
            string m = AxisCreateCommands.RunEntry(_db, table, "Entrada1", ObjectId.Null, null, out c);
            var back = AxisCreateCommands.LoadAxis(_db, c, null);
            Check("Entrada de Eje: la tabla de Eje1 da la misma longitud (≤ 3 cm)", Math.Abs(back.Length - src.Length) <= 0.03, Mm(Math.Abs(back.Length - src.Length)));
            // sustituir en el sitio el eje por otro editado
            table.SetPk(1, table.Rows[1].Pk - 1);
            ObjectId c2;
            AxisCreateCommands.RunEntry(_db, table, "Entrada1", c, null, out c2);
            Check("Sustituir: el eje anterior se borra y queda uno", AxisCreateCommands.FindAxes(_db).Count == 1, m);
        }

        void Find()
        {
            var id = Fresh();
            var rows = AxisCreateCommands.FindAxes(_db);
            Check("Buscar: un eje en el dibujo con su PK inicial y final", rows.Count == 1 && rows[0].Length > 0, rows.Count + " ejes");
            AxisCreateCommands.ZoomToAxis(_db, id);
            var sel = CadUtil.Ed.SelectImplied();
            Check("Zoom al Eje: el eje queda seleccionado", sel.Status == Autodesk.AutoCAD.EditorInput.PromptStatus.OK && sel.Value.Count == 1, sel.Status.ToString());
            var ax = AxisCreateCommands.LoadAxis(_db, id, null);
            double pk = ax.StartPk + ax.Length / 2;
            var p = AxisCreateCommands.ZoomToPk(_db, id, pk, 25);
            // la de Core vale también en accoreconsole, que no carga la interfaz de AutoCAD
            var cv = Autodesk.AutoCAD.ApplicationServices.Core.Application.GetSystemVariable("VIEWCTR");
            var ctr = cv is Point2d ? (Point2d)cv : cv is Point3d ? new Point2d(((Point3d)cv).X, ((Point3d)cv).Y) : new Point2d(((double[])cv)[0], ((double[])cv)[1]);
            double vs = Convert.ToDouble(Autodesk.AutoCAD.ApplicationServices.Core.Application.GetSystemVariable("VIEWSIZE"), Inv);
            Check("Zoom al P.K.: vista centrada en el punto (el VIEWSIZE = radio se comprueba en la pantalla: con la ventana minimizada el CAD lo ajusta)", Math.Abs(ctr.X - p.X) < 0.01 && Math.Abs(ctr.Y - p.Y) < 0.01, "centro " + ctr.X.ToString("0.###", Inv) + "," + ctr.Y.ToString("0.###", Inv) + " VIEWSIZE " + vs.ToString("0.###", Inv));
        }

        void Curves()
        {
            EraseAll();
            var axis = new PlanAxis();
            axis.Elements.Add(AxisElement.NewLine(0, 0, 0, 100, 100));
            axis.Elements.Add(AxisElement.NewLine(100, 100, 0, 0, 100));
            var id = AxisCreateCommands.RunNewAxis(_db, axis, null);
            ObjectId c;
            string m = AxisCreateCommands.RunCurve(_db, id, new Point3d(100, 0, 0), 40, out c);
            var ax = AxisCreateCommands.LoadAxis(_db, c, null);
            var arc = ax.Elements.FirstOrDefault(e => e.Kind == AxisKind.Arc);
            Check("Adaptar a Curva: una curva de radio 40 entre las rectas", arc != null && Math.Abs(Math.Abs(arc.Radius) - 40) < 1e-6 && ax.Elements.Count == 3, m);
            ObjectId c2;
            m = AxisCreateCommands.RunEditVertex(_db, c, new Point3d(arc != null ? 100 - 40 * 0.3 : 90, 5, 0), 80, 0, 0, out c2);
            var ax2 = AxisCreateCommands.LoadAxis(_db, c2, null);
            var arc2 = ax2.Elements.FirstOrDefault(e => e.Kind == AxisKind.Arc);
            Check("Editar Vértice: el radio pasa a 80", arc2 != null && Math.Abs(Math.Abs(arc2.Radius) - 80) < 1e-6, m);
            Line("Sin oráculo de el programa de referencia para estas dos órdenes (no se pudieron observar, §76).");
        }
    }
}
