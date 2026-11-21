using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using IMTerra.Cad;
using IMTerra.Core;
using IMTerra.UI;

[assembly: CommandClass(typeof(IMTerra.Commands.GridCommands))]

namespace IMTerra.Commands
{
    /// <summary>
    /// Edición de mallas (spec 022a): crear, leer del dibujo, suavizar, quitar picos, rellenar huecos, filtrar, remuestrear, vaciar, fusionar, desplazar e información.
    /// El cálculo está en <c>IMTerra.Core</c> (carpeta <c>Grids</c>); aquí solo se piden la malla y las opciones, se guarda el .MDE y se informa.
    /// </summary>
    public class GridCommands
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string F(double v) => v.ToString("0.###", Inv);

        static void Fail(System.Exception ex)
        {
            if (ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException || ex is FormatException || ex is IOException || ex is InvalidDataException)
                CadUtil.Msg("** " + ex.Message);
            else Prompts.Exception(ex);
        }

        /// <summary>Para las pruebas sin interfaz (ITPRUEBAMALLAS).</summary>
        internal static bool NoPrompts;

        static string Out(string suggestion) => GridService.AskOutput(suggestion);

        static void Finish(Database db, GridDem res, string path, GridOutputOptions o, string info)
        {
            if (!string.IsNullOrEmpty(info)) CadUtil.Msg(info);
            CadUtil.Msg(GridService.Save(db, res, path, o.LoadAsCurrent));
        }

        // ------------------------------------------------------------------ suavizar

        internal static void RunSmooth(Database db, GridDem g, GridSmoothOptions o, string path, List<IList<XYZ>> contour)
        {
            var res = GridSmooth.Apply(g, o.Radius, o.Iterations, out var rep, o.UseContour ? contour : null);
            Finish(db, res, path, o, rep.Summary());
        }

        [CommandMethod("ITCP", "ITMALSUAVIZAR", CommandFlags.Modal)]
        public void SmoothCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var g = GridService.PickGrid(db, "a suavizar"); if (g == null) return;
                var opt = AppSettings.Current.Grids.Smooth;
                if (!OptionsForm.Edit("Suavizar malla", ref opt, "Cada nodo pasa a ser la media de los nodos de su ventana cuadrada (radio/celda a cada lado) de la malla anterior, como Suavizar Malla de el programa de referencia; las iteraciones repiten el filtro. Un nodo sin dato sigue sin dato.")) return;
                AppSettings.Current.Grids.Smooth = opt; AppSettings.Save();
                List<IList<XYZ>> contour = null;
                if (opt.UseContour && (contour = GridService.PickRings("Designe las polilíneas cerradas del contorno: ")) == null) return;
                string path = Out(Path.GetFileNameWithoutExtension(g.SourcePath ?? "malla") + "_suavizada.MDE"); if (path == null) return;
                RunSmooth(db, g, opt, path, contour);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ picos

        internal static void RunDespike(Database db, GridDem g, GridDespikeOptions o, string path)
        {
            double tol = o.Tolerance > 0 ? o.Tolerance : GridDespike.DefaultTolerance(g);
            var res = GridDespike.Apply(g, o.RadiusCells, o.Iterations, tol, out int mod);
            Finish(db, res, path, o, mod + " vértices modificados (tolerancia " + F(tol) + " m, radio " + o.RadiusCells + ", " + o.Iterations + " iteraciones).");
        }

        [CommandMethod("ITCP", "ITMALPICOS", CommandFlags.Modal)]
        public void DespikeCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var g = GridService.PickGrid(db, "con picos"); if (g == null) return;
                var opt = AppSettings.Current.Grids.Despike;
                if (!OptionsForm.Edit("Eliminar picos", ref opt, "Un nodo que es el único máximo (o mínimo) de su entorno y difiere de él en más que la tolerancia se sustituye por la media del anillo del radio. Información de la malla: " + g.Cols + " × " + g.Rows + " nodos, celda " + F(g.Dx) + " m, cotas " + F(g.MinZ) + " a " + F(g.MaxZ) + ".")) return;
                AppSettings.Current.Grids.Despike = opt; AppSettings.Save();
                string path = Out(Path.GetFileNameWithoutExtension(g.SourcePath ?? "malla") + "_sinpicos.MDE"); if (path == null) return;
                RunDespike(db, g, opt, path);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ huecos

