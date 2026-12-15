using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.TraceLibraryCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Alineaciones ▸ Librería de Alineaciones… (spec 058, RF-7 y RF-8): grupos de elementos de trazado guardados por categorías en
    /// <c>%APPDATA%\IMTerra\libAlin.ini</c> con el formato de el programa de referencia (D-7), con la opción de importar el de el programa de referencia, que nunca se escribe (P-6).
    /// </summary>
    public class TraceLibraryCommands
    {
        /// <summary>Fichero de la librería: <c>ITCP_LIBALIN</c> (sondas) o <c>%APPDATA%\IMTerra\libAlin.ini</c>.</summary>
        internal static string LibraryPath
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("ITCP_LIBALIN");
                if (!string.IsNullOrEmpty(env)) return env;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IMTerra", "libAlin.ini");
            }
        }

        /// <summary>El <c>libAlin.ini</c> de el programa de referencia si existe (carpeta de instalación, <c>Config\es</c>), o null.</summary>
        internal static string RefLibraryPath()
        {
            foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
            {
                if (string.IsNullOrEmpty(root)) continue;
                string p = Path.Combine(root, RefProgram.Vendor, RefProgram.Product25, "Config", "es", "libAlin.ini");
                if (File.Exists(p)) return p;
            }
            return null;
        }

        /// <summary>Importa el fichero de el programa de referencia (solo lectura) como librería propia.</summary>
        internal static TraceLibrary RunImport(string refPath, string ownPath)
        {
            var lib = TraceLibrary.Read(refPath);
            Directory.CreateDirectory(Path.GetDirectoryName(ownPath));
            lib.Write(ownPath);
            return lib;
        }

        /// <summary>Las piezas del grupo del elemento designado (cadena hasta el primer corte) y las uniones que no cumplen.</summary>
        internal static List<TraceElement> RunPieces(Database db, ObjectId id, out List<TraceJoint> joints)
        {
            joints = new List<TraceJoint>();
            var g = TraceEditCommands.Load(db, id);
            if (g == null) throw new TraceException("La entidad seleccionada no es un elemento de trazado");
            if (!g.Grouped) throw new TraceException("El elemento no esta agrupado");
            return TraceLibrary.PiecesOf(g.Group.Elements, out joints);
        }

        /// <summary>Dibuja el elemento agrupado con su PK desde el origen dado y devuelve las entidades.</summary>
        internal static List<ObjectId> RunDraw(Database db, TraceLibraryItem item, double x, double y, double az, double pk)
        {
            var els = TraceLibrary.Draw(item.Pieces, x, y, az, pk);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ids = TraceGroupService.Draw(tr, db, els, AppSettings.Current.Axis.AlignDraw.Config);
                tr.Commit();
                return ids;
            }
        }

        [CommandMethod("ITCP", "ITALINLIBRERIA", CommandFlags.Modal)]
        public void LibraryCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                string path = LibraryPath;
                TraceLibrary lib;
                if (File.Exists(path)) lib = TraceLibrary.Read(path);
                else
                {
                    lib = new TraceLibrary();
                    string refData = RefLibraryPath();
                    if (refData != null && MessageBox.Show("Hay una librería de alineaciones de el programa de referencia:\n" + refData + "\n¿Quiere copiarla como librería de IM-Terra? (la de el programa de referencia no se modifica)",
                        "Librería de Alineaciones", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        lib = RunImport(refData, path);
                }
                System.Action save = () => { Directory.CreateDirectory(Path.GetDirectoryName(path)); lib.Write(path); };
                string cat = null, item = null;
                double x = 0, y = 0, az = 100, pk = 0;
                while (true)
                {
                    TraceLibraryAction act; string newName;
                    using (var f = new TraceLibraryForm(lib, save, cat, item))
                    {
                        AcApp.ShowModalDialog(null, f, false);
                        act = f.Action; cat = f.Category; item = f.Item; newName = f.NewName;
                    }
                    if (act == TraceLibraryAction.Close) return;
                    if (act == TraceLibraryAction.NewItem)
                    {
                        var r = CadUtil.Ed.GetEntity(new PromptEntityOptions("\nSeleccione elemento:"));
                        if (r.Status != PromptStatus.OK) { CadUtil.Msg("El elemento no esta agrupado"); continue; }
                        try
                        {
                            List<TraceJoint> joints;
                            var pieces = RunPieces(db, r.ObjectId, out joints);
                            if (joints.Count > 0)
                            {
                                bool cont;
                                using (var jf = new TraceJointsForm(joints, "No todos los elementos seleccionados se pueden agrupar ¿Quiere continuar?"))
                                {
                                    AcApp.ShowModalDialog(null, jf, false);
                                    cont = jf.Continue;
                                }
                                if (!cont) continue;
                            }
                            lib.AddItem(cat, newName, pieces);
                            save();
                            item = newName;
                            CadUtil.Msg("Elemento «" + newName + "» guardado en «" + cat + "»: " + pieces.Count + " piezas");
                        }
                        catch (TraceException ex) { CadUtil.Msg("** " + ex.Message); MessageBox.Show(ex.Message, "Librería de Alineaciones", MessageBoxButtons.OK, MessageBoxIcon.Information); }
                        continue;
                    }
                    // Dibujar
                    var it = lib.Category(cat)?.Items.FirstOrDefault(i => i.Name == item);
                    if (it == null) continue;
                    while (true)
                    {
                        bool pick; bool ok;
                        using (var df = new TraceLibraryDrawForm(x, y, az, pk))
                        {
                            ok = AcApp.ShowModalDialog(null, df, false) == DialogResult.OK;
                            pick = df.Pick;
                            if (ok && !pick) { x = df.X; y = df.Y; az = df.Azimuth; pk = df.Pk; }
                        }
                        if (!ok) break;
                        if (pick)
                        {
                            Point3d p;
                            if (Prompts.Point("Origen: ", out p)) { x = p.X; y = p.Y; }
                            continue;
                        }
                        var ids = RunDraw(db, it, x, y, az, pk);
                        CadUtil.Msg("«" + it.Name + "» dibujado: " + ids.Count + " elementos agrupados desde el PK " + pk.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
                        return; // el programa de referencia cierra la librería al dibujar
                    }
                }
            }
            catch (System.Exception ex)
            {
                if (ex is TraceException || ex is InvalidOperationException || ex is FormatException || ex is IOException) CadUtil.Msg("** " + ex.Message);
                else Prompts.Exception(ex);
            }
        }
    }
}
