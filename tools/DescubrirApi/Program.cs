using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;

// Lee los metadatos de las DLL de la API de un CAD (sin cargarlas) y propone la correspondencia de espacios de nombres.
// Uso: DescubrirApi <carpeta o .dll> [más carpetas o .dll...] [--todo] [--salida fichero.txt]
//   --todo     inspecciona todas las .dll de la carpeta (por defecto sólo las de la API: *Mgd*, TD_*, Brx*, Teigha*, Zw*...)
//   --salida   además de la pantalla, guarda el informe en un fichero (para enviarlo)
static class Program
{
    sealed class T { public string Ns, Name, Dll; }

    static readonly string[] Patrones = { "*mgd*.dll", "td_*.dll", "ta_*.dll", "brx*.dll", "bricscad*.dll", "teigha*.dll", "zw*.dll", "zcad*.dll", "adwindows.dll", "accui.dll", "acwindows.dll" };

    // Tipos de referencia de cada espacio de nombres de AutoCAD que usa IM-Terra
    static readonly (string AutoCad, string[] Tipos)[] Referencias =
    {
        ("Autodesk.AutoCAD.DatabaseServices", new[] { "Database", "Transaction", "Line", "BlockReference", "DBText", "Polyline", "ResultBuffer", "RasterImage", "Viewport" }),
        ("Autodesk.AutoCAD.Geometry", new[] { "Point3d", "Vector3d", "Matrix3d", "Point2d", "CoordinateSystem3d" }),
        ("Autodesk.AutoCAD.Runtime", new[] { "CommandMethodAttribute", "IExtensionApplication", "ExtensionApplicationAttribute", "CommandClassAttribute", "RXObject" }),
        ("Autodesk.AutoCAD.EditorInput", new[] { "Editor", "PromptPointOptions", "SelectionFilter", "PromptSelectionOptions", "PromptStatus" }),
        ("Autodesk.AutoCAD.ApplicationServices", new[] { "Document", "DocumentCollection", "DocumentLock" }),
        ("Autodesk.AutoCAD.Colors", new[] { "Color", "ColorMethod" }),
        ("Autodesk.AutoCAD.GraphicsInterface", new[] { "TransientManager", "Drawable" }),
        ("Autodesk.AutoCAD.Windows", new[] { "OpenFileDialog" }),
    };

    static readonly string[] Interes =
    {
        "Application", "DocumentManager", "Document", "Editor", "Database", "Transaction", "BlockReference", "AttributeReference", "AttributeDefinition",
        "RasterImage", "RasterImageDef", "Viewport", "LayoutManager", "DrawOrderTable", "TransientManager", "OpenFileDialog", "RibbonControl",
        "ComponentManager", "ResultBuffer", "TypedValue", "Color", "Point3d", "IExtensionApplication", "CommandMethodAttribute", "ViewTableRecord"
    };

    static int Main(string[] args)
    {
        var rutas = new List<string>();
        bool todo = false;
        string salida = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--todo") todo = true;
            else if (args[i] == "--salida" && i + 1 < args.Length) salida = args[++i];
            else rutas.Add(args[i]);
        }
        if (rutas.Count == 0)
        {
            Console.WriteLine("Uso: DescubrirApi <carpeta de instalación del CAD o .dll> [...] [--todo] [--salida fichero.txt]");
            return 1;
        }

        var sb = new StringBuilder();
        void W(string s = "") { Console.WriteLine(s); sb.AppendLine(s); }

        var dlls = new List<string>();
        foreach (var r in rutas)
        {
            if (File.Exists(r)) dlls.Add(r);
            else if (Directory.Exists(r))
            {
                if (todo) dlls.AddRange(Directory.GetFiles(r, "*.dll"));
                else foreach (var p in Patrones) dlls.AddRange(Directory.GetFiles(r, p));
            }
            else W("No existe: " + r);
        }
        dlls = dlls.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