        internal static void RunFill(Database db, GridDem g, GridOutputOptions o, string path)
        {
            var res = GridFillHoles.Apply(g, out int filled);
            Finish(db, res, path, o, filled + " vértices con cota asignada (solo se rellenan los huecos cerrados).");
        }

        [CommandMethod("ITCP", "ITMALHUECOS", CommandFlags.Modal)]
        public void FillCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var g = GridService.PickGrid(db, "con huecos"); if (g == null) return;
                string path = Out(Path.GetFileNameWithoutExtension(g.SourcePath ?? "malla") + "_sinhuecos.MDE"); if (path == null) return;
                RunFill(db, g, AppSettings.Current.Grids.Fill, path);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ filtrar

        internal static void RunFilter(Database db, GridDem g, GridFilterOptions o, string path)
        {
            double zmin = o.UseRange ? o.ZMin : double.MinValue, zmax = o.UseRange ? o.ZMax : double.MaxValue;
            var res = GridFilter.Apply(g, zmin, zmax, o.MaxDiff, o.RadiusCells, out int removed);
            Finish(db, res, path, o, removed + " nodos pasan a sin dato.");
        }

        [CommandMethod("ITCP", "ITMALFILTRAR", CommandFlags.Modal)]
        public void FilterCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var g = GridService.PickGrid(db, "a filtrar"); if (g == null) return;
                var opt = AppSettings.Current.Grids.Filter;
                if (opt.ZMin == 0 && opt.ZMax == 10000) { opt.ZMin = Math.Floor(g.MinZ); opt.ZMax = Math.Ceiling(g.MaxZ); }
                if (!OptionsForm.Edit("Filtrar malla", ref opt, "Elimina nodos por cota (fuera de un intervalo) o por diferencia con la mediana de sus vecinas. La malla tiene cotas de " + F(g.MinZ) + " a " + F(g.MaxZ) + ".")) return;
                AppSettings.Current.Grids.Filter = opt; AppSettings.Save();
                string path = Out(Path.GetFileNameWithoutExtension(g.SourcePath ?? "malla") + "_filtrada.MDE"); if (path == null) return;
                RunFilter(db, g, opt, path);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ remuestrear

        internal static void RunResample(Database db, GridDem g, GridResampleOptions o, string path)
        {
            GridDem res = o.UseWindow ? GridResample.Apply(g, o.NewCell, o.XMin, o.YMin, o.XMax, o.YMax) : GridResample.Apply(g, o.NewCell);
            Finish(db, res, path, o, "Remuestreo de " + g.Cols + " × " + g.Rows + " a " + res.Cols + " × " + res.Rows + " nodos.");
        }

        [CommandMethod("ITCP", "ITMALREMUESTREAR", CommandFlags.Modal)]
        public void ResampleCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var g = GridService.PickGrid(db, "a remuestrear"); if (g == null) return;
                var opt = AppSettings.Current.Grids.Resample;
                if (!opt.UseWindow) { opt.XMin = g.CellX(0); opt.YMin = g.CellY(g.Rows - 1); opt.XMax = g.CellX(g.Cols - 1); opt.YMax = g.CellY(0); }
                if (!OptionsForm.Edit("Remuestrear malla", ref opt, "Celda actual " + F(g.Dx) + " m, " + g.Cols + " × " + g.Rows + " nodos. Solo conviene si no se dispone de la superficie original: crear la malla desde ella da más precisión.")) return;
                AppSettings.Current.Grids.Resample = opt; AppSettings.Save();
                if (!GridService.ConfirmSize((g.CellX(g.Cols - 1) - g.CellX(0)) / opt.NewCell + 1, (g.CellY(0) - g.CellY(g.Rows - 1)) / opt.NewCell + 1)) return;
                string path = Out(Path.GetFileNameWithoutExtension(g.SourcePath ?? "malla") + "_remuestreada.MDE"); if (path == null) return;
                RunResample(db, g, opt, path);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ vaciar

        internal static void RunCutOut(Database db, GridDem g, GridOutputOptions o, string path, List<IList<XYZ>> rings)
        {
            var res = GridCutOut.Apply(g, rings, out int removed);
            Finish(db, res, path, o, removed + " nodos vaciados.");
        }

