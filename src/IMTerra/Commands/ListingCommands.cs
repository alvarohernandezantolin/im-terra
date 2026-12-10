using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(IMTerra.Commands.ListingCommands))]

namespace IMTerra.Commands
{
    /// <summary>Listados de puntos y perfiles (spec 009): ventana, tabla en el dibujo, CSV o listado de texto.</summary>
    public class ListingCommands
    {
        [CommandMethod("ITCP", "ITPUNLIST", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ListPoints()
        {
            var db = CadUtil.Doc.Database;
            try
            {
                var ids = Prompts.SelectOrAll("Seleccione puntos o entidades a listar <Intro = todos los puntos>: ");
                if (ids == null) return;
                var s = AppSettings.Current;
                var o = s.Listing;
                if (!OptionsForm.Edit("Listado de puntos", ref o, "Campos y orden de las columnas, decimales y destino del listado. Los puntos salen ordenados por nombre.")) return;
                s.Listing = o;
                AppSettings.Save();

                ListingTable listing;
                using (var tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    if (ids.Length == 0) ids = PointService.AllPointIds(tr, db).ToArray();
                    if (ids.Length == 0) { CadUtil.Msg("No hay puntos que listar."); return; }
                    var pts = PointService.Collect(tr, ids, new PointService.CollectOptions { IncludeAllEntities = s.Export.IncludeAllEntities, TextAsZ = s.Export.TextAsZ });
                    if (pts.Count == 0) { CadUtil.Msg("No hay puntos que listar."); return; }
                    PointService.AutoName(pts, s.Export.StartNumber);
                    var fields = PointFormat.ParseFields(o.PointFields);
                    if (fields.Count(f => f != PointField.Ignorar) == 0) fields = PointFormat.ParseFields("NXYZC");
                    listing = PointListing.Build(pts, fields, Math.Max(0, Math.Min(8, o.DecimalsXY)), Math.Max(0, Math.Min(8, o.DecimalsZ)));
                    tr.Commit();
                }
                Deliver(listing, o, "listado_de_puntos");
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        [CommandMethod("ITCP", "ITPERLIST", CommandFlags.Modal)]
        public void ListProfile()
        {
            try
            {
                string path;
                using (var dlg = new OpenFileDialog { Filter = "Perfil longitudinal de REF (*.LON)|*.LON|Todos los ficheros|*.*", Title = "Perfil longitudinal (.LON) a listar" })
                {
                    var o0 = AppSettings.Current.Listing;
                    if (!string.IsNullOrEmpty(o0.LastFolder) && Directory.Exists(o0.LastFolder)) dlg.InitialDirectory = o0.LastFolder;
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    path = dlg.FileName;
                }
                LonDocument lon;
                try { lon = LonFile.Read(path); }
                catch (RoadFormatException ex) { CadUtil.Msg("** No se pudo leer " + path + ": " + ex.Message); return; }
                if (lon.Points.Count == 0) { CadUtil.Msg("El perfil " + Path.GetFileName(path) + " no tiene puntos."); return; }

                var s = AppSettings.Current;
                var o = s.Listing;
                o.LastFolder = Path.GetDirectoryName(path);
                if (!OptionsForm.Edit("Listado de perfil longitudinal", ref o, "Columnas del perfil (P.K., Cota, Parcial, Pendiente y Código como el programa de referencia; Distancia y Desnivel opcionales), decimales y destino. Parcial, desnivel y pendiente son los del tramo que empieza en cada fila.")) return;
                s.Listing = o;
                AppSettings.Save();

                var listing = ProfileListing.FromLon(lon, ProfileOptions(o));
                Deliver(listing, o, Path.GetFileNameWithoutExtension(path) + "_listado");
            }
            catch (System.Exception ex) { Prompts.Exception(ex); }
        }

        /// <summary>Opciones del listado de perfil a partir de la configuración.</summary>
        internal static ProfileListingOptions ProfileOptions(ListingOptions o)
        {
            return new ProfileListingOptions
            {
                Distance = o.ProfileDistance,
                Drop = o.ProfileDrop,
                SlopePercent = o.SlopePercent,
                Decimals = Math.Max(0, Math.Min(8, o.DecimalsXY))
            };
        }

        /// <summary>Pide el origen y dibuja el listado como tabla (o tablas) en el dibujo.</summary>
        internal static void DrawTable(ListingTable listing, ListingOptions o)
        {
            if (!Prompts.Point("Origen de la tabla (esquina superior izquierda): ", out Point3d origin)) return;
            int n;
            bool fallback;
            var db = CadUtil.Doc.Database;
            using (var lk = CadUtil.Doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                n = ListingService.DrawTables(tr, db, listing, o, origin, out fallback);
                tr.Commit();
            }
            CadUtil.Msg(string.Format("Listado dibujado: {0} filas en {1} {2}{3}.", listing.Rows.Count, n, n == 1 ? "tabla" : "tablas", fallback ? " (textos y líneas)" : ""));
        }

        /// <summary>Entrega el listado en el destino elegido; la ventana puede pedir además la tabla en el dibujo.</summary>
        internal static void Deliver(ListingTable listing, ListingOptions o, string fileName)
        {
            var dest = o.Destination;
            if (dest == ListingDestination.Ventana)
            {
                using (var f = new ListingForm(listing, o))
                {
                    AcApp.ShowModalDialog(null, f, false);
                    if (!f.DrawTableRequested) { AppSettings.Save(); return; }
                }
                dest = ListingDestination.Tabla;
            }
            if (dest == ListingDestination.Tabla)
            {
                DrawTable(listing, o);
                return;
            }
            if (dest == ListingDestination.Csv)
            {
                string path = AskSavePath(o, "Guardar el listado en CSV", "CSV (*.csv)|*.csv", fileName + ".csv");
                if (path == null) return;
                bool changed;
                ListingCsv.Resolve(o.CsvSeparator, o.DecimalComma, out changed);
                ListingCsv.Write(path, listing, o.CsvSeparator, o.DecimalComma, o.CsvHeader);
                CadUtil.Msg("Listado guardado en " + path + (changed ? " (con coma decimal el separador pasa a punto y coma)." : "."));
            }
            else
            {
                string path = AskSavePath(o, "Guardar el listado de texto", "Listado de texto (*.prn;*.txt)|*.prn;*.txt", fileName + ".prn");
                if (path == null) return;
                ListingText.Write(path, listing, o.DecimalComma);
                CadUtil.Msg("Listado guardado en " + path + ".");
            }
            AppSettings.Save();
        }

        static string AskSavePath(ListingOptions o, string title, string filter, string name)
        {
            using (var dlg = new SaveFileDialog { Filter = filter, Title = title, FileName = name, OverwritePrompt = true })
            {
                if (!string.IsNullOrEmpty(o.LastFolder) && Directory.Exists(o.LastFolder)) dlg.InitialDirectory = o.LastFolder;
                if (dlg.ShowDialog() != DialogResult.OK) return null;
                o.LastFolder = Path.GetDirectoryName(dlg.FileName);
                return dlg.FileName;
            }
        }
    }
}