        var tipos = new List<T>();
        W("DLL inspeccionadas:");
        foreach (var d in dlls)
        {
            try
            {
                using var fs = File.OpenRead(d);
                using var pe = new PEReader(fs);
                if (!pe.HasMetadata) continue;
                var md = pe.GetMetadataReader();
                int n = 0;
                foreach (var h in md.TypeDefinitions)
                {
                    var td = md.GetTypeDefinition(h);
                    if ((td.Attributes & TypeAttributes.VisibilityMask) != TypeAttributes.Public) continue;
                    string ns = md.GetString(td.Namespace), name = md.GetString(td.Name);
                    if (name.StartsWith("<")) continue;
                    tipos.Add(new T { Ns = ns, Name = name, Dll = Path.GetFileName(d) });
                    n++;
                }
                W($"  {Path.GetFileName(d)}  ({md.GetAssemblyDefinition().Version}, {n} tipos públicos)");
            }
            catch (Exception) { /* no es un ensamblado administrado */ }
        }
        if (tipos.Count == 0) { W("No se encontró ningún ensamblado administrado. ¿Es la carpeta de instalación del CAD?"); return 2; }

        W();
        W("== Dónde está cada tipo que usa IM-Terra");
        foreach (var n in Interes)
        {
            var hits = tipos.Where(t => t.Name == n).Select(t => t.Ns + " (" + t.Dll + ")").Distinct().Take(4).ToList();
            W("  " + n.PadRight(26) + (hits.Count == 0 ? "NO ENCONTRADO" : string.Join("  |  ", hits)));
        }

        W();
        W("== Correspondencia propuesta (copiar a deploy/hosts/<Plataforma>.map; sin verificar contra el código)");
        var lineas = new List<string>();
        foreach (var (autoCad, refs) in Referencias)
        {
            var puntuacion = tipos.GroupBy(t => t.Ns)
                .Select(g => new { Ns = g.Key, Aciertos = refs.Count(r => g.Any(t => t.Name == r)) })
                .Where(x => x.Aciertos > 0).OrderByDescending(x => x.Aciertos).ThenBy(x => x.Ns.Length).ToList();
            if (puntuacion.Count == 0) { lineas.Add("# NO ENCONTRADO: " + autoCad + "  (tipos de referencia: " + string.Join(", ", refs) + ")"); continue; }
            var mejor = puntuacion[0];
            string alternativas = puntuacion.Count > 1 ? "   # alternativas: " + string.Join(", ", puntuacion.Skip(1).Take(3).Select(x => x.Ns + " (" + x.Aciertos + "/" + refs.Length + ")")) : "";
            lineas.Add(autoCad + "=" + mejor.Ns + (mejor.Aciertos < refs.Length ? "   # solo " + mejor.Aciertos + "/" + refs.Length + " tipos de referencia" : "") + alternativas);
        }
        // Application: en AutoCAD está en ApplicationServices.Core (acmgd/accoremgd); aquí se busca un espacio con «ApplicationServices»
        var app = tipos.Where(t => t.Name == "Application").Select(t => t.Ns).Distinct().OrderBy(s => s.Contains("ApplicationServices") ? 0 : 1).ThenBy(s => s.Length).ToList();
        lineas.Insert(0, app.Count == 0 ? "# NO ENCONTRADO: Application"
            : "Autodesk.AutoCAD.ApplicationServices.Core.Application=" + app[0] + ".Application" + (app.Count > 1 ? "   # alternativas: " + string.Join(", ", app.Skip(1).Take(3)) : ""));
        foreach (var l in lineas) W(l);
        W();
        W("Las líneas de «Autodesk.AutoCAD.ApplicationServices.Core.Application» deben ir ANTES que las de «...ApplicationServices» en el .map.");

        if (salida != null) { File.WriteAllText(salida, sb.ToString(), new UTF8Encoding(true)); Console.WriteLine("Informe guardado en " + salida); }
        return 0;
    }
}