        [CommandMethod("ITCP", "ITMALVACIAR", CommandFlags.Modal)]
        public void CutOutCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var g = GridService.PickGrid(db, "a vaciar"); if (g == null) return;
                var rings = GridService.PickRings("Designe las polilíneas cerradas del vaciado (se eliminan las cotas de su interior): ");
                if (rings == null) return;
                string path = Out(Path.GetFileNameWithoutExtension(g.SourcePath ?? "malla") + "_vaciada.MDE"); if (path == null) return;
                RunCutOut(db, g, AppSettings.Current.Grids.CutOut, path, rings);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ desplazar

        internal static void RunShift(Database db, GridDem g, GridShiftOptions o, string path)
        {
            var res = GridShift.Apply(g, o.DX, o.DY, o.DZ);
            Finish(db, res, path, o, "Desplazamiento (" + F(o.DX) + ", " + F(o.DY) + ", " + F(o.DZ) + ") m.");
        }

        [CommandMethod("ITCP", "ITMALDESPLAZAR", CommandFlags.Modal)]
        public void ShiftCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var g = GridService.PickGrid(db, "a desplazar"); if (g == null) return;
                var opt = AppSettings.Current.Grids.Shift;
                if (!OptionsForm.Edit("Desplazar malla", ref opt, "Traslada la malla en X, Y y Z. Para un desplazamiento entre dos puntos, reste las coordenadas.")) return;
                AppSettings.Current.Grids.Shift = opt; AppSettings.Save();
                string path = Out(Path.GetFileNameWithoutExtension(g.SourcePath ?? "malla") + "_desplazada.MDE"); if (path == null) return;
                RunShift(db, g, opt, path);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ fusionar

        internal static void RunMerge(Database db, IList<GridDem> grids, GridMergeOptions o, string path)
        {
            var res = GridMerge.Apply(grids, o.Cell);
            Finish(db, res, path, o, grids.Count + " mallas fusionadas (en el solape prevalece la última).");
        }

        [CommandMethod("ITCP", "ITMALFUSIONAR", CommandFlags.Modal)]
        public void MergeCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                string[] files;
                using (var dlg = new System.Windows.Forms.OpenFileDialog { Filter = "Mallas de el programa de referencia, GeoTIFF y ASC (*.mde;*.tif;*.tiff;*.asc)|*.mde;*.tif;*.tiff;*.asc", Title = "Mallas a fusionar (al menos dos)", Multiselect = true })
                {
                    if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                    files = dlg.FileNames;
                }
                if (files.Length < 2) { CadUtil.Msg("** Debe seleccionar al menos dos ficheros de mallas para fusionar."); return; }
                var grids = files.Select(GridService.LoadGrid).ToList();
                var opt = AppSettings.Current.Grids.Merge;
                if (!OptionsForm.Edit("Fusionar mallas", ref opt, string.Join("; ", files.Select((f, i) => (i + 1) + ". " + Path.GetFileName(f) + " (celda " + F(grids[i].Dx) + " m)")))) return;
                AppSettings.Current.Grids.Merge = opt; AppSettings.Save();
                string path = Out("fusion.MDE"); if (path == null) return;
                RunMerge(db, grids, opt, path);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ información

        internal static string InfoText(GridDem g, int bins)
        {
            var i = GridInfo.Compute(g, bins);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Malla " + (g.SourcePath ?? g.Name ?? ""));
            sb.AppendLine("Coordenadas mínimas  " + F(i.MinX) + "  " + F(i.MinY) + "  " + F(i.MinZ));
            sb.AppendLine("Coordenadas máximas  " + F(i.MaxX) + "  " + F(i.MaxY) + "  " + F(i.MaxZ));
            sb.AppendLine("Dimensiones  " + F(i.Width) + " × " + F(i.Height) + " × " + F(i.Depth));
            sb.AppendLine("Área topográfica (2D) " + F(i.Area2D) + " m²; área natural (3D) " + F(i.Area3D) + " m²");
            sb.AppendLine("Celda " + F(i.Cell) + " m; " + i.Cols + " columnas × " + i.Rows + " filas; " + i.ValidCells + " celdas completas");
            sb.AppendLine("Nodos con cota " + i.ValidNodes + "; sin cota " + i.NoDataNodes);
            sb.Append("Histograma (" + F(i.HistMin) + " a " + F(i.HistMax) + "): " + string.Join(" ", i.Histogram));
            return sb.ToString();
        }

