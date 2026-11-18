using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: CommandClass(typeof(IMTerra.Cad.DiagnosticsCommands))]

namespace IMTerra.Cad
{
    /// <summary>
    /// <c>ITDIAG</c>: informe de diagnóstico de la plataforma (AutoCAD, BricsCAD, ZWCAD...). Comprueba, sin dejar rastro en
    /// el dibujo (todo en transacciones que se abortan), lo que IM-Terra necesita del CAD: entorno .NET, ensamblados del CAD,
    /// nombres reales de los tipos que usa, bloques con atributos y datos extendidos, capas, polilíneas, textos, imagen raster,
    /// presentaciones... Escribe un informe de texto que se puede enviar al desarrollador (spec 012, RF-4, RF-8).
    /// Es autónomo: sólo depende de los espacios de nombres de base del CAD, para poder compilarse en la etapa mínima.
    /// </summary>
    public class DiagnosticsCommands
    {
        readonly StringBuilder _r = new StringBuilder();
        int _ok, _fail, _na;

        [CommandMethod("ITCP", "ITDIAG", CommandFlags.Modal)]
        public void Diag()
        {
            _r.Clear(); _ok = _fail = _na = 0;
            string host = HostName();
            Line("INFORME DE DIAGNÓSTICO DE IM-Terra");
            Line("Fecha: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

            Section("ENTORNO");
            Step("Plataforma", () => host + " - " + ProcessInfo());
            Step("Entorno .NET", () => FrameworkInfo());
            Step("Sistema", () => Environment.OSVersion + ", " + (IntPtr.Size * 8) + " bits, cultura " + System.Globalization.CultureInfo.CurrentCulture.Name);
            Step("IM-Terra", () =>
            {
                var a = Assembly.GetExecutingAssembly();
                var core = typeof(IMTerra.Core.GeomUtil).Assembly;
                return "complemento " + a.GetName().Version + " (" + a.Location + "); núcleo " + core.GetName().Version + " (" + core.Location + ")";
            });

            Section("ENSAMBLADOS DEL CAD CARGADOS");
            var cad = CadAssemblies();
            foreach (var a in cad) Line("  " + a.GetName().Name + " " + a.GetName().Version);
            if (cad.Count == 0) Fail("No se reconoce ningún ensamblado del CAD entre los cargados.");

            Section("TIPOS QUE USA IM-Terra: DÓNDE ESTÁN EN ESTA PLATAFORMA");
            Line("  (sirve para completar el mapa de espacios de nombres de la plataforma)");
            string[] names =
            {
                "Application", "Document", "Editor", "Database", "Transaction", "BlockReference", "AttributeReference",
                "AttributeDefinition", "RasterImage", "RasterImageDef", "Viewport", "LayoutManager", "DrawOrderTable", "TransientManager",
                "OpenFileDialog", "RibbonControl", "ComponentManager", "PromptPointOptions", "PromptSelectionOptions", "SelectionFilter",
                "ResultBuffer", "TypedValue", "Color", "Point3d", "Matrix3d", "Extents3d", "IExtensionApplication", "CommandMethodAttribute",
                "ExtensionApplicationAttribute", "CommandClassAttribute", "ViewTableRecord", "LayerTableRecord"
            };
            var types = ExportedTypes(cad);
            foreach (var n in names)
            {
                var hits = types.Where(t => t.Name == n).Select(t => t.FullName).Distinct().Take(4).ToList();
                if (hits.Count == 0) Line("  FALTA     " + n); else Line("  " + n.PadRight(30) + string.Join("  |  ", hits));
            }
            Line("  Espacios de nombres de los ensamblados del CAD:");
            foreach (var ns in types.Select(t => t.Namespace).Where(s => !string.IsNullOrEmpty(s)).Distinct().OrderBy(s => s).Take(120)) Line("    " + ns);

            Section("DIBUJO ACTUAL");
            Database db = null;
            string docName = "(ninguno)";
            try
            {
                var doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc != null) { db = doc.Database; docName = doc.Name; }
            }
            catch (System.Exception ex) { Fail("No se pudo obtener el documento activo: " + ex.Message); }
            Line("  Documento: " + docName);
            if (db == null) Skip("No hay dibujo abierto: se omiten las pruebas sobre el dibujo.");
            else
            {
                Step("Unidades, capas y entidades en el espacio modelo", () => CountInfo(db));
                Step("Presentaciones", () => LayoutInfo(db));
                Step("Imagen raster: diccionario de imágenes", () => { var id = RasterImageDef.GetImageDictionary(db); return id.IsNull ? "sin imágenes en el dibujo (la clase existe)" : "diccionario presente"; });
                Step("Variables del sistema (GRIDMODE, TILEMODE, CVPORT)", () => string.Join(", ", new[] { "GRIDMODE", "TILEMODE", "CVPORT" }.Select(v => v + "=" + AcApp.GetSystemVariable(v))));

                Section("PRUEBAS DE ESCRITURA (se descartan; el dibujo no cambia)");
                Step("Capa nueva", () => InTransaction(db, (tr, ms, bt) =>
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                    var l = new LayerTableRecord { Name = "ITDIAG-PRUEBA" };
                    lt.Add(l); tr.AddNewlyCreatedDBObject(l, true);
                    return "capa creada";
                }));
                Step("Línea, polilínea, texto y texto multilínea", () => InTransaction(db, (tr, ms, bt) =>
                {
                    var ln = new Line(new Point3d(0, 0, 0), new Point3d(3, 4, 0));
                    ms.AppendEntity(ln); tr.AddNewlyCreatedDBObject(ln, true);
                    var pl = new Polyline();
                    pl.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0); pl.AddVertexAt(1, new Point2d(5, 0), 0.5, 0, 0); pl.AddVertexAt(2, new Point2d(5, 5), 0, 0, 0);
                    ms.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
                    var tx = new DBText { TextString = "Ñandú 12,5", Height = 2, Position = new Point3d(1, 1, 0) };
                    ms.AppendEntity(tx); tr.AddNewlyCreatedDBObject(tx, true);
                    var mt = new MText { Contents = "texto", TextHeight = 1.2, Location = new Point3d(2, 2, 0) };
                    ms.AppendEntity(mt); tr.AddNewlyCreatedDBObject(mt, true);
                    return "longitud de la línea " + ln.Length + ", longitud de la polilínea " + Math.Round(pl.Length, 4) + ", texto «" + tx.TextString + "»";
                }));
                Step("Datos extendidos (aplicación INGEMISUR_TCP) y lectura de vuelta", () => InTransaction(db, (tr, ms, bt) =>
                {
                    var rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
                    if (!rat.Has("INGEMISUR_TCP"))
                    {
                        rat.UpgradeOpen();
                        var ra = new RegAppTableRecord { Name = "INGEMISUR_TCP" };
                        rat.Add(ra); tr.AddNewlyCreatedDBObject(ra, true);
                    }
                    var ln = new Line(Point3d.Origin, new Point3d(1, 0, 0));
                    ms.AppendEntity(ln); tr.AddNewlyCreatedDBObject(ln, true);
                    ln.XData = new ResultBuffer(new TypedValue(1001, "INGEMISUR_TCP"), new TypedValue(1000, "DIAG"), new TypedValue(1040, 928.125));
                    var back = ln.GetXDataForApplication("INGEMISUR_TCP")?.AsArray();
                    if (back == null || back.Length != 3 || (string)back[1].Value != "DIAG" || Math.Abs((double)back[2].Value - 928.125) > 1e-12) throw new System.Exception("los datos extendidos no volvieron iguales");
                    return "ida y vuelta correcta";
                }));
                Step("Bloque con atributos (como ITCP_PUNTO)", () => InTransaction(db, (tr, ms, bt) =>
                {
                    bt.UpgradeOpen();
                    var def = new BlockTableRecord { Name = "ITDIAG-BLK" };
                    var id = bt.Add(def); tr.AddNewlyCreatedDBObject(def, true);
                    var ad = new AttributeDefinition(Point3d.Origin, "0", "COTA", "Cota", db.Textstyle) { Height = 1 };
                    def.AppendEntity(ad); tr.AddNewlyCreatedDBObject(ad, true);
                    var br = new BlockReference(new Point3d(10, 10, 0), id);
                    ms.AppendEntity(br); tr.AddNewlyCreatedDBObject(br, true);
                    var ar = new AttributeReference();
                    ar.SetAttributeFromBlock(ad, br.BlockTransform);
                    ar.TextString = "928.13";
                    br.AttributeCollection.AppendAttribute(ar); tr.AddNewlyCreatedDBObject(ar, true);
                    string tag = null; string val = null;
                    foreach (ObjectId aid in br.AttributeCollection) { var a = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead); tag = a.Tag; val = a.TextString; }
                    if (tag != "COTA" || val != "928.13") throw new System.Exception("atributo leído: " + tag + "=" + val);
                    return "bloque, referencia y atributo correctos";
                }));
            }

            Section("CAPACIDADES QUE PUEDEN FALTAR (por nombre, sin compilar contra ellas)");
            foreach (var cap in new[] { "TransientManager", "RasterImage", "DrawOrderTable", "Viewport", "LayoutManager", "OpenFileDialog", "RibbonControl", "ComponentManager" })
                Step(cap, () => { var t = types.FirstOrDefault(x => x.Name == cap); if (t == null) throw new System.Exception("no existe en los ensamblados del CAD"); return t.FullName; });

            Line("");
            Line("RESUMEN: " + _ok + " correctas, " + _fail + " con fallo, " + _na + " no aplicables.");
            string path = Path.Combine(Path.GetTempPath(), "IMTerra-diagnostico-" + host + ".txt");
            try { File.WriteAllText(path, _r.ToString(), new UTF8Encoding(true)); }
            catch (System.Exception ex) { path = "(no se pudo escribir: " + ex.Message + ")"; }
            Echo("ITDIAG " + host + ": " + _ok + " correctas, " + _fail + " con fallo. Informe: " + path);
            if (_fail > 0) foreach (var l in _r.ToString().Split('\n').Where(l => l.Contains("FALLO")).Take(8)) Echo("  " + l.Trim());
        }

        // ------------------------------------------------------------------ Informe

        void Line(string s) { _r.AppendLine(s); }
        void Section(string s) { _r.AppendLine(); _r.AppendLine("== " + s); }
        void Fail(string s) { _fail++; Line("  FALLO     " + s); }
        void Skip(string s) { _na++; Line("  n/a       " + s); }

        void Step(string name, Func<string> f)
        {
            try { string d = f(); _ok++; Line("  OK        " + name + ": " + d); }
            catch (System.Exception ex)
            {
                _fail++;
                var e = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                Line("  FALLO     " + name + ": " + e.GetType().Name + ": " + e.Message);
            }
        }

        static void Echo(string s)
        {
            try { AcApp.DocumentManager.MdiActiveDocument.Editor.WriteMessage("\n" + s); }
            catch { Console.WriteLine(s); }
        }

        // ------------------------------------------------------------------ Entorno

        static string ProcessInfo()
        {
            var p = Process.GetCurrentProcess();
            var v = p.MainModule.FileVersionInfo;
            return p.ProcessName + " " + v.ProductName + " " + v.ProductVersion + " (" + v.FileVersion + ")";
        }

        static string HostName()
        {
            string n = Process.GetCurrentProcess().ProcessName.ToLowerInvariant();
            if (n.Contains("bricscad")) return "BricsCAD";
            if (n.Contains("zwcad")) return "ZWCAD";
            if (n.Contains("acad") || n.Contains("accoreconsole")) return "AutoCAD";
            return n;
        }

        static string FrameworkInfo()
        {
            string fw = null;
            try
            {
                var t = Type.GetType("System.Runtime.InteropServices.RuntimeInformation, System.Runtime.InteropServices.RuntimeInformation") ?? Type.GetType("System.Runtime.InteropServices.RuntimeInformation");
                fw = t?.GetProperty("FrameworkDescription")?.GetValue(null) as string;
            }
            catch { }
            return (fw ?? ".NET Framework") + " (CLR " + Environment.Version + ")";
        }

        static readonly string[] CadPrefixes = { "acmgd", "acdbmgd", "accoremgd", "acwindows", "accui", "adwindows", "autodesk", "td_", "ta_", "teigha", "brxmgd", "bricscad", "zwmanaged", "zwdatabasemgd", "zwcoremgd", "zcad", "zw" };

        static List<Assembly> CadAssemblies()
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => { var n = a.GetName().Name.ToLowerInvariant(); return CadPrefixes.Any(p => n.StartsWith(p)); })
                .OrderBy(a => a.GetName().Name).ToList();
        }

        static List<Type> ExportedTypes(IEnumerable<Assembly> asms)
        {
            var res = new List<Type>();
            foreach (var a in asms)
            {
                try { res.AddRange(a.GetExportedTypes()); }
                catch (ReflectionTypeLoadException ex) { res.AddRange(ex.Types.Where(t => t != null && t.IsPublic)); }
                catch { }
            }
            return res;
        }

        // ------------------------------------------------------------------ Dibujo

        static string InTransaction(Database db, Func<Transaction, BlockTableRecord, BlockTable, string> f)
        {
            using (var tr = db.TransactionManager.StartTransaction())
            {
                try
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                    return f(tr, ms, bt);
                }
                finally { tr.Abort(); } // el dibujo queda exactamente como estaba
            }
        }

        static string CountInfo(Database db)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                int n = 0; foreach (ObjectId id in ms) n++;
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                int nl = 0; foreach (ObjectId id in lt) nl++;
                tr.Commit();
                return "unidades de inserción " + db.Insunits + ", " + nl + " capas, " + n + " entidades en el espacio modelo";
            }
        }

        static string LayoutInfo(Database db)
        {
            using (var tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                var d = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
                var names = new List<string>();
                foreach (DBDictionaryEntry e in d) names.Add(e.Key);
                tr.Commit();
                return names.Count + " (" + string.Join(", ", names.Take(8)) + ")";
            }
        }
    }
}