        [CommandMethod("ITCP", "ITMALINFO", CommandFlags.Modal)]
        public void InfoCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var g = GridService.PickGrid(db, "a consultar"); if (g == null) return;
                var opt = AppSettings.Current.Grids.Info;
                if (!OptionsForm.Edit("Información de la malla", ref opt, "Límites, dimensiones, áreas 2D y 3D, nodos con y sin cota e histograma de cotas.")) return;
                AppSettings.Current.Grids.Info = opt; AppSettings.Save();
                CadUtil.Msg(InfoText(g, opt.Bins));
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ crear

        internal static void RunCreate(Database db, ISurface s, IList<XYZ> points, GridCreateOptions o, string path, List<IList<XYZ>> contour)
        {
            GridDem res;
            var c = o.UseContour ? contour : null;
            if (o.Source == OrigenMalla.Superficie) res = GridFromSurface.Create(s, o.CellSize, c, o.Extrapolate);
            else res = GridFromPoints.Create(points, o.CellSize, o.MaxDistance, c);
            Finish(db, res, path, o, "Malla creada: " + res.Cols + " × " + res.Rows + " nodos.");
        }

        [CommandMethod("ITCP", "ITMALCREAR", CommandFlags.Modal)]
        public void CreateCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                var opt = AppSettings.Current.Grids.Create;
                if (!OptionsForm.Edit("Crear malla", ref opt, "Crea una malla regular con los nodos en múltiplos de la celda: la cota de la superficie actual en cada nodo (como Crear Malla a partir de Superficie de el programa de referencia) o, con puntos o curvas, el modelo triangulado de los datos muestreado en los nodos.")) return;
                AppSettings.Current.Grids.Create = opt; AppSettings.Save();
                ISurface s = null; List<XYZ> pts = null;
                if (opt.Source == OrigenMalla.Superficie)
                {
                    s = SurfaceManager.Get(db);
                    if (s == null) { CadUtil.Msg("** No hay superficie actual: cárguela con ITSUPACT o créela con ITSUPCREAR."); return; }
                    var b = s.Bounds;
                    if (!GridService.ConfirmSize((b.MaxX - b.MinX) / opt.CellSize + 1, (b.MaxY - b.MinY) / opt.CellSize + 1)) return;
                }
                else if (opt.Source == OrigenMalla.Puntos)
                {
                    pts = GridService.ReadPoints(db, opt.PointLayer);
                    if (pts.Count < 3) { CadUtil.Msg("** Se necesitan al menos 3 puntos con cota (hay " + pts.Count + ")."); return; }
                }
                else
                {
                    var ids = Prompts.Select("Designe las curvas de nivel: ", "LWPOLYLINE,POLYLINE");
                    if (ids == null || ids.Length == 0) return;
                    pts = GridService.ReadCurveVertices(ids);
                    if (pts.Count < 3) { CadUtil.Msg("** Las curvas no tienen vértices suficientes."); return; }
                }
                List<IList<XYZ>> contour = null;
                if (opt.UseContour && (contour = GridService.PickRings("Designe las polilíneas cerradas del contorno: ")) == null) return;
                string path = Out("malla.MDE"); if (path == null) return;
                RunCreate(db, s, pts, opt, path, contour);
            }
            catch (System.Exception ex) { Fail(ex); }
        }

        // ------------------------------------------------------------------ leer del dibujo

        internal static void RunRead(Database db, string layer, GridOutputOptions o, string path)
        {
            var faces = GridService.ReadFaces(db, layer);
            if (faces.Count == 0) throw new InvalidOperationException("No hay caras 3D en la capa " + layer + ".");
            var res = GridFromFaces.Create(faces);
            Finish(db, res, path, o, faces.Count + " caras 3D leídas.");
        }

        [CommandMethod("ITCP", "ITMALLEER", CommandFlags.Modal)]
        public void ReadCmd()
        {
            try
            {
                var db = CadUtil.Doc.Database;
                string layer = Prompts.String("Capa de las caras 3D <MAPA-MALLA>: ", "MAPA-MALLA");
                if (string.IsNullOrWhiteSpace(layer)) return;
                string path = Out("malla_dibujo.MDE"); if (path == null) return;
                RunRead(db, layer, AppSettings.Current.Grids.Read, path);
            }
            catch (System.Exception ex) { Fail(ex); }
        }
    }
}
